using System;
using System.Windows;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════
    //  KASSIR OYNASI — QO'SHIMCHA TUZATISHLAR
    //  Mavjud CashierWindow kodiga (konstruktor, XAML) UMUMAN TEGILMAYDI.
    //  Hamma narsa oyna "Loaded" bo'lganda class-level handler orqali
    //  ishga tushadi — shu sabab boshqa hech narsa buzilmaydi.
    //
    //  1) Kichik monitorga (masalan 1366x768) to'liq moslash:
    //     butun kontent proporsional kichrayadi, hech narsa kesilmaydi.
    //  2) "Mening sotuvlarim" har safar BUGUNGI kun bilan ochilsin
    //     (avval oxirgi 30 kun edi). Kerak bo'lsa filtrdan sana tanlanadi.
    // ═════════════════════════════════════════
    public partial class CashierWindow
    {
        private bool _fixesApplied;

        // Static konstruktor: har bir CashierWindow yaratilishidan oldin bir marta
        // ishlaydi va "Loaded" hodisasiga class-darajali handler ulaydi. Mavjud
        // konstruktorga tegmaymiz — shuning uchun eski kod o'zgarishsiz qoladi.
        static CashierWindow()
        {
            EventManager.RegisterClassHandler(
                typeof(CashierWindow),
                LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is CashierWindow w) w.ApplyCashierFixes();
                }));
        }

        private void ApplyCashierFixes()
        {
            if (_fixesApplied) return;
            _fixesApplied = true;

            // ── 1) KICHIK MONITORGA TO'LIQ MOSLASH ──
            // Kontentga proporsional masshtab (LayoutTransform) beramiz. Oyna
            // to'liq ekran (maximized) bo'lgani uchun, agar dizayn balandligi
            // ekranga sig'masa — hammasi biroz kichrayadi va TO'LIQ ko'rinadi
            // (pastdagi tugmalar/panel kesilmaydi). Katta monitorda 1.0 dan
            // oshmaydi (matn cho'zilmaydi). MainWindow'dagi bilan bir xil usul.
            try
            {
                if (Content is FrameworkElement root &&
                    (root.LayoutTransform == null || root.LayoutTransform == Transform.Identity))
                {
                    var scale = new ScaleTransform(1, 1);
                    root.LayoutTransform = scale;
                    ScreenFit.ApplyAutoScale(this, scale, 1320, 800);
                }
            }
            catch { }

            // ── 2) "MENING SOTUVLARIM" — default BUGUNGI kun ──
            // Boshlang'ich sana bugun bo'lsin (avval -30 kun edi).
            try
            {
                DpHistFrom.SelectedDate = DateTime.Today;
                DpHistTo.SelectedDate = DateTime.Today;
            }
            catch { }

            // Har safar "Mening sotuvlarim" bo'limiga o'tilganda sanani bugunga
            // qaytaramiz va qayta yuklaymiz (tun yarmidan o'tsa ham to'g'ri bo'ladi).
            // Bu handler XAML'dagi asosiy bosish handleridan KEYIN ishlaydi —
            // shuning uchun natijada har doim bugungi kun ko'rsatiladi.
            try
            {
                if (BtnViewHistory != null)
                {
                    BtnViewHistory.Click += (_, __) =>
                    {
                        try
                        {
                            DpHistFrom.SelectedDate = DateTime.Today;
                            DpHistTo.SelectedDate = DateTime.Today;
                            LoadHistory();
                        }
                        catch { }
                    };
                }
            }
            catch { }
        }
    }
}
