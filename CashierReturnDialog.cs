using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // Kassir uchun QAYTARISH (VOZVRAT) oynasi.
    // Mijoz sotib olgan har bir mahsulot ko'rsatiladi: olingan, avval qaytarilgan,
    // qolgan. Kassir har biridan nechta qaytarishni tanlaydi (0..qolgan). Pastda
    // qaytariladigan naqd summa (chegirma va to'langan ulush hisobga olingan)
    // ko'rinadi. "Vozvrat qilish" bosilganda serverga yuboriladi (api/Returns).
    public class CashierReturnDialog : Window
    {
        public bool Submitted { get; private set; }

        private readonly OrderDto _order;
        private readonly int _cashierId;
        private readonly List<RLine> _lines = new();

        private TextBlock _txtRefund = null!;
        private TextBlock _txtDebtCut = null!;
        private Button _btnSave = null!;

        private static readonly Brush BgBrush      = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20));
        private static readonly Brush CardBrush    = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
        private static readonly Brush BorderBrushC = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
        private static readonly Brush MutedBrush   = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        private static readonly Brush GreenBrush   = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
        private static readonly Brush InputBg      = new SolidColorBrush(Color.FromRgb(0x10, 0x1A, 0x2C));

        private class RLine
        {
            public OrderItemDto Item = null!;
            public int Remaining;
            public int ReturnQty;
            public TextBox QtyBox = null!;
        }

        public CashierReturnDialog(OrderDto order, int cashierId)
        {
            _order = order;
            _cashierId = cashierId;

            Title = $"Vozvrat \u2014 Chek #{order.Id}";
            Width = 640;
            Height = 720;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = BgBrush;

            var root = new DockPanel { Margin = new Thickness(18) };

            var header = new TextBlock
            {
                Text = "\u21A9\uFE0F  Mahsulotni qaytarish (vozvrat)",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var sub = new TextBlock
            {
                Text = "Qaysi mahsulotni va nechtadan qaytarishni tanlang. Qaytarilgan tovar omborga qaytadi, pul kassadan chiqadi va chek yangilanadi.",
                FontSize = 12,
                Foreground = MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(sub, Dock.Top);
            root.Children.Add(sub);

            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            _txtRefund  = SummaryRow(bottom, "Naqd qaytariladi:", GreenBrush, 18, true);
            _txtDebtCut = SummaryRow(bottom, "Mijoz qarzidan ayriladi:", MutedBrush);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            _btnSave = new Button
            {
                Content = "\u21A9\uFE0F  Vozvrat qilish",
                Width = 180,
                Height = 44,
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            _btnSave.Click += async (_, _) => await SubmitAsync();
            var btnCancel = new Button
            {
                Content = "Bekor qilish",
                Width = 120,
                Height = 44,
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnCancel.Click += (_, _) => DialogResult = false;
            btnPanel.Children.Add(_btnSave);
            btnPanel.Children.Add(btnCancel);
            bottom.Children.Add(btnPanel);
            root.Children.Add(bottom);

            var listPanel = new StackPanel();
            foreach (var it in order.Items)
            {
                int remaining = it.Quantity - it.ReturnedQuantity;
                var line = new RLine { Item = it, Remaining = remaining, ReturnQty = 0 };
                listPanel.Children.Add(BuildLineCard(line));
                _lines.Add(line);
            }
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = listPanel
            };
            root.Children.Add(scroll);

            Content = root;
            Recalc();
        }

        private TextBlock SummaryRow(Panel parent, string label, Brush valueColor, double size = 13, bool bold = false)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = new TextBlock { Text = label, FontSize = size, Foreground = MutedBrush, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };
            var v = new TextBlock { FontSize = size, Foreground = valueColor, TextAlignment = TextAlignment.Right, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold };
            Grid.SetColumn(v, 1);
            g.Children.Add(l); g.Children.Add(v);
            parent.Children.Add(g);
            return v;
        }

        private Border BuildLineCard(RLine line)
        {
            var card = new Border
            {
                Background = CardBrush,
                BorderBrush = BorderBrushC,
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
                Foreground = MutedBrush,
                Margin = new Thickness(0, 2, 0, 8),
                TextWrapping = TextWrapping.Wrap
            });

            var minus = new Button { Content = "\u2212", Width = 34, Height = 34, FontSize = 18, Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)), Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            var plus = new Button { Content = "+", Width = 34, Height = 34, FontSize = 18, Margin = new Thickness(8, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)), Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            line.QtyBox = new TextBox
            {
                Text = "0",
                Width = 70,
                Height = 34,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = InputBg,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = BorderBrushC,
                BorderThickness = new Thickness(1)
            };
            var all = new Button { Content = "Hammasi", Height = 34, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(12, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), Foreground = Brushes.White, BorderThickness = new Thickness(0) };

            bool disabled = line.Remaining <= 0;
            minus.IsEnabled = plus.IsEnabled = all.IsEnabled = !disabled;
            line.QtyBox.IsEnabled = !disabled;

            if (disabled)
            {
                line.QtyBox.Text = "0";
                sp.Children.Add(WrapRow(minus, line.QtyBox, plus, all));
                sp.Children.Add(new TextBlock { Text = "Bu mahsulot to'liq qaytarilgan.", FontSize = 11, Foreground = MutedBrush, Margin = new Thickness(0, 6, 0, 0) });
                card.Child = sp;
                return card;
            }

            void SetQty(int q)
            {
                if (q < 0) q = 0;
                if (q > line.Remaining) q = line.Remaining;
                line.ReturnQty = q;
                if (line.QtyBox.Text != q.ToString())
                    line.QtyBox.Text = q.ToString();
                Recalc();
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
                Recalc();
            };

            sp.Children.Add(WrapRow(minus, line.QtyBox, plus, all));
            card.Child = sp;
            return card;
        }

        private static StackPanel WrapRow(params UIElement[] els)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var e in els) row.Children.Add(e);
            return row;
        }

        private void Recalc()
        {
            double originalItemsSum = _order.Items.Sum(i => i.Quantity * i.Price);
            double discountRatio = originalItemsSum > 0.5 ? _order.TotalSum / originalItemsSum : 1.0;
            double selectedValue = _lines.Sum(l => l.ReturnQty * l.Item.Price);
            double refundAfterDiscount = Math.Round(selectedValue * discountRatio);
            double paidRatio = _order.TotalSum > 0.5 ? Math.Min(1.0, _order.PaidSum / _order.TotalSum) : 1.0;
            double cashRefund = Math.Round(refundAfterDiscount * paidRatio);
            double debtReduced = Math.Round(refundAfterDiscount - cashRefund);

            _txtRefund.Text = $"{cashRefund:N0} so'm";
            _txtDebtCut.Text = debtReduced > 0.5 ? $"{debtReduced:N0} so'm" : "\u2014";
            _btnSave.IsEnabled = _lines.Any(l => l.ReturnQty > 0);
        }

        private async Task SubmitAsync()
        {
            var items = _lines.Where(l => l.ReturnQty > 0)
                .Select(l => new { OrderItemId = l.Item.Id, Quantity = l.ReturnQty })
                .ToList();
            if (items.Count == 0)
            {
                MessageBox.Show("Kamida bitta mahsulotdan qaytarish miqdorini tanlang.", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Tanlangan mahsulotlar qaytarilsinmi?\n\nNaqd qaytariladi: {_txtRefund.Text}\n\nTovar omborga qaytariladi va chek yangilanadi.",
                "Vozvratni tasdiqlang", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _btnSave.IsEnabled = false;
            _btnSave.Content = "\u23F3  Qaytarilmoqda...";
            try
            {
                var body = new { OrderId = _order.Id, CashierId = _cashierId, Items = items };
                var (ok, _, respBody) = await ApiClient.PostDetailedAsync("api/Returns", body);
                if (ok)
                {
                    Submitted = true;
                    DialogResult = true;
                }
                else
                {
                    string msg = string.IsNullOrWhiteSpace(respBody) ? "Qaytarishda xatolik." : respBody;
                    MessageBox.Show(msg, "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Server xatosi: {ex.Message}", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _btnSave.Content = "\u21A9\uFE0F  Vozvrat qilish";
                _btnSave.IsEnabled = _lines.Any(l => l.ReturnQty > 0);
            }
        }
    }
}
