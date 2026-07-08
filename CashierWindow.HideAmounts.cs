using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // -----------------------------------------------------------------
    //  KASSIR PANELI - "Mening sotuvlarim" SUMMALARINI YASHIRISH (KO'Z).
    //
    //  Bu CashierWindow ning davomi (partial class). Asosiy katta fayllarga
    //  (CashierWindow.xaml / CashierWindow.xaml.cs / CashierWindow.Debt.cs)
    //  UMUMAN TEGILMAGAN - barcha mantiq shu yangi faylda.
    //
    //  Ishlash tartibi:
    //   * static ctor global "Window.Loaded" handlerini ro'yxatdan o'tkazadi;
    //     u har bir CashierWindow ochilganda InitHideAmounts() ni chaqiradi.
    //   * Ko'z tugmasi "Mening sotuvlarim" filtr qatoriga qo'shiladi.
    //   * Bosilganda: TUSHUM / NAQD / PLASTIK / QARZ kartalari nuqtalar bilan
    //     yashiriladi va jadvaldagi JAMI / TO'LANGAN / QARZ ustunlari yashiriladi.
    //     Haqiqiy hisob-kitob saqlanadi - faqat ko'rinishi yashiriladi.
    // -----------------------------------------------------------------
    public partial class CashierWindow
    {
        // Global Window.Loaded handleri (faqat bir marta ro'yxatdan o'tadi).
        static CashierWindow()
        {
            try
            {
                EventManager.RegisterClassHandler(
                    typeof(Window),
                    FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((s, e) =>
                    {
                        if (s is CashierWindow cw)
                        {
                            try { cw.InitHideAmounts(); } catch { }
                            // Kassir oynasi qo'shimcha tuzatishlari (kichik monitor
                            // moslashuvi + "Mening sotuvlarim" bugungi kun). Alohida
                            // faylda (CashierWindow.Fixes.cs) — shu yerdan chaqiramiz.
                            try { cw.ApplyCashierFixes(); } catch { }
                        }
                    }));
            }
            catch { }
        }

        private bool _hideInitDone;
        private bool _amountsHidden;
        private bool _maskingAmounts;
        private string _realSumPaid = "0";
        private string _realSumCash = "0";
        private string _realSumCard = "0";
        private string _realSumDebt = "0";
        private Button? _btnHideAmounts;

        private const string AmountMask = "\u2022\u2022\u2022\u2022\u2022";

        internal void InitHideAmounts()
        {
            if (_hideInitDone) return;
            _hideInitDone = true;

            // 1) "Mening sotuvlarim" filtr qatoriga ko'z tugmasini qo'shamiz.
            //    Filter tugmasida x:Name yo'q, shuning uchun x:Name li DpHistTo
            //    ning ota-paneliga (o'sha qatordagi panel) qo'shamiz.
            try
            {
                if (DpHistTo?.Parent is Panel p)
                {
                    _btnHideAmounts = new Button
                    {
                        Content = "\uD83D\uDC41 Summalarni yashirish",
                        Height = 40,
                        Margin = new Thickness(10, 0, 0, 0),
                        Padding = new Thickness(14, 0, 14, 0),
                        Cursor = Cursors.Hand,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    try { _btnHideAmounts.Style = (Style)FindResource("GhostButton"); } catch { }
                    _btnHideAmounts.Click += (s, e) => ToggleAmounts();
                    p.Children.Add(_btnHideAmounts);
                }
            }
            catch { }

            // 2) Summalar har yangilanganda (LoadHistory / LoadHistoryWithCollections)
            //    oxirgi yangilanadigan karta - QARZ (TxtSumDebt). O'sha payt 4 ta
            //    karta ham haqiqiy qiymatda bo'ladi; shuni kuzatib niqobni qayta
            //    qo'llaymiz (yashirilgan bo'lsa).
            try
            {
                var dpd = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
                dpd?.AddValueChanged(TxtSumDebt, (s, e) => OnSummaryRefreshed());
            }
            catch { }
        }

        private void OnSummaryRefreshed()
        {
            // O'zimiz niqob qo'yayotgan paytdagi o'zgarishlarni inkor qilamiz.
            if (_maskingAmounts) return;

            // Shu lahzada 4 ta karta ham haqiqiy summani ko'rsatib turibdi -
            // ularni eslab qolamiz (keyin "ko'rsatish" uchun kerak bo'ladi).
            _realSumPaid = TxtSumPaid.Text;
            _realSumCash = TxtSumCash.Text;
            _realSumCard = TxtSumCard.Text;
            _realSumDebt = TxtSumDebt.Text;

            ApplyAmountMask();
        }

        private void ToggleAmounts()
        {
            _amountsHidden = !_amountsHidden;
            if (_btnHideAmounts != null)
            {
                _btnHideAmounts.Content = _amountsHidden
                    ? "\uD83D\uDE48 Summalarni ko'rsatish"
                    : "\uD83D\uDC41 Summalarni yashirish";
            }
            ApplyAmountMask();
        }

        private void ApplyAmountMask()
        {
            _maskingAmounts = true;
            try
            {
                TxtSumPaid.Text = _amountsHidden ? AmountMask : _realSumPaid;
                TxtSumCash.Text = _amountsHidden ? AmountMask : _realSumCash;
                TxtSumCard.Text = _amountsHidden ? AmountMask : _realSumCard;
                TxtSumDebt.Text = _amountsHidden ? AmountMask : _realSumDebt;

                // Jadvaldagi pul ustunlari: JAMI(3), TO'LANGAN(4), QARZ(5).
                if (DgHistory != null && DgHistory.Columns.Count >= 6)
                {
                    var vis = _amountsHidden ? Visibility.Collapsed : Visibility.Visible;
                    DgHistory.Columns[3].Visibility = vis;
                    DgHistory.Columns[4].Visibility = vis;
                    DgHistory.Columns[5].Visibility = vis;
                }
            }
            finally
            {
                _maskingAmounts = false;
            }
        }
    }
}
