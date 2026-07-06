using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Saqlangan rang rejimini (tungi/kunduzgi) o'qib, ilovaga qo'llaymiz.
            ThemeManager.Load();
            ThemeManager.ApplyAll();

            // ── ALOQA MONITORI + BANNER ───────────────────────────────────────
            // Serverni muntazam tekshirib turadi. Har bir asosiy oyna ochilganda
            // (Loaded) unga avtomatik ravishda offline/online banner qo'shiladi.
            // Shu tufayli server uzilganda "tinmay xatolik" o'rniga chiroyli banner
            // chiqadi, tiklanganda esa ma'lumotlar avtomatik sinxronlanadi.
            ConnectionManager.Start();
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is Window win) ConnectivityBanner.AttachTo(win);
                }));

            // Tutib qolinmagan xatolar. Aloqa (server) xatolari JIM o'tkaziladi
            // (faqat logga yoziladi) - banner allaqachon holatni ko'rsatadi.
            DispatcherUnhandledException += (_, args) =>
            {
                if (IsConnectivity(args.Exception))
                {
                    LogOnly(args.Exception, "UI/aloqa");
                    try { ConnectionManager.ReportFailure(); } catch { }
                }
                else
                {
                    Report(args.Exception, "UI");
                }
                args.Handled = true;
            };

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                {
                    if (IsConnectivity(ex)) LogOnly(ex, "AppDomain/aloqa");
                    else Report(ex, "AppDomain");
                }
            };

            // Kutilmagan Task xatolari (masalan fon so'rovlari) ham ilovani yiqitmasin.
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                LogOnly(args.Exception, "Task");
                args.SetObserved();
            };

            // ── LITSENZIYA DARVOZASI ──────────────────────────────────────────
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var status = LicenseManager.GetStatus();
            if (status.Status != LicenseStatus.Active)
            {
                var activation = new ActivationWindow();
                activation.ShowDialog();

                status = LicenseManager.GetStatus();
                if (status.Status != LicenseStatus.Active)
                {
                    Shutdown();
                    return;
                }
            }

            // ── MUDDAT TUGASHI OGOHLANTIRISHI (oxirgi 7 kun) ──────────────────
            if (status.Status == LicenseStatus.Active && status.DaysLeft <= 7)
            {
                string qachon = status.DaysLeft <= 0
                    ? "bugun"
                    : (status.DaysLeft == 1 ? "ertaga" : $"{status.DaysLeft} kundan so'ng");

                string sana = status.Expiry.HasValue
                    ? $" ({status.Expiry.Value:dd.MM.yyyy})"
                    : "";

                MessageBox.Show(
                    $"\u26A0 Litsenziya muddati {qachon} tugaydi{sana}.\n\n" +
                    "Ilovadan uzluksiz foydalanish uchun litsenziyani yangilang.\n\n" +
                    "\uD83D\uDCDE Bog'lanish:\n" +
                    "   +998 91 689 77 07\n" +
                    "   +998 33 689 77 07\n" +
                    "   +998 33 146 12 13",
                    "JESKO \u2014 Litsenziya muddati tugayapti",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            // Litsenziya faol — odatdagi oqim (login oynasi).
            var login = new LoginWindow();
            ShutdownMode = ShutdownMode.OnLastWindowClose;
            login.Show();
        }

        // Xato server bilan aloqa (tarmoq) xatosimi?
        private static bool IsConnectivity(Exception? ex)
        {
            var cur = ex;
            while (cur != null)
            {
                if (cur is HttpRequestException || cur is SocketException ||
                    cur is WebException || cur is TaskCanceledException ||
                    cur is OperationCanceledException || cur is TimeoutException)
                    return true;
                cur = cur.InnerException;
            }
            return false;
        }

        // Faqat log faylga yozadi (oyna ko'rsatmaydi).
        private static void LogOnly(Exception ex, string source)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "StoreSystem");
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "error.log"),
                    DateTime.Now + " [" + source + "] " + ex + Environment.NewLine);
            }
            catch { }
        }

        private static void Report(Exception ex, string source)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Xatolik yuz berdi (" + source + "):");
                sb.AppendLine();

                var cur = ex;
                while (cur != null)
                {
                    sb.AppendLine(cur.GetType().Name + ": " + cur.Message);
                    cur = cur.InnerException;
                }
                sb.AppendLine();
                sb.AppendLine(ex.StackTrace);

                LogOnly(ex, source);

                MessageBox.Show(sb.ToString(), "Xatolik",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
        }
    }
}
