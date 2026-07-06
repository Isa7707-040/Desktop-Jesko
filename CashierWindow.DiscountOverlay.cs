using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    public partial class CashierWindow
    {
        private Border? _discountOverlay;

        private sealed class DiscLine
        {
            public int OrderItemId;
            public string Name = "";
            public double OrigUnit;
            public int Qty;
            public double NewUnit;
            public TextBox PctBox = null!;
            public TextBox PriceBox = null!;
            public TextBlock LineTotalText = null!;
            public bool Updating;
            public double OrigLineTotal => OrigUnit * Qty;
            public double NewLineTotal => NewUnit * Qty;
        }

        private void CloseDiscountOverlay()
        {
            if (_discountOverlay != null && this.Content is Panel root)
            {
                try { root.Children.Remove(_discountOverlay); } catch { }
            }
            _discountOverlay = null;
        }

        private void ShowDiscountOverlay(OrderDto order)
        {
            if (this.Content is not Panel root) return;
            if (order?.Items == null || order.Items.Count == 0) return;

            CloseDiscountOverlay();

            var muted = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            var green = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
            var cardBrush = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
            var borderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
            var inputBg = new SolidColorBrush(Color.FromRgb(0x10, 0x1A, 0x2C));

            var lines = new List<DiscLine>();

            var overlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xB4, 0x00, 0x00, 0x00)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Panel.SetZIndex(overlay, 200000);
            if (root is Grid gr)
            {
                if (gr.RowDefinitions.Count > 1) Grid.SetRowSpan(overlay, gr.RowDefinitions.Count);
                if (gr.ColumnDefinitions.Count > 1) Grid.SetColumnSpan(overlay, gr.ColumnDefinitions.Count);
            }

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
                Width = 600,
                MaxHeight = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var dock = new DockPanel();

            var header = new TextBlock
            {
                Text = $"\uD83C\uDFF7  Skidka \u2014 Buyurtma #{order.Id}",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            var sub = new TextBlock
            {
                Text = "Har bir mahsulot uchun foiz or narxini kiriting.",
                FontSize = 12,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(sub, Dock.Top);
            dock.Children.Add(sub);

            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            bottom.Children.Add(DiscSummaryRow("Chegirmagacha:", muted, out TextBlock txtOrig));
            bottom.Children.Add(DiscSummaryRow("Umumiy chegirma:", green, out TextBlock txtDisc));
            bottom.Children.Add(DiscSummaryRow("Yangi jami:", Brushes.White, out TextBlock txtNew, 18, true));

            void Recalc()
            {
                double origSum = lines.Sum(l => l.OrigLineTotal);
                double newSum = lines.Sum(l => l.NewLineTotal);
                double disc = origSum - newSum;
                double pct = origSum > 0.5 ? disc / origSum * 100 : 0;
                txtOrig.Text = $"{origSum:N0} som";
                txtDisc.Text = $"-{disc:N0} som  ({pct:0.#}%)"; 
                txtNew.Text = $"{newSum:N0} som";
            }

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            var btnSave = new Button
            {
                Content = "\u2705  Saqlash",
                Width = 150, Height = 44, Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)),
                Foreground = Brushes.White, BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FontSize = 14
            };
            var btnCancel = new Button
            {
                Content = "Bekor qilish",
                Width = 130, Height = 44,
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                Foreground = Brushes.White, BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand, FontSize = 14
            };
            btnCancel.Click += (_, _) => CloseDiscountOverlay();

            btnSave.Click += async (_, _) =>
            {
                double newTotal = Math.Round(lines.Sum(l => l.NewLineTotal));
                btnSave.IsEnabled = false;
                btnCancel.IsEnabled = false;
                btnSave.Content = "\u23F3  Saqlanmoqda...";
                try
                {
                    var updated = await ApiClient.PostAsync<OrderDto>(
                        $"api/Orders/{order.Id}/discount",
                        new
                        {
                            TotalSum = newTotal,
                            Items = lines.Select(l => new
                            {
                                OrderItemId = l.OrderItemId,
                                NewPrice = l.NewUnit
                            }).ToList()
                        });

                    if (updated != null)
                    {
                        foreach (var l in lines)
                        {
                            var it = order.Items.FirstOrDefault(i => i.Id == l.OrderItemId);
                            if (it != null)
                            {
                                // Asl narxni saqlash (chekda eski narxni ko'rsatish uchun)
                                if (it.OriginalPrice < 0.5) it.OriginalPrice = it.Price;
                                it.Price = l.NewUnit;
                            }
                        }
                        order.TotalSum = updated.TotalSum;
                        if (ReferenceEquals(_selectedOrder, order)) ShowDetail(order);
                        try { LbOrders.Items.Refresh(); } catch { }
                        CloseDiscountOverlay();
                    }
                    else
                    {
                        MessageBox.Show("Chegirma saqlanmadi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                        btnSave.IsEnabled = true;
                        btnCancel.IsEnabled = true;
                        btnSave.Content = "\u2705  Saqlash";
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Xatolik: {ex.Message}", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnSave.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                    btnSave.Content = "\u2705  Saqlash";
                }
            };
            btnPanel.Children.Add(btnSave);
            btnPanel.Children.Add(btnCancel);
            bottom.Children.Add(btnPanel);
            dock.Children.Add(bottom);

            var listPanel = new StackPanel();
            foreach (var it in order.Items)
            {
                var line = new DiscLine
                {
                    OrderItemId = it.Id,
                    Name = it.Product?.Name ?? $"#{it.ProductId}",
                    OrigUnit = it.Price,
                    Qty = it.Quantity,
                    NewUnit = it.Price
                };
                listPanel.Children.Add(BuildDiscLineCard(line, Recalc, cardBrush, borderBrush, muted, green, inputBg));
                lines.Add(line);
            }
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = listPanel
            };
            dock.Children.Add(scroll);

            card.Child = dock;
            overlay.Child = card;
            root.Children.Add(overlay);
            _discountOverlay = overlay;

            Recalc();
        }

        private static Grid DiscSummaryRow(string label, Brush valueColor, out TextBlock valueTb, double size = 13, bool bold = false)
        {
            var muted = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = new TextBlock
            {
                Text = label,
                FontSize = size,
                Foreground = muted,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
            };
            valueTb = new TextBlock
            {
                FontSize = size,
                Foreground = valueColor,
                TextAlignment = TextAlignment.Right,
                FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold
            };
            Grid.SetColumn(valueTb, 1);
            g.Children.Add(l);
            g.Children.Add(valueTb);
            return g;
        }

        private Border BuildDiscLineCard(DiscLine line, Action recalc, Brush cardBrush, Brush borderBrush,
                                          Brush muted, Brush green, Brush inputBg)
        {
            var card = new Border
            {
                Background = cardBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = line.Name,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"{line.Qty} dona \u00D7 {line.OrigUnit:N0} som = {line.OrigLineTotal:N0} som",
                FontSize = 12,
                Foreground = muted,
                Margin = new Thickness(0, 2, 0, 8)
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            var pctPanel = new StackPanel();
            pctPanel.Children.Add(new TextBlock { Text = "% chegirma", FontSize = 11, Foreground = muted, Margin = new Thickness(0, 0, 0, 2) });
            line.PctBox = MakeDiscInput("0", inputBg, borderBrush);
            pctPanel.Children.Add(line.PctBox);
            Grid.SetColumn(pctPanel, 0);

            var pricePanel = new StackPanel();
            pricePanel.Children.Add(new TextBlock { Text = "Yangi narx", FontSize = 11, Foreground = muted, Margin = new Thickness(0, 0, 0, 2) });
            line.PriceBox = MakeDiscInput(line.OrigUnit.ToString("F0", CultureInfo.InvariantCulture), inputBg, borderBrush);
            pricePanel.Children.Add(line.PriceBox);
            Grid.SetColumn(pricePanel, 2);

            grid.Children.Add(pctPanel);
            grid.Children.Add(pricePanel);
            sp.Children.Add(grid);

            line.LineTotalText = new TextBlock
            {
                Text = $"Yangi: {line.NewLineTotal:N0} som",
                FontSize = 12,
                Foreground = green,
                TextAlignment = TextAlignment.Right,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            };
            sp.Children.Add(line.LineTotalText);

            line.PctBox.TextChanged += (_, _) =>
            {
                if (line.Updating) return;
                line.Updating = true;
                double pct = ParseDiscNum(line.PctBox.Text);
                if (pct < 0) pct = 0;
                if (pct > 100) { pct = 100; line.PctBox.Text = "100"; }
                line.NewUnit = Math.Round(line.OrigUnit * (1 - pct / 100));
                line.PriceBox.Text = line.NewUnit.ToString("F0", CultureInfo.InvariantCulture);
                line.Updating = false;
                line.LineTotalText.Text = $"Yangi: {line.NewLineTotal:N0} som";
                recalc();
            };
            line.PriceBox.TextChanged += (_, _) =>
            {
                if (line.Updating) return;
                line.Updating = true;
                double price = ParseDiscNum(line.PriceBox.Text);
                if (price < 0) price = 0;
                if (price > line.OrigUnit) { price = line.OrigUnit; line.PriceBox.Text = price.ToString("F0", CultureInfo.InvariantCulture); }
                line.NewUnit = price;
                double pct = line.OrigUnit > 0.5 ? (1 - price / line.OrigUnit) * 100 : 0;
                line.PctBox.Text = pct.ToString("0.#", CultureInfo.InvariantCulture);
                line.Updating = false;
                line.LineTotalText.Text = $"Yangi: {line.NewLineTotal:N0} som";
                recalc();
            };

            card.Child = sp;
            return card;
        }

        private static TextBox MakeDiscInput(string text, Brush inputBg, Brush borderBrush)
        {
            return new TextBox
            {
                Text = text,
                FontSize = 14,
                Padding = new Thickness(8, 6, 8, 6),
                Background = inputBg,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1)
            };
        }

        private static double ParseDiscNum(string? s)
        {
            var raw = (s ?? "").Replace(" ", "").Replace(",", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }
    }
}
