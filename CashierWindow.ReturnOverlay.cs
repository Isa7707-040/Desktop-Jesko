using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  VOZVRAT (QAYTARISH) OVERLAY
    //  Qaytarishni ALOHIDA oyna emas, KASSIR OYNASINING O'ZIDA (ustma-ust)
    //  ko'rsatadi. Har mahsulotdan nechta qaytarish tanlanadi, pastda naqd
    //  qaytariladigan summa jonli ko'rinadi. Serverga yuboriladi (api/Returns).
    // ===================================================================
    public partial class CashierWindow
    {
        private Border? _returnOverlay;

        private sealed class RetLine
        {
            public OrderItemDto Item = null!;
            public int Remaining;
            public int ReturnQty;
            public TextBox QtyBox = null!;
        }

        private void CloseReturnOverlay()
        {
            if (_returnOverlay != null && this.Content is Panel root)
            {
                try { root.Children.Remove(_returnOverlay); } catch { }
            }
            _returnOverlay = null;
        }

        private void ShowReturnOverlay(OrderDto order)
        {
            if (this.Content is not Panel root) return;
            if (order?.Items == null || order.Items.Count == 0) return;

            CloseReturnOverlay();

            var muted = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            var green = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
            var cardBrush = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
            var borderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
            var inputBg = new SolidColorBrush(Color.FromRgb(0x10, 0x1A, 0x2C));

            var lines = new List<RetLine>();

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
                Width = 640,
                MaxHeight = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var dock = new DockPanel();

            var header = new TextBlock
            {
                Text = $"\u21A9\uFE0F  Mahsulotni qaytarish (vozvrat) \u2014 Chek #{order.Id}",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4),
                TextWrapping = TextWrapping.Wrap
            };
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            var sub = new TextBlock
            {
                Text = "Qaysi mahsulotni va nechtadan qaytarishni tanlang. Qaytarilgan tovar omborga qaytadi, pul kassadan chiqadi va chek yangilanadi.",
                FontSize = 12,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(sub, Dock.Top);
            dock.Children.Add(sub);

            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            bottom.Children.Add(DiscSummaryRow("Naqd qaytariladi:", green, out TextBlock txtRefund, 18, true));
            bottom.Children.Add(DiscSummaryRow("Mijoz qarzidan ayriladi:", muted, out TextBlock txtDebtCut));

            var btnSave = new Button
            {
                Content = "\u21A9\uFE0F  Vozvrat qilish",
                Width = 180, Height = 44, Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)),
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

            void Recalc()
            {
                double originalItemsSum = order.Items.Sum(i => i.Quantity * i.Price);
                double discountRatio = originalItemsSum > 0.5 ? order.TotalSum / originalItemsSum : 1.0;
                double selectedValue = lines.Sum(l => l.ReturnQty * l.Item.Price);
                double refundAfterDiscount = Math.Round(selectedValue * discountRatio);
                double paidRatio = order.TotalSum > 0.5 ? Math.Min(1.0, order.PaidSum / order.TotalSum) : 1.0;
                double cashRefund = Math.Round(refundAfterDiscount * paidRatio);
                double debtReduced = Math.Round(refundAfterDiscount - cashRefund);

                txtRefund.Text = $"{cashRefund:N0} so'm";
                txtDebtCut.Text = debtReduced > 0.5 ? $"{debtReduced:N0} so'm" : "\u2014";
                btnSave.IsEnabled = lines.Any(l => l.ReturnQty > 0);
            }

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            btnCancel.Click += (_, _) => CloseReturnOverlay();
            btnSave.Click += async (_, _) =>
            {
                var items = lines.Where(l => l.ReturnQty > 0)
                    .Select(l => new { OrderItemId = l.Item.Id, Quantity = l.ReturnQty })
                    .ToList();
                if (items.Count == 0)
                {
                    MessageBox.Show("Kamida bitta mahsulotdan qaytarish miqdorini tanlang.", "Diqqat",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var confirm = MessageBox.Show(
                    $"Tanlangan mahsulotlar qaytarilsinmi?\n\nNaqd qaytariladi: {txtRefund.Text}\n\nTovar omborga qaytariladi va chek yangilanadi.",
                    "Vozvratni tasdiqlang", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;

                btnSave.IsEnabled = false;
                btnCancel.IsEnabled = false;
                btnSave.Content = "\u23F3  Qaytarilmoqda...";
                try
                {
                    var body = new { OrderId = order.Id, CashierId = _currentUser.Id, Items = items };
                    var (ok, _, respBody) = await ApiClient.PostDetailedAsync("api/Returns", body);
                    if (ok)
                    {
                        CloseReturnOverlay();
                        await ReloadHistoryAsync();
                        var updated = _historyOrders.FirstOrDefault(x => x.Id == order.Id) ?? order;
                        double debt = updated.Debt > 0 ? updated.Debt : 0;
                        double clientPrevDebt = updated.Client?.DebtBalance ?? 0;
                        ShowReceipt(updated, updated.PaidSum, 0, debt, updated.PaymentType, Math.Max(0, clientPrevDebt - debt));
                        MessageBox.Show("Vozvrat muvaffaqiyatli bajarildi. Yangilangan chek chiqarildi.", "Bajarildi",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        string msg = string.IsNullOrWhiteSpace(respBody) ? "Qaytarishda xatolik." : respBody;
                        MessageBox.Show(msg, "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                        btnSave.IsEnabled = true;
                        btnCancel.IsEnabled = true;
                        btnSave.Content = "\u21A9\uFE0F  Vozvrat qilish";
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Server xatosi: {ex.Message}", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                    btnSave.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                    btnSave.Content = "\u21A9\uFE0F  Vozvrat qilish";
                }
            };
            btnPanel.Children.Add(btnSave);
            btnPanel.Children.Add(btnCancel);
            bottom.Children.Add(btnPanel);
            dock.Children.Add(bottom);

            var listPanel = new StackPanel();
            foreach (var it in order.Items)
            {
                int remaining = it.Quantity - it.ReturnedQuantity;
                var line = new RetLine { Item = it, Remaining = remaining, ReturnQty = 0 };
                listPanel.Children.Add(BuildRetLineCard(line, Recalc, cardBrush, borderBrush, muted, inputBg));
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
            _returnOverlay = overlay;

            Recalc();
        }

        private Border BuildRetLineCard(RetLine line, Action recalc, Brush cardBrush, Brush borderBrush,
                                        Brush muted, Brush inputBg)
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

            var name = line.Item.Product?.Name ?? $"#{line.Item.ProductId}";
            sp.Children.Add(new TextBlock
            {
                Text = name,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap
            });

            string info = $"Olingan: {line.Item.Quantity} dona \u00D7 {line.Item.Price:N0} so'm";
            if (line.Item.ReturnedQuantity > 0)
                info += $"   \u2022   avval qaytarilgan: {line.Item.ReturnedQuantity}";
            info += $"   \u2022   qaytarish mumkin: {line.Remaining}";
            sp.Children.Add(new TextBlock
            {
                Text = info,
                FontSize = 12,
                Foreground = muted,
                Margin = new Thickness(0, 2, 0, 8),
                TextWrapping = TextWrapping.Wrap
            });

            var minus = new Button { Content = "\u2212", Width = 34, Height = 34, FontSize = 18, Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
            var plus = new Button { Content = "+", Width = 34, Height = 34, FontSize = 18, Margin = new Thickness(8, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
            line.QtyBox = new TextBox
            {
                Text = "0", Width = 70, Height = 34, FontSize = 16, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Background = inputBg, Foreground = Brushes.White, CaretBrush = Brushes.White,
                BorderBrush = borderBrush, BorderThickness = new Thickness(1)
            };
            var all = new Button { Content = "Hammasi", Height = 34, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(12, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };

            bool disabled = line.Remaining <= 0;
            minus.IsEnabled = plus.IsEnabled = all.IsEnabled = !disabled;
            line.QtyBox.IsEnabled = !disabled;

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(minus);
            row.Children.Add(line.QtyBox);
            row.Children.Add(plus);
            row.Children.Add(all);
            sp.Children.Add(row);

            if (disabled)
            {
                line.QtyBox.Text = "0";
                sp.Children.Add(new TextBlock { Text = "Bu mahsulot to'liq qaytarilgan.", FontSize = 11, Foreground = muted, Margin = new Thickness(0, 6, 0, 0) });
                card.Child = sp;
                return card;
            }

            void SetQty(int q)
            {
                if (q < 0) q = 0;
                if (q > line.Remaining) q = line.Remaining;
                line.ReturnQty = q;
                if (line.QtyBox.Text != q.ToString()) line.QtyBox.Text = q.ToString();
                recalc();
            }

            minus.Click += (_, _) => SetQty(line.ReturnQty - 1);
            plus.Click += (_, _) => SetQty(line.ReturnQty + 1);
            all.Click += (_, _) => SetQty(line.Remaining);
            line.QtyBox.TextChanged += (_, _) =>
            {
                var digits = new string((line.QtyBox.Text ?? "").Where(char.IsDigit).ToArray());
                int q = int.TryParse(digits, out var v) ? v : 0;
                int clamped = Math.Max(0, Math.Min(line.Remaining, q));
                line.ReturnQty = clamped;
                if (clamped != q)
                {
                    line.QtyBox.Text = clamped.ToString();
                    line.QtyBox.CaretIndex = line.QtyBox.Text.Length;
                }
                recalc();
            };

            card.Child = sp;
            return card;
        }
    }
}
