using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Newtonsoft.Json;

namespace StoreSystem.Desktop
{
    public partial class LoginWindow : Window
    {
        private bool _isPasswordVisible;

        // MainWindow baza tozalangach buni true qiladi — login oynada eslatma ko'rsatiladi
        public static bool ShowResetNotice;

        // ═════════════════════════════════════════════════════
        //  GLOBAL HANDLER — LoginWindow turi birinchi ishlatilganda (App startda
        //  new LoginWindow() chaqirilganda) bir marta ro'yxatdan o'tadi. Shu orqali:
        //   • har bir asosiy oyna (Login, Desktop, Kassir) tanlangan ekran o'lchamiga moslanadi
        //   • Admin panel (MainWindow) qo'shimcha funksiyalari (statistika/Excel/qarz) ulanadi
        //  App.xaml.cs ga umuman tegilmaydi — boshqa hech narsa buzilmaydi.
        // ═════════════════════════════════════════════════════
        static LoginWindow()
        {
            try
            {
                EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((s, e) =>
                    {
                        if (s is not Window w) return;
                        try { DisplaySettings.Apply(w); } catch { }
                        if (w is MainWindow mw) { try { mw.InitExtras(); } catch { } }
                    }));
            }
            catch { }
        }

        public LoginWindow()
        {
            InitializeComponent();
            ThemeManager.ApplyToWindow(this);
            ThemeManager.HookToggleButton(BtnTheme);
            ScreenFit.Apply(this); // har qanday monitor o'lchamiga moslaydi
            this.Loaded += LoginWindow_Loaded; // Oyna ochilganda serverdan tortish uchun
        }

        private async void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            AddLicenseButton();    // Chap panelga kichik \"Litsenziya holati\" tugmasi
            AddScreenSizeButton(); // Chap panelga \"Ekran o'lchami\" tugmasi
            AddInfoButton();       // Chap panelga \"Yo'riqnoma\" tugmasi (tizim haqida to'liq ma'lumot)

            // Serverni avtomatik topishga urinamiz — IP qo'lda yozish shart bo'lmasligi uchun.
            // (LoginWindow.Info.cs ichida; xato bo'lsa ham login davom etadi.)
            await AutoConnectAsync();

            await LoadUsers();

            // Baza tozalangandan keyin: eslatmani ko'rsatamiz va Admin'ni avtomatik tanlaymiz
            if (ShowResetNotice)
            {
                ShowResetNotice = false;
                ResetNoticeBanner.Visibility = Visibility.Visible;
                TrySelectAdmin();
            }

