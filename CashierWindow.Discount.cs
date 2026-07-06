using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // Kassir panelida buyurtma tafsilotidagi "Skidka" tugmasi.
    // Bu fayl partial class - mavjud CashierWindow ga FAQAT qo'shimcha funksiya
    // qo'shadi, hech narsani o'zgartirmaydi yoki o'chirmaydi.
    public partial class CashierWindow
    {
        private static readonly bool _discountHookInstalled = InstallDiscountHook();

        private static bool InstallDiscountHook()
        {
            EventManager.RegisterClassHandler(
                typeof(CashierWindow),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is CashierWindow cw) cw.InitDiscountButton();
                }));
            return true;
        }

        private Button? _btnDiscount;

        // Buyurtma mahsulotlari paneli (PanelItems) ichidagi DockPanel ga
        // sarlavhadan keyin ko'k "Skidka" tugmasini qo'shadi.
        private void InitDiscountButton()
        {
            try
            {
                if (_btnDiscount != null) return;
                if (PanelItems?.Child is not DockPanel dock) return;

                TextBlock? headerTb = null;
                foreach (var child in dock.Children)
                {
                    if (child is TextBlock tb) { headerTb = tb; break; }
                }

                var btn = new Button
                {
                    Content = "\uD83C\uDFF7  Skidka",
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(14, 5, 14, 5),
                    Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontWeight = FontWeights.SemiBold
                };
                DockPanel.SetDock(btn, Dock.Top);
                btn.Click += BtnDiscount_Click;

                int idx = headerTb != null ? dock.Children.IndexOf(headerTb) + 1 : 0;
                dock.Children.Insert(idx, btn);
                _btnDiscount = btn;
            }
            catch { /* qo'shimcha funksiya - xato bo'lsa ham asosiy ish buzilmaydi */ }
        }

        // Chegirma endi ALOHIDA oyna emas - kassir oynasining o'zida (overlay) ochiladi.
        private void BtnDiscount_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null || _selectedOrder.Items == null || _selectedOrder.Items.Count == 0)
            {
                MessageBox.Show("Avval buyurtmani tanlang.", "Skidka",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ShowDiscountOverlay(_selectedOrder);
        }
    }
}
