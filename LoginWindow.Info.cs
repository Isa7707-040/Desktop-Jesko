using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // LoginWindow ning qo'shimcha qismi: serverni avtomatik topish va
    // "Yo'riqnoma" (tizim haqida to'liq ma'lumot) oynasi.
    // Asosiy LoginWindow.xaml.cs ga deyarli tegmaymiz — shu partial faylda qo'shamiz.
    public partial class LoginWindow
    {
        // ----------- "Yo'riqnoma" tugmasi (chap panel pastida) -----------
        // ----------- "Yo'riqnoma" tugmasi (chap panel pastida) -----------
        private void AddInfoButton()
        {
            try
            {
                var btn = new Button
                {
                    Content = "ℹ️",
                    ToolTip = "Yo'riqnoma",
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(56, 0, 0, 32), // Eng birinchi tugma
                    Width = 42,
                    Height = 42,
                    FontSize = 18,
                    Cursor = Cursors.Hand
                };
                try { btn.Style = (Style)FindResource("GhostButton"); } catch { }
                btn.Click += (s, e) => ShowInfoDialog();
                BrandPanel.Children.Add(btn);
            }
            catch { /* tugma qo'shilmasa ham login ishlayveradi */ }
        }

        // ----------- Serverni avtomatik topish -----------
        private async Task AutoConnectAsync()
        {
            try
            {
                // 1) Saqlangan manzil ishlayotgan bo'lsa — hech narsa qilmaymiz.
                if (await ApiClient.PingAsync()) return;

                // 2) Tarmoqdan serverni qidiramiz (UDP broadcast).
                var found = await ServerDiscovery.DiscoverAsync();
                if (found == null || found.Count == 0) return; // topilmadi — qo'lda sozlash qoladi

                DiscoveredServer? chosen;
                if (found.Count == 1)
                    chosen = found[0];
                else
                    chosen = ShowServerPicker(found); // bir nechta server — foydalanuvchi tanlaydi

                if (chosen != null)
                    ApplyServer(chosen);
            }
            catch { /* avtomatik topish ixtiyoriy — xato bo'lsa qo'lda sozlash qoladi */ }
        }

        // Topilgan serverni joriy manzil sifatida o'rnatadi va saqlaydi.
        private void ApplyServer(DiscoveredServer s)
        {
            try
            {
                ApiClient.SetBaseUrl(s.Url);
                var cfg = ClientConfig.Load();
                cfg.ServerUrl = s.Url;
                cfg.Save();
            }
            catch { }
        }

        // Bir nechta server topilganda tanlash oynasi (modal). Tanlangani qaytaradi yoki null.
        private DiscoveredServer? ShowServerPicker(List<DiscoveredServer> servers)
        {
            DiscoveredServer? result = null;
            try
            {
                var root = new StackPanel();

                var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14), LastChildFill = false };
                var closeBtn = new Button
                {
                    Content = "\u2715",
                    Width = 30, Height = 30, FontSize = 14,
                    Background = Brushes.Transparent,
                    Foreground = B("#94A3B8"),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                DockPanel.SetDock(closeBtn, Dock.Right);
                titleRow.Children.Add(closeBtn);
                titleRow.Children.Add(new TextBlock
                {
                    Text = "\uD83D\uDDA7  Server tanlang",
                    FontSize = 16, FontWeight = FontWeights.Bold,
                    Foreground = B("#F8FAFC"),
                    VerticalAlignment = VerticalAlignment.Center
                });
                root.Children.Add(titleRow);

                root.Children.Add(new TextBlock
                {
                    Text = "Tarmoqda bir nechta server topildi. Qaysisiga ulanishni tanlang.",
                    FontSize = 12, Foreground = B("#94A3B8"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 14)
                });

                Window win = null!;

                foreach (var srv in servers)
                {
                    var captured = srv;
                    var tb = new TextBlock
                    {
                        Text = $"{srv.Name}  \u2014  {srv.Url}",
                        FontSize = 14,
                        Foreground = B("#E2E8F0"),
                        TextWrapping = TextWrapping.Wrap
                    };
                    var row = new Border
                    {
                        Background = B("#1E293B"),
                        BorderBrush = B("#334155"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(16, 11, 16, 11),
                        Margin = new Thickness(0, 0, 0, 8),
                        Cursor = Cursors.Hand,
                        Child = tb
                    };
                    row.MouseLeftButtonDown += (s, e) =>
                    {
                        e.Handled = true;
                        result = captured;
                        win?.Close();
                    };
                    root.Children.Add(row);
                }

                var outer = new Border
                {
                    CornerRadius = new CornerRadius(20),
                    Background = B("#0F172A"),
                    BorderBrush = B("#1E293B"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(24, 20, 24, 22),
                    Child = new ScrollViewer
                    {
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        MaxHeight = 480,
                        Content = root
                    }
                };

                win = new Window
                {
                    Title = "Server tanlash",
                    Width = 420,
                    SizeToContent = SizeToContent.Height,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    Content = outer
                };

                closeBtn.Click += (s, e) => win.Close();
                outer.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ButtonState == MouseButtonState.Pressed) { try { win.DragMove(); } catch { } }
                };

                win.ShowDialog();
            }
            catch { }
            return result;
        }

        // ----------- "Yo'riqnoma" oynasi (tizim haqida to'liq ma'lumot) -----------
        private void ShowInfoDialog()
        {
            try
            {
                var root = new StackPanel();

                var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 16), LastChildFill = false };
                var closeBtn = new Button
                {
                    Content = "\u2715",
                    Width = 30, Height = 30, FontSize = 14,
                    Background = Brushes.Transparent,
                    Foreground = B("#94A3B8"),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                DockPanel.SetDock(closeBtn, Dock.Right);
                titleRow.Children.Add(closeBtn);
                titleRow.Children.Add(new TextBlock
                {
                    Text = "\u2139\uFE0F  JESKO \u2014 Yo'riqnoma",
                    FontSize = 17, FontWeight = FontWeights.Bold,
                    Foreground = B("#F8FAFC"),
                    VerticalAlignment = VerticalAlignment.Center
                });
                root.Children.Add(titleRow);

                root.Children.Add(InfoHeading("Bu tizim nima?"));
                root.Children.Add(InfoText("JESKO \u2014 do'kon/savdo uchun hisob-kitob tizimi. Bitta kompyuter \"server\" bo'ladi (barcha ma'lumotlar shu yerda saqlanadi), qolgan kompyuterlar esa Desktop ilova orqali shu serverga ulanib ishlaydi."));

                root.Children.Add(InfoHeading("Qanday ishlaydi?"));
                root.Children.Add(InfoText("1) Server kompyuterga JESKO Server o'rnatiladi va ishga tushiriladi (soat yonida \"J\" ikonka turadi).\n2) Boshqa kompyuterlarga Desktop ilova o'rnatiladi.\n3) Desktop ilova bitta WiFi/tarmoqdagi serverni O'ZI topadi va ulanadi \u2014 IP yozish shart emas."));

                root.Children.Add(InfoHeading("Birinchi kirish"));
                root.Children.Add(InfoText("Login: admin\nParol: admin123\n(Keyin parolni o'zgartirish tavsiya etiladi.)"));

                root.Children.Add(InfoHeading("Talablar"));
                root.Children.Add(InfoText("\u2022 Server va boshqa kompyuterlar bitta WiFi/router'ga ulangan bo'lsin.\n\u2022 Server kompyuteri yoniq turishi kerak.\n\u2022 Internet shart emas \u2014 hammasi mahalliy tarmoqda ishlaydi."));

                root.Children.Add(InfoHeading("Maxfiylik va xavfsizlik"));
                root.Children.Add(InfoText("\u2022 Barcha ma'lumotlar faqat sizning server kompyuteringizda (SQLite bazada) saqlanadi.\n\u2022 Ma'lumotlar internetga chiqmaydi \u2014 faqat mahalliy tarmoq (LAN) ichida.\n\u2022 Har bir foydalanuvchi o'z login/paroli va roli (Admin/Kassir/Buxgalter) bo'yicha kiradi."));

                root.Children.Add(InfoHeading("Ishlab chiquvchi"));
                root.Children.Add(InfoText("JESKO jamoasi tomonidan ishlab chiqilgan."));

                root.Children.Add(InfoHeading("Aloqa (Admin)"));
                foreach (var ph in new[] { "+998 91 689 77 07", "+998 33 689 77 07", "+998 33 146 12 13" })
                    root.Children.Add(new TextBlock { Text = ph, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = B("#FCD34D"), Margin = new Thickness(0, 0, 0, 3) });

                var okBtn = new Button
                {
                    Content = "Yopish",
                    Height = 42,
                    Margin = new Thickness(0, 18, 0, 0),
                    Cursor = Cursors.Hand
                };
                try { okBtn.Style = (Style)FindResource("GoldButton"); } catch { }
                root.Children.Add(okBtn);

                var outer = new Border
                {
                    CornerRadius = new CornerRadius(20),
                    Background = B("#0F172A"),
                    BorderBrush = B("#1E293B"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(24, 20, 24, 22),
                    Child = new ScrollViewer
                    {
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        MaxHeight = 560,
                        Content = root
                    }
                };

                var win = new Window
                {
                    Title = "Yo'riqnoma",
                    Width = 440,
                    SizeToContent = SizeToContent.Height,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    Content = outer
                };

                closeBtn.Click += (s, e) => win.Close();
                okBtn.Click += (s, e) => win.Close();
                outer.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ButtonState == MouseButtonState.Pressed) { try { win.DragMove(); } catch { } }
                };

                win.ShowDialog();
            }
            catch { }
        }

        // Sarlavhacha (oltin rang)
        private TextBlock InfoHeading(string text) => new TextBlock
        {
            Text = text,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = B("#FCD34D"),
            Margin = new Thickness(0, 12, 0, 4)
        };

        // Oddiy matn (och kulrang, o'ralib ketadigan)
        private TextBlock InfoText(string text) => new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = B("#E2E8F0"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19
        };
    }
}
