using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  ALOQA BANNERI
    //  Har bir asosiy oynaga (admin/buxgalter/kassir/login) avtomatik
    //  ravishda pastki banner qo'shadi. Server uzilsa qizil banner:
    //  "aloqa uzuldi ... offline rejim ...", tiklansa yashil "tiklandi"
    //  (bir necha soniyada o'zi yo'qoladi). Oyna tuzilishini BUZMAYDI:
    //  banner mavjud ildiz panelga ustma-ust (overlay) qo'shiladi, hech
    //  narsa qayta yaratilmaydi (Loaded qayta ishga tushmaydi).
    // ===================================================================
    public static class ConnectivityBanner
    {
        private static readonly HashSet<Window> _attached = new();

        // Faqat asosiy panellarga qo'shamiz (dialog oynalarga emas).
        private static readonly HashSet<string> _allow = new(StringComparer.Ordinal)
        {
            "MainWindow", "CashierWindow", "LoginWindow", "OrderHistoryWindow"
        };

        public static void AttachTo(Window w)
        {
            if (w == null) return;
            if (!_allow.Contains(w.GetType().Name)) return;
            if (_attached.Contains(w)) return;
            if (w.Content is not Panel root) return; // ildiz panel bo'lsagina (Grid va h.k.)

            _attached.Add(w);

            var banner = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D)),
                Padding = new Thickness(16, 10, 16, 10),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Visibility = Visibility.Collapsed
            };
            Panel.SetZIndex(banner, 100000);

            var txt = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            banner.Child = txt;

            // Grid bo'lsa - butun maydonni qoplashi uchun barcha satr/ustunlarga yoyamiz
            // (VerticalAlignment=Bottom bo'lgani uchun aynan pastda ko'rinadi).
            if (root is Grid g)
            {
                if (g.RowDefinitions.Count > 1) Grid.SetRowSpan(banner, g.RowDefinitions.Count);
                if (g.ColumnDefinitions.Count > 1) Grid.SetColumnSpan(banner, g.ColumnDefinitions.Count);
            }

            root.Children.Add(banner);

            DispatcherTimer? hideTimer = null;

            void ShowOffline()
            {
                hideTimer?.Stop();
                banner.Background = new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D));
                txt.Text = "\u26A0\uFE0F  Server bilan aloqa uzuldi. Iltimos ulanishni tekshiring. " +
                           "Hozirda oflayn (offline) rejimda ishlanmoqda \u2014 server tiklangach ma'lumotlar avtomatik sinxronlanadi.";
                banner.Visibility = Visibility.Visible;
            }

            void ShowReconnected()
            {
                banner.Background = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
                txt.Text = "\u2705  Server bilan aloqa tiklandi. Ma'lumotlar avtomatik sinxronlandi.";
                banner.Visibility = Visibility.Visible;
                hideTimer?.Stop();
                hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                hideTimer.Tick += (_, _) => { hideTimer!.Stop(); banner.Visibility = Visibility.Collapsed; };
                hideTimer.Start();
            }

            // Boshlang'ich holat
            if (!ConnectionManager.IsOnline) ShowOffline();

            Action<bool> onStatus = (online) =>
            {
                try
                {
                    w.Dispatcher.Invoke(() =>
                    {
                        if (!online) ShowOffline();
                        else ShowReconnected();
                    });
                }
                catch { }
            };
            ConnectionManager.StatusChanged += onStatus;

            w.Closed += (_, _) =>
            {
                ConnectionManager.StatusChanged -= onStatus;
                _attached.Remove(w);
                try { hideTimer?.Stop(); } catch { }
            };
        }
    }
}