            CmbUsers.Focus(); // Kursorni birinchi maydonga (foydalanuvchi) qo'yamiz
        }

        // ----------- LITSENZIYA HOLATI: kichik tugma + popup oyna -----------
        // Asosiy XAML faylga tegmasdan, chap \"BrandPanel\" pastiga kichik tugma qo'yamiz.
        // Tugma bosilganda ma'lumotlar alohida oynachada chiqadi (hech narsaning ustiga tushmaydi).
        private void AddLicenseButton()
        {
            try
            {
                var btn = new Button
                {
                    Content = "🔒",
                    ToolTip = "Litsenziya holati",
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(156, 0, 0, 32), // Uchinchi tugma
                    Width = 42,
                    Height = 42,
                    FontSize = 18,
                    Cursor = Cursors.Hand
                };
                try { btn.Style = (Style)FindResource("GhostButton"); } catch { }
                btn.Click += (s, e) => ShowLicenseDialog();
                BrandPanel.Children.Add(btn);
            }
            catch { }
        }

        // ----------- EKRAN O'LCHAMI: kichik tugma + tanlash oynasi -----------
        private void AddScreenSizeButton()
        {
            try
            {
                var btn = new Button
                {
                    Content = "🖥",
                    ToolTip = "Ekran o'lchami",
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(106, 0, 0, 32), // Ikkinchi tugma (yonma-yon)
                    Width = 42,
                    Height = 42,
                    FontSize = 18,
                    Cursor = Cursors.Hand
                };
                try { btn.Style = (Style)FindResource("GhostButton"); } catch { }
                btn.Click += (s, e) => ShowScreenSizeDialog();
                BrandPanel.Children.Add(btn);
            }
            catch { }
        }

        // Ekran o'lchamlari ro'yxatini popup oynada ko'rsatadi
        private void ShowScreenSizeDialog()
        {
            try
            {
                var current = DisplaySettings.Load();
                var options = new (string label, int w, int h)[]
                {
                    ("Avto (to'liq ekran)", 0, 0),
                    ("1024 \u00D7 768", 1024, 768),
                    ("1280 \u00D7 720", 1280, 720),
                    ("1280 \u00D7 800", 1280, 800),
                    ("1366 \u00D7 768", 1366, 768),
                    ("1440 \u00D7 900", 1440, 900),
                    ("1600 \u00D7 900", 1600, 900),
                    ("1680 \u00D7 1050", 1680, 1050),
                    ("1920 \u00D7 1080", 1920, 1080),
                    ("1920 \u00D7 1200", 1920, 1200),
                    ("2560 \u00D7 1440", 2560, 1440),
                };

                var root = new StackPanel();

                // Sarlavha qatori: nom + yopish (✕)
                var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14), LastChildFill = false };
                var closeBtn = new Button
                {
                    Content = "\u2715",
                    Width = 30,
                    Height = 30,
                    FontSize = 14,
                    Background = Brushes.Transparent,
                    Foreground = B("#94A3B8"),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                DockPanel.SetDock(closeBtn, Dock.Right);
                titleRow.Children.Add(closeBtn);
                titleRow.Children.Add(new TextBlock
                {
                    Text = "\uD83D\uDDA5  Ekran o'lchami",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = B("#F8FAFC"),
                    VerticalAlignment = VerticalAlignment.Center
                });
                root.Children.Add(titleRow);

                root.Children.Add(new TextBlock
                {
                    Text = "Kerakli o'lchamni tanlang. Tanlov barcha oynalarga (Login, Desktop, Kassir) darhol qo'llanadi.",
                    FontSize = 12,
                    Foreground = B("#94A3B8"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 14)
                });

                Window win = null!;

                foreach (var opt in options)
                {
                    bool isCur = (opt.w == 0 && !current.IsFixed) ||
                                 (current.IsFixed && opt.w == current.Width && opt.h == current.Height);
                    var captured = opt;
                    var row = MakeSizeRow(opt.label, isCur);
                    row.MouseLeftButtonDown += (s, e) =>
                    {
                        e.Handled = true;       // outer DragMove ishlamasin
                        win?.Close();
                        ApplyScreenChoice(captured.w, captured.h);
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
                        MaxHeight = 540,
                        Content = root
                    }
                };

                win = new Window
                {
                    Title = "Ekran o'lchami",
                    Width = 380,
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
        }

        // Bitta tanlanadigan qator (ekran o'lchami)
        private Border MakeSizeRow(string label, bool isCur)
        {
            var tb = new TextBlock
            {
                Text = (isCur ? "\u2713  " : "") + label,
                FontSize = 14,
                FontWeight = isCur ? FontWeights.Bold : FontWeights.Normal,
                Foreground = B(isCur ? "#FCD34D" : "#E2E8F0"),
                VerticalAlignment = VerticalAlignment.Center
            };
            return new Border
            {
                Background = B("#1E293B"),
                BorderBrush = B(isCur ? "#F59E0B" : "#334155"),
                BorderThickness = new Thickness(isCur ? 2 : 1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 11, 16, 11),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                Child = tb
            };
        }

        // Tanlangan o'lchamni saqlaydi va barcha ochiq oynalarga qo'llaydi
        private void ApplyScreenChoice(int w, int h)
        {
            try
            {
                var ds = DisplaySettings.Load();
                if (w == 0) { ds.Mode = "Auto"; }
                else { ds.Mode = "Fixed"; ds.Width = w; ds.Height = h; }
                ds.Save();

                foreach (Window win in Application.Current.Windows)
                {
                    try { DisplaySettings.Apply(win); } catch { }
                }

                MessageBox.Show(
                    w == 0
                        ? "Avto (to'liq ekran) rejimi saqlandi.\n\nBarcha oynalar to'liq ekranda ochiladi."
                        : $"Ekran o'lchami {w}\u00D7{h} saqlandi.\n\nBarcha oynalar (Login, Desktop, Kassir) shu o'lchamga moslanadi.",
                    "JESKO \u2014 Ekran o'lchami", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Saqlashda xato: " + ex.Message, "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Litsenziya ma'lumotlarini alohida popup oynada ko'rsatadi
        private void ShowLicenseDialog()
        {
            try
            {
                var content = BuildLicenseContent();

                var root = new StackPanel();

                // Sarlavha qatori: nom + yopish (✕)
                var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 16), LastChildFill = false };
                var closeBtn = new Button
                {
                    Content = "✕",
                    Width = 30,
                    Height = 30,
                    FontSize = 14,
                    Background = Brushes.Transparent,
                    Foreground = B("#94A3B8"),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                DockPanel.SetDock(closeBtn, Dock.Right);
                titleRow.Children.Add(closeBtn);
                titleRow.Children.Add(new TextBlock
                {
                    Text = "\uD83D\uDD10  Litsenziya holati",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = B("#F8FAFC"),
                    VerticalAlignment = VerticalAlignment.Center
                });
                root.Children.Add(titleRow);

                root.Children.Add(content);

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
                    Child = root
                };

                var win = new Window
                {
                    Title = "Litsenziya holati",
                    Width = 400,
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

        // Litsenziya ma'lumotlari (holat + qatorlar + telefonlar) StackPanel ko'rinishida
        private StackPanel BuildLicenseContent()
        {
            var info = LicenseManager.GetStatus();

            string statusText, badgeBg, badgeFg;
            switch (info.Status)
            {
                case LicenseStatus.Active:       statusText = "FAOL";                badgeBg = "#14532D"; badgeFg = "#86EFAC"; break;
                case LicenseStatus.Expired:      statusText = "MUDDATI TUGAGAN";     badgeBg = "#4C1D1D"; badgeFg = "#FCA5A5"; break;
                case LicenseStatus.NotActivated: statusText = "FAOLLASHTIRILMAGAN";  badgeBg = "#3A2A10"; badgeFg = "#FCD34D"; break;
                case LicenseStatus.WrongMachine: statusText = "BOSHQA QURILMA";      badgeBg = "#4C1D1D"; badgeFg = "#FCA5A5"; break;
                case LicenseStatus.Tampered:     statusText = "SANA O'ZGARTIRILGAN"; badgeBg = "#4C1D1D"; badgeFg = "#FCA5A5"; break;
                default:                         statusText = "YAROQSIZ";            badgeBg = "#4C1D1D"; badgeFg = "#FCA5A5"; break;
            }

            var root = new StackPanel();

            // Holat belgisi
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            header.Children.Add(new TextBlock { Text = "Holat:", FontSize = 12, Foreground = B("#64748B"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            var badge = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 3, 10, 3), Background = B(badgeBg), VerticalAlignment = VerticalAlignment.Center };
            badge.Child = new TextBlock { Text = statusText, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = B(badgeFg) };
            header.Children.Add(badge);
            root.Children.Add(header);

            string daysLeft = info.Status == LicenseStatus.Active ? $"{info.DaysLeft} kun qoldi" : "—";
            string issued = info.Issued.HasValue ? info.Issued.Value.ToLocalTime().ToString("dd.MM.yyyy") : "—";
            string expiry = info.Expiry.HasValue ? info.Expiry.Value.ToLocalTime().ToString("dd.MM.yyyy") : "—";
            string duration = "—";
            if (info.Issued.HasValue && info.Expiry.HasValue)
            {
                int totalDays = (int)Math.Round((info.Expiry.Value - info.Issued.Value).TotalDays);
                int months = (int)Math.Round(totalDays / 30.0);
                duration = months > 0 ? $"{months} oy ({totalDays} kun)" : $"{totalDays} kun";
            }
            string fingerprint = LicenseManager.GetKeyFingerprint() ?? "—";

            root.Children.Add(Row("Qoldi:", daysLeft, info.Status == LicenseStatus.Active ? "#FCD34D" : "#94A3B8"));
            root.Children.Add(Row("Olingan:", issued, "#E2E8F0"));
            root.Children.Add(Row("Tugaydi:", expiry, "#E2E8F0"));
            root.Children.Add(Row("Muddat:", duration, "#E2E8F0"));
            root.Children.Add(Row("Qurilma:", info.MachineId, "#E2E8F0"));
            root.Children.Add(Row("Kalit:", fingerprint, "#7DD3FC"));

            // Ajratuvchi chiziq
            root.Children.Add(new Border { Height = 1, Background = B("#1E293B"), Margin = new Thickness(0, 10, 0, 12) });

            // Telefon raqamlar
            root.Children.Add(new TextBlock { Text = "\uD83D\uDCDE Aloqa uchun:", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = B("#94A3B8"), Margin = new Thickness(0, 0, 0, 6) });
            foreach (var ph in new[] { "+998 91 689 77 07", "+998 33 689 77 07", "+998 33 146 12 13" })
                root.Children.Add(new TextBlock { Text = ph, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = B("#FCD34D"), Margin = new Thickness(0, 0, 0, 3) });

            return root;
        }

        // Bitta qator: \"yorliq: qiymat\"
        private static StackPanel Row(string label, string value, string valueColor)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = B("#64748B"),
                Width = 78,
                VerticalAlignment = VerticalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = value,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = B(valueColor),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 250
            });
            return sp;
        }

        // Hex rangdan Brush yasaydi
        private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        // Ro'yxatdan Admin foydalanuvchisini avtomatik tanlaydi
        private void TrySelectAdmin()
        {
            if (CmbUsers.ItemsSource is System.Collections.Generic.IEnumerable<UserDto> users)
            {
                var admin = users.FirstOrDefault(u =>
                    string.Equals(u.Role, "Admin", System.StringComparison.OrdinalIgnoreCase))
                    ?? users.FirstOrDefault(u =>
                    string.Equals(u.Username, "admin", System.StringComparison.OrdinalIgnoreCase));
                if (admin != null)
                {
                    CmbUsers.SelectedValue = admin.Username;
                    PbPassword.Focus();
                }
            }
        }

        // Serverdan foydalanuvchilar ro'yxatini olib kelish
        private async Task LoadUsers()
        {
            try
            {
                var users = await ApiClient.GetAsync<List<UserDto>>("api/Users");
                if (users != null)
                {
                    CmbUsers.ItemsSource = users;
                    // Avtomatik tanlamaymiz — foydalanuvchi o'zi tanlaydi (placeholder ko'rinadi)
                }
            }
            catch
            {
                ShowError("Serverdan foydalanuvchilarni yuklab bo'lmadi.");
            }
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            await DoLogin();
        }

        private async void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await DoLogin();
        }

        private async Task DoLogin()
        {
            // Agar foydalanuvchi tanlanmagan bo'lsa
            if (CmbUsers.SelectedValue == null)
            {
                ShowError("Iltimos, ro'yxatdan foydalanuvchini tanlang!");
                return;
            }

            TxtError.Text = "";
            SetLoading(true);

            // 1-qadam: faqat server bilan aloqa (login). Bu yerdagi xato = server muammosi.
            UserDto? user;
            try
            {
                var raw = await ApiClient.PostRawAsync("api/Users/login", new
                {
                    Username = CmbUsers.SelectedValue.ToString(), // ComboBox'dan Username ni olamiz
                    Password = GetPassword()
                });

                user = JsonConvert.DeserializeObject<UserDto>(raw);
            }
            catch
            {
                ShowError("Server bilan aloqa yo'q. API ishlaydimi?");
                return;
            }
            finally
            {
                SetLoading(false);
            }

            if (user == null || user.Id == 0)
            {
                ShowError("Parol noto'g'ri!");
                return;
            }

            // 2-qadam: keyingi oynani ochamiz. Bu yerdagi xato (masalan oynaning
            // XAML xatosi) \"server yo'q\" deb YASHIRILMAYDI — global handler asl
            // sababni (InnerException) to'liq ko'rsatadi.
            Window next;
            if (user.Role == "Admin" || user.Role == "Accountant")
                next = new MainWindow(user);
            else if (user.Role == "Cashier")
                next = new CashierWindow(user);
            else
            {
                ShowError("Bu foydalanuvchi uchun Desktop ilova mavjud emas.");
                return;
            }

            next.Show();
            Close();
        }

        // ----------- UI yordamchi metodlari -----------

        // Joriy parolni qaytaradi (ko'rinadigan yoki yashirin maydondan)
        private string GetPassword()
        {
            return _isPasswordVisible ? TxtPasswordVisible.Text : PbPassword.Password;
        }

        // Yuklanish holatini boshqaradi (spinner + tugmani bloklash)
        private void SetLoading(bool isLoading)
        {
            BtnLogin.IsEnabled = !isLoading;
            CmbUsers.IsEnabled = !isLoading;
            PbPassword.IsEnabled = !isLoading;
            TxtPasswordVisible.IsEnabled = !isLoading;

            LoginContent.Visibility = isLoading ? Visibility.Collapsed : Visibility.Visible;
            LoginSpinner.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;

            var spinner = (Storyboard)FindResource("SpinnerStoryboard");
            if (isLoading)
                spinner.Begin(this, true);
            else
                spinner.Stop(this);
        }

        // Xato xabarini ko'rsatadi va \"shake\" animatsiyasini ishga tushiradi
        private void ShowError(string message)
        {
            TxtError.Text = message;
            var shake = (Storyboard)FindResource("ShakeStoryboard");
            shake.Begin(this);
        }

        // Parolni ko'rsatish / yashirish
        private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
        {
            _isPasswordVisible = !_isPasswordVisible;

            if (_isPasswordVisible)
            {
                TxtPasswordVisible.Text = PbPassword.Password;
                TxtPasswordVisible.Visibility = Visibility.Visible;
                PbPassword.Visibility = Visibility.Collapsed;
                BtnTogglePassword.Content = "\uD83D\uDE48";
                TxtPasswordVisible.Focus();
                TxtPasswordVisible.CaretIndex = TxtPasswordVisible.Text.Length;
            }
            else
            {
                PbPassword.Password = TxtPasswordVisible.Text;
                PbPassword.Visibility = Visibility.Visible;
                TxtPasswordVisible.Visibility = Visibility.Collapsed;
                BtnTogglePassword.Content = "\uD83D\uDC41";
                PbPassword.Focus();
            }
        }

        // ----------- Oyna boshqaruvi -----------

        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
            => WindowState = WindowState.Minimized;

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        // Server manzilini sozlash oynasi. Saqlangach foydalanuvchilar ro'yxatini qayta yuklaymiz.
        private async void BtnServerSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ServerSettingsDialog { Owner = this };
            dlg.ShowDialog();
            if (dlg.Saved)
            {
                TxtError.Text = "";
                await LoadUsers();
            }
        }
    }
}
