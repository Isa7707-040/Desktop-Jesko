using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // -----------------------------------------------------------------
    //  KASSIR - QARZ TO'LOVI QO'SHIMCHASI (alohida, xavfsiz fayl)
    //  Bu CashierWindow ning davomi (partial class). Asosiy katta
    //  CashierWindow.xaml.cs / CashierWindow.xaml fayllariga TEGILMAGAN.
    //
    //  1) Yuqori panelga "Qarz qabul qilish" tugmasini qo'shadi.
    //  2) "Mening sotuvlarim" -> kunlik UMUMIY kassa hisobiga BARCHA
    //     qarz yig'imlarini qo'shadi:
    //       - kassada qabul qilingan qarz to'lovlari (Source="Kassa"),
    //       - admin ko'chadan yig'ib sinxron qilgan pullar (Source="Mobil").
    //     Shunday qilib kassadagi jami pul = ilovadagi jami pul bo'ladi
    //     va har bir yig'im ro'yxatda alohida ko'rinadi.
    // -----------------------------------------------------------------
    public partial class CashierWindow
    {
        private bool _debtFeatureInit;

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            if (_debtFeatureInit) return;
            _debtFeatureInit = true;
            try { InitDebtFeature(); } catch { }
        }

        private void InitDebtFeature()
        {
            // 1) Yuqori paneldagi ko'rinish tugmalari yoniga tugma qo'shamiz
            try
            {
                if (BtnViewScan.Parent is Panel tabPanel)
                {
                    var btnDebt = new Button
                    {
                        Content = "💰  Qarz qabul qilish",
                        Height = 38,
                        Margin = new Thickness(12, 0, 0, 0),
                        Padding = new Thickness(16, 0, 16, 0),
                        Cursor = Cursors.Hand,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold
                    };
                    try { btnDebt.Style = (Style)FindResource("GoldButton"); } catch { }
                    btnDebt.Click += BtnDebtPay_Click;
                    tabPanel.Children.Add(btnDebt);
                }
            }
            catch { }

            // 2) "Mening sotuvlarim" tugmasi (nomli element) bosilganda qarz
            //    yig'imlarini ham hisobga olish uchun handlerni almashtiramiz.
            try
            {
                BtnViewHistory.Click -= BtnViewHistory_Click;
                BtnViewHistory.Click += OnDebtHistoryClick;
            }
            catch { }

            // 3) "Filter" tugmasiga XAML da x:Name berilmagan, shuning uchun uni
            //    mantiqiy daraxtdan Content bo'yicha topib, handlerni almashtiramiz.
            //    (BtnHistFilter_Click - mavjud metod, uni delegate sifatida olib
            //     tashlash mumkin.)
            try
            {
                var filterBtn = FindButtonByContent(PanelHistory, "Filter");
                if (filterBtn != null)
                {
                    filterBtn.Click -= BtnHistFilter_Click;
                    filterBtn.Click += OnDebtFilterClick;
                }
            }
            catch { }
        }

        // Mantiqiy daraxt (logical tree) bo'ylab Content matni ichida berilgan
        // so'z bo'lgan birinchi Button ni qaytaradi. Visibility ga bog'liq emas.
        private static Button? FindButtonByContent(DependencyObject root, string contains)
        {
            if (root == null) return null;
            foreach (var raw in LogicalTreeHelper.GetChildren(root))
            {
                if (raw is Button b && b.Content is string s &&
                    s.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return b;
                if (raw is DependencyObject d)
                {
                    var found = FindButtonByContent(d, contains);
                    if (found != null) return found;
                }
            }
            return null;
        }

        private void BtnDebtPay_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CashierDebtDialog(_currentUser) { Owner = this };
            dlg.ShowDialog();
            if (dlg.Saved && PanelHistory.Visibility == Visibility.Visible)
                LoadHistoryWithCollections();
        }

        private void OnDebtHistoryClick(object sender, RoutedEventArgs e)
        {
            PanelPos.Visibility = Visibility.Collapsed;
            PanelHistory.Visibility = Visibility.Visible;
            PanelScan.Visibility = Visibility.Collapsed;
            BtnViewPos.Style = (Style)FindResource("ViewTab");
            BtnViewHistory.Style = (Style)FindResource("ViewTabActive");
            BtnViewScan.Style = (Style)FindResource("ViewTab");
            LoadHistoryWithCollections();
        }

        private void OnDebtFilterClick(object sender, RoutedEventArgs e) => LoadHistoryWithCollections();

        // Mavjud LoadHistory mantig'ining kengaytmasi: sotuvlar + BARCHA qarz yig'imlari
        private async void LoadHistoryWithCollections()
        {
            try
            {
                var from = DpHistFrom.SelectedDate ?? DateTime.Today.AddDays(-30);
                var to = DpHistTo.SelectedDate ?? DateTime.Today;

                // 1) Bu kassir qayta ishlagan sotuvlar
                var orders = await ApiClient.GetAsync<List<OrderDto>>(
                    $"api/Orders/history?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}") ?? new List<OrderDto>();

                var myOrders = orders
                    .Where(o => o.Cashier != null && o.Cashier.Id == _currentUser.Id)
                    .ToList();

                // 2) BUTUN DO'KON bo'yicha qarz yig'imlari (cashierId filtri YO'Q):
                //    kassada qabul qilingan (Source="Kassa") + admin sinxron qilgan (Source="Mobil").
                //    Shunda kunlik umumiy kassa = ilovadagi jami pul bo'ladi.
                var collections = await ApiClient.GetAsync<List<DebtCollectionDto>>(
                    $"api/Clients/collections?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")
                    ?? new List<DebtCollectionDto>();

                // Qarz to'lovlarini ro'yxatda ko'rsatish uchun "sotuv" ko'rinishiga o'tkazamiz
                var debtRows = collections.Select(c => new OrderDto
                {
                    Id = c.Id,
                    Client = new ClientDto { Name = string.IsNullOrWhiteSpace(c.ClientName) ? "-" : c.ClientName! },
                    TotalSum = c.Amount,
                    PaidSum = c.Amount,
                    CashAmount = c.IsCard ? 0 : c.Amount,
                    CardAmount = c.IsCard ? c.Amount : 0,
                    Status = "Qarz to'lovi",
                    PaymentType = c.IsCard
                        ? (c.Source == "Mobil" ? "Qarz • Mobil(Plastik)" : "Qarz • Plastik")
                        : (c.Source == "Mobil" ? "Qarz • Mobil(Naqd)" : "Qarz • Naqd"),
                    CreatedAt = c.PaidAt
                }).ToList();

                var combined = myOrders.Concat(debtRows)
                    .OrderByDescending(o => o.CreatedAt)
                    .ToList();

                DgHistory.ItemsSource = combined;
                TxtHistEmpty.Visibility = combined.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                // Hisob: mening sotuvlarim + BARCHA qarz yig'imlari (kassa + mobil)
                double ordersCash = myOrders.Sum(CashPart);
                double ordersCard = myOrders.Sum(CardPart);
                double colCash = collections.Where(c => !c.IsCard).Sum(c => c.Amount);
                double colCard = collections.Where(c => c.IsCard).Sum(c => c.Amount);
                int mobilCount = collections.Count(c => c.Source == "Mobil");

                TxtSumCount.Text = collections.Count > 0
                    ? $"{myOrders.Count} + {collections.Count} qarz"
                    : $"{myOrders.Count} ta";
                TxtSumPaid.Text = $"{(myOrders.Sum(o => o.PaidSum) + collections.Sum(c => c.Amount)):N0}";
                TxtSumCash.Text = $"{(ordersCash + colCash):N0}";
                TxtSumCard.Text = $"{(ordersCard + colCard):N0}";
                TxtSumDebt.Text = $"{myOrders.Sum(o => o.Debt):N0}";

                // Sarlavhada qisqa eslatma: nechta yig'im, shundan nechtasi mobil (ko'chadan)
                try
                {
                    Title = mobilCount > 0
                        ? $"JESKO - Kassir Paneli   (bugun: {collections.Count} qarz yig'imi, {mobilCount} ko'chadan)"
                        : "JESKO - Kassir Paneli";
                }
                catch { }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Tarixni yuklashda xatolik: " + ex.Message,
                    "Xatolik", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    // Server /api/Clients/collections javobidagi bitta qarz to'lovi yozuvi
    public class DebtCollectionDto
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        public string? ClientName { get; set; }
        public double Amount { get; set; }
        public double RemainingAfter { get; set; }
        public DateTime PaidAt { get; set; }
        public string? PaymentType { get; set; }
        public string? Source { get; set; }
        public int? CashierId { get; set; }
        public string? Note { get; set; }

        public bool IsCard => string.Equals(PaymentType, "Card", StringComparison.OrdinalIgnoreCase);
    }
}
