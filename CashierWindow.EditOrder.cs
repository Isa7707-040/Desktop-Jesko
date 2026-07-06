using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  BUYURTMANI TAHRIRLASH (KASSIR)
    //  Mijoz fikri o'zgarsa — kassir buyurtmani ochib mahsulot sonini
    //  kamaytiradi, oshiradi yoki butunlay olib tashlaydi va saqlaydi.
    //  Butun buyurtmani bekor qilib qaytadan yig'ish shart emas.
    //
    //  Bu fayl partial class — mavjud CashierWindow ga FAQAT qo'shimcha
    //  funksiya qo'shadi, hech narsani o'zgartirmaydi yoki o'chirmaydi.
    //
    //  Server: PUT api/Orders/{id}/items (OrdersEditController).
    //  Pending buyurtma ombordan mahsulot ayirmaydi — ombor to'lov paytida
    //  yakuniy songa qarab kamayadi. Shu sabab tahrirlash 100% xatosiz:
    //  olib tashlangani omborda qoladi, qo'shilgani to'lovda ayiriladi.
    // ===================================================================
    public partial class CashierWindow
    {
        private static readonly bool _editHookInstalled = InstallEditHook();

        private static bool InstallEditHook()
        {
            EventManager.RegisterClassHandler(
                typeof(CashierWindow),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is CashierWindow cw) cw.InitEditButton();
                }));
            return true;
        }

        private Button? _btnEdit;
        private Border? _editOverlay;

        // Buyurtma mahsulotlari paneli (PanelItems) ichidagi DockPanel ga
        // sarlavhadan keyin to'q sariq "Tahrirlash" tugmasini qo'shadi.
        private void InitEditButton()
        {
            try
            {
                if (_btnEdit != null) return;
                if (PanelItems?.Child is not DockPanel dock) return;

                TextBlock? headerTb = null;
                foreach (var child in dock.Children)
                {
                    if (child is TextBlock tb) { headerTb = tb; break; }
                }

                var btn = new Button
                {
                    Content = "\u270F\uFE0F  Tahrirlash",
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(14, 5, 14, 5),
                    Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontWeight = FontWeights.SemiBold
                };
                DockPanel.SetDock(btn, Dock.Top);
                btn.Click += BtnEditOrder_Click;

                int idx = headerTb != null ? dock.Children.IndexOf(headerTb) + 1 : 0;
                dock.Children.Insert(idx, btn);
                _btnEdit = btn;
            }
            catch { /* qo'shimcha funksiya - xato bo'lsa ham asosiy ish buzilmaydi */ }
        }

        private void BtnEditOrder_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null || _selectedOrder.Items == null || _selectedOrder.Items.Count == 0)
            {
                MessageBox.Show("Avval buyurtmani tanlang.", "Tahrirlash",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            ShowEditOverlay(_selectedOrder);
        }

        private sealed class EditLine
        {
            public OrderItemDto Item = null!;
            public int Qty;
            public int MaxQty;
            public TextBox QtyBox = null!;
            public TextBlock LineText = null!;
            public double UnitPrice => Item.Price;
            public double LineTotal => Qty * Item.Price;
        }

        private void CloseEditOverlay()
        {
            if (_editOverlay != null && this.Content is Panel root)
            {
                try { root.Children.Remove(_editOverlay); } catch { }
            }
            _editOverlay = null;
        }

        private void ShowEditOverlay(OrderDto order)
        {
            if (this.Content is not Panel root) return;
            if (order?.Items == null || order.Items.Count == 0) return;

            CloseEditOverlay();

            var muted = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
            var green = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
            var red = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
            var cardBrush = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
            var borderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
            var inputBg = new SolidColorBrush(Color.FromRgb(0x10, 0x1A, 0x2C));

            double origTotal = order.TotalSum;
            var lines = new List<EditLine>();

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
                Text = $"\u270F\uFE0F  Buyurtmani tahrirlash \u2014 #{order.Id}",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            var sub = new TextBlock
            {
                Text = "Mahsulot sonini o'zgartiring yoki 0 qilib olib tashlang. O'zgarish jonli hisoblanadi. Saqlagach ombor to'lov paytida to'g'ri kamayadi.",
                FontSize = 12,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(sub, Dock.Top);
            dock.Children.Add(sub);

            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            bottom.Children.Add(DiscSummaryRow("Avvalgi jami:", muted, out TextBlock txtOrig));
            bottom.Children.Add(DiscSummaryRow("O'zgarish:", green, out TextBlock txtDelta));
            bottom.Children.Add(DiscSummaryRow("Yangi jami:", Brushes.White, out TextBlock txtNew, 18, true));

            txtOrig.Text = $"{origTotal:N0} so'm";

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

            void Recalc()
            {
                double newTotal = lines.Sum(l => l.LineTotal);
                double delta = newTotal - origTotal;
                txtNew.Text = $"{newTotal:N0} so'm";
                if (Math.Abs(delta) < 0.5)
                {
                    txtDelta.Text = "0 so'm";
                    txtDelta.Foreground = muted;
                }
                else if (delta < 0)
                {
                    txtDelta.Text = $"-{Math.Abs(delta):N0} so'm  (kamaydi)";
                    txtDelta.Foreground = red;
                }
                else
                {
                    txtDelta.Text = $"+{delta:N0} so'm  (qo'shildi)";
                    txtDelta.Foreground = green;
                }
                int kept = lines.Count(l => l.Qty > 0);
                btnSave.IsEnabled = kept > 0;
            }

            btnCancel.Click += (_, _) => CloseEditOverlay();
            btnSave.Click += async (_, _) =>
            {
                var payloadItems = lines.Where(l => l.Qty > 0)
                    .Select(l => new { ProductId = l.Item.ProductId, Quantity = l.Qty, Price = l.Item.Price })
                    .ToList();

                if (payloadItems.Count == 0)
                {
                    MessageBox.Show(
                        "Buyurtmada kamida bitta mahsulot qolishi kerak.\nButun buyurtmani bekor qilmoqchi bo'lsangiz, \u2715 (bekor qilish) tugmasidan foydalaning.",
                        "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                int removedCount = lines.Count(l => l.Qty <= 0);
                double newTotal = lines.Sum(l => l.LineTotal);
                var confirm = MessageBox.Show(
                    $"O'zgarishlar saqlansinmi?\n\nYangi jami: {newTotal:N0} so'm" +
                    (removedCount > 0 ? $"\nOlib tashlanadi: {removedCount} ta mahsulot (omborda qoladi)" : ""),
                    "Tahrirlashni tasdiqlang", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;

                btnSave.IsEnabled = false;
                btnCancel.IsEnabled = false;
                btnSave.Content = "\u23F3  Saqlanmoqda...";
                try
                {
                    var updated = await ApiClient.PutAsync<OrderDto>(
                        $"api/Orders/{order.Id}/items", new { Items = payloadItems });

                    if (updated != null)
                    {
                        order.Items = updated.Items;
                        order.TotalSum = updated.TotalSum;
                        if (ReferenceEquals(_selectedOrder, order)) ShowDetail(order);
                        try { LbOrders.Items.Refresh(); } catch { }
                        CloseEditOverlay();
                    }
                    else
                    {
                        MessageBox.Show(
                            "Tahrirlashni saqlashda xatolik. Server bilan aloqa yo'q yoki omborda yetarli mahsulot qolmagan bo'lishi mumkin.",
                            "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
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

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            btnPanel.Children.Add(btnSave);
            btnPanel.Children.Add(btnCancel);
            bottom.Children.Add(btnPanel);
            dock.Children.Add(bottom);

            var listPanel = new StackPanel();
            foreach (var it in order.Items)
            {
                int available = it.Product?.TotalPieces ?? it.Quantity;
                int maxQty = Math.Max(it.Quantity, available);
                var line = new EditLine
                {
                    Item = it,
                    Qty = it.Quantity,
                    MaxQty = maxQty
                };
                listPanel.Children.Add(BuildEditLineCard(line, Recalc, cardBrush, borderBrush, muted, green, red, inputBg));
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
            _editOverlay = overlay;

            Recalc();
        }

        private Border BuildEditLineCard(EditLine line, Action recalc, Brush cardBrush, Brush borderBrush,
                                         Brush muted, Brush green, Brush red, Brush inputBg)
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

            sp.Children.Add(new TextBlock
            {
                Text = $"Narx: {line.UnitPrice:N0} so'm/dona   \u2022   omborda: {(line.Item.Product?.TotalPieces ?? 0)} dona",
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
                Text = line.Qty.ToString(), Width = 70, Height = 34, FontSize = 16, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Background = inputBg, Foreground = Brushes.White, CaretBrush = Brushes.White,
                BorderBrush = borderBrush, BorderThickness = new Thickness(1)
            };
            var remove = new Button { Content = "\uD83D\uDDD1 Olib tashlash", Height = 34, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(12, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };

            line.LineText = new TextBlock
            {
                FontSize = 12,
                Foreground = green,
                TextAlignment = TextAlignment.Right,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            };

            void UpdateLineText()
            {
                if (line.Qty <= 0)
                {
                    line.LineText.Text = "Olib tashlanadi (omborga qaytadi)";
                    line.LineText.Foreground = red;
                }
                else
                {
                    line.LineText.Text = $"Qator: {line.LineTotal:N0} so'm";
                    line.LineText.Foreground = green;
                }
            }

            void SetQty(int q)
            {
                if (q < 0) q = 0;
                if (q > line.MaxQty) q = line.MaxQty;
                line.Qty = q;
                if (line.QtyBox.Text != q.ToString()) line.QtyBox.Text = q.ToString();
                UpdateLineText();
                recalc();
            }

            minus.Click += (_, _) => SetQty(line.Qty - 1);
            plus.Click += (_, _) => SetQty(line.Qty + 1);
            remove.Click += (_, _) => SetQty(0);
            line.QtyBox.TextChanged += (_, _) =>
            {
                var digits = new string((line.QtyBox.Text ?? "").Where(char.IsDigit).ToArray());
                int q = int.TryParse(digits, out var v) ? v : 0;
                int clamped = Math.Max(0, Math.Min(line.MaxQty, q));
                line.Qty = clamped;
                if (clamped != q)
                {
                    line.QtyBox.Text = clamped.ToString();
                    line.QtyBox.CaretIndex = line.QtyBox.Text.Length;
                }
                UpdateLineText();
                recalc();
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(minus);
            row.Children.Add(line.QtyBox);
            row.Children.Add(plus);
            row.Children.Add(remove);
            sp.Children.Add(row);

            sp.Children.Add(line.LineText);
            UpdateLineText();

            card.Child = sp;
            return card;
        }
    }
}
