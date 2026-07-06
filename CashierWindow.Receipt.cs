using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  CHEK OVERLAY
    //  Chekni ALOHIDA oyna emas, balki KASSIR OYNASINING O'ZIDA (ustma-ust)
    //  ko'rsatadi. Sotuvdan keyin chek shu yerda chiqadi va avtomatik chop
    //  etiladi. Tugmalar: "Qayta chiqarish" va "Yopish".
    // ===================================================================
    public partial class CashierWindow
    {
        private Border? _receiptOverlay;

        private void ShowReceiptOverlay(Func<FrameworkElement> build, int receiptId)
        {
            string title = receiptId > 0 ? $"Chek #{receiptId}" : "Chek";

            // Ildiz panel bo'lmasa - hech bo'lmasa chop etamiz (himoya).
            if (this.Content is not Panel root)
            {
                ReceiptPrinter.Print(build, title, auto: true);
                return;
            }

            CloseReceiptOverlay();

            // Yarim shaffof qora fon (butun kassir oynasini qoplaydi)
            var overlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xB4, 0x00, 0x00, 0x00)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Panel.SetZIndex(overlay, 200000);
            if (root is Grid g)
            {
                if (g.RowDefinitions.Count > 1) Grid.SetRowSpan(overlay, g.RowDefinitions.Count);
                if (g.ColumnDefinitions.Count > 1) Grid.SetColumnSpan(overlay, g.ColumnDefinitions.Count);
            }

            // Markazdagi karta
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16),
                Width = 360,
                MaxHeight = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var dock = new DockPanel();

            var header = new TextBlock
            {
                Text = "\uD83E\uDDFE  " + title,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(2, 0, 0, 10)
            };
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            var bottom = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            var hint = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            bottom.Children.Add(hint);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var btnReprint = new Button
            {
                Content = "\uD83D\uDDA8  Qayta chiqarish",
                Height = 44,
                Width = 190,
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                FontSize = 14
            };
            btnReprint.Click += (_, _) => ReceiptPrinter.Print(build, title, auto: false);

            var btnClose = new Button
            {
                Content = "Yopish",
                Height = 44,
                Width = 120,
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FontSize = 14
            };
            btnClose.Click += (_, _) => CloseReceiptOverlay();

            btns.Children.Add(btnReprint);
            btns.Children.Add(btnClose);
            bottom.Children.Add(btns);
            dock.Children.Add(bottom);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            scroll.Content = new Border
            {
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = build()
            };
            dock.Children.Add(scroll);

            card.Child = dock;
            overlay.Child = card;

            root.Children.Add(overlay);
            _receiptOverlay = overlay;

            // Avtomatik chop etish (standart printer PDF/XPS bo'lsa - o'tkazib yuboradi).
            var res = ReceiptPrinter.Print(build, title, auto: true);
            if (res == PrintResult.SkippedVirtual)
            {
                hint.Text = "\u26A0\uFE0F Standart printer PDF/XPS bo'lgani uchun avtomatik chop etilmadi. " +
                            "Haqiqiy printerni Windows'da standart qilib qo'ying yoki \u201CQayta chiqarish\u201D ni bosing.";
                hint.Visibility = Visibility.Visible;
            }
        }

        private void CloseReceiptOverlay()
        {
            if (_receiptOverlay != null && this.Content is Panel root)
            {
                try { root.Children.Remove(_receiptOverlay); } catch { }
            }
            _receiptOverlay = null;
        }
    }
}
