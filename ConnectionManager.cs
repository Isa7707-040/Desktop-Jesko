using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  ALOQA MONITORI (server bilan aloqa holati)
    //  Serverni muntazam "ping" qilib turadi va online/offline holatini
    //  kuzatadi. Holat o'zgarganda hodisa (event) chiqaradi - shu orqali
    //  banner ko'rsatiladi va server tiklanganda avtomatik sinxron ishlaydi.
    //  MUHIM: hech qanday xato (exception) chiqarmaydi - shunchaki holatni
    //  yangilaydi. Shuning uchun "tinmay xatolik" oynalari chiqmaydi.
    // ===================================================================
    public static class ConnectionManager
    {
        private static bool _isOnline = true;   // dastlab optimistik: online deb hisoblaymiz
        private static bool _started;
        private static bool _checking;
        private static DispatcherTimer? _timer;

        /// <summary>Hozir server bilan aloqa bormi?</summary>
        public static bool IsOnline => _isOnline;

        /// <summary>Holat o'zgarganda chaqiriladi (true = online, false = offline). UI thread'da.</summary>
        public static event Action<bool>? StatusChanged;

        /// <summary>Offline'dan online'ga o'tganda (server tiklanganda) chaqiriladi. UI thread'da.</summary>
        public static event Action? Reconnected;

        /// <summary>Monitorni ishga tushiradi (bir marta). App.OnStartup'dan chaqiriladi.</summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _timer.Tick += async (_, _) => await CheckAsync();
            _timer.Start();

            _ = CheckAsync(); // darhol birinchi tekshiruv
        }

        /// <summary>Serverni ping qiladi va holatni yangilaydi (xato chiqarmaydi).</summary>
        public static async Task CheckAsync()
        {
            if (_checking) return;
            _checking = true;
            try
            {
                bool ok = await ApiClient.PingAsync(timeoutMs: 2500);
                SetOnline(ok);
            }
            catch
            {
                SetOnline(false);
            }
            finally
            {
                _checking = false;
            }
        }

        /// <summary>ApiClient muvaffaqiyatli javob olganda chaqiradi (tezkor online).</summary>
        public static void ReportSuccess() => Dispatch(() => SetOnline(true));

        /// <summary>ApiClient serverga ulanolmaganda chaqiradi (tekshiruv bilan tasdiqlaymiz).</summary>
        public static void ReportFailure() => Dispatch(() => { _ = CheckAsync(); });

        private static void SetOnline(bool online)
        {
            if (online == _isOnline) return;
            bool wasOffline = !_isOnline;
            _isOnline = online;

            try { StatusChanged?.Invoke(online); } catch { }
            if (online && wasOffline)
            {
                try { Reconnected?.Invoke(); } catch { }
            }
        }

        // Amalni UI thread'da bajaradi (event'lar UI'ga tegadi).
        private static void Dispatch(Action a)
        {
            var app = Application.Current;
            if (app == null) return;
            try
            {
                if (app.Dispatcher.CheckAccess()) a();
                else app.Dispatcher.BeginInvoke(a);
            }
            catch { }
        }
    }
}
