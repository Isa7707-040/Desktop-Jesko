using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    public partial class CashierWindow : Window
    {
        private readonly UserDto _currentUser;
        private OrderDto? _selectedOrder;
        private string? _paymentType;
        private bool _formattingAmount;
        private bool _mixUpdating;
        private readonly DispatcherTimer _refreshTimer;
        private List<OrderDto> _historyOrders = new();

        private readonly ObservableCollection<ScanCartLine> _scanCart = new();

        private HashSet<int> _knownOrderIds = new();
        private bool _initialOrdersLoaded = false;
        private DispatcherTimer? _bannerTimer;

        private static readonly SolidColorBrush DefaultCardBg = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
        private static readonly SolidColorBrush DefaultBorder = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
        private static readonly SolidColorBrush CashOnBg = new SolidColorBrush(Color.FromRgb(0x0D, 0x2A, 0x1A));
        private static readonly SolidColorBrush CashOnBorder = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
        private static readonly SolidColorBrush CardOnBg = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x2A));
        private static readonly SolidColorBrush CardOnBorder = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
        private static readonly SolidColorBrush MixedOnBg = new SolidColorBrush(Color.FromRgb(0x2A, 0x22, 0x0D));
        private static readonly SolidColorBrush MixedOnBorder = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
        private static readonly SolidColorBrush GreenText = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
        private static readonly SolidColorBrush RedText = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
        private static readonly SolidColorBrush MutedText = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
        private static bool _cardThemeHooked;

        private static void ApplyCardTheme()
        {
            bool l = ThemeManager.IsLight;
            DefaultCardBg.Color = ThemeManager.Parse(l ? "#FFFFFF" : "#0D1A26");
            DefaultBorder.Color = ThemeManager.Parse(l ? "#E2E8F0" : "#1F2A44");
            CashOnBg.Color      = ThemeManager.Parse(l ? "#DCFCE7" : "#0D2A1A");
            CashOnBorder.Color  = ThemeManager.Parse(l ? "#16A34A" : "#22C55E");
            CardOnBg.Color      = ThemeManager.Parse(l ? "#DBEAFE" : "#0D1A2A");
            CardOnBorder.Color  = ThemeManager.Parse(l ? "#2563EB" : "#3B82F6");
            MixedOnBg.Color     = ThemeManager.Parse(l ? "#FEF3C7" : "#2A220D");
            MixedOnBorder.Color = ThemeManager.Parse(l ? "#D97706" : "#FBBF24");
            GreenText.Color     = ThemeManager.Parse(l ? "#15803D" : "#34D399");
            RedText.Color       = ThemeManager.Parse(l ? "#DC2626" : "#F87171");
            MutedText.Color     = ThemeManager.Parse(l ? "#6B7280" : "#64748B");
        }

        public CashierWindow(UserDto user)
        {
            InitializeComponent();
            ThemeManager.ApplyToWindow(this);
            ThemeManager.HookToggleButton(BtnTheme);
            ApplyCardTheme();
            if (!_cardThemeHooked)
            {
                ThemeManager.ThemeChanged += ApplyCardTheme;
                _cardThemeHooked = true;
            }
            ScreenFit.Apply(this);
            _currentUser = user;
            TxtCashierName.Text = $"\uD83D\uDC64 {user.FullName}";

            PreviewKeyDown += CashierWindow_PreviewKeyDown;

            this.MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;
            WindowState = WindowState.Maximized;
            BtnMaximizeCashier.Content = "\uD83D\uDDD7";

            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clock.Tick += (_, _) => TxtTime.Text = DateTime.Now.ToString("HH:mm:ss");
            clock.Start();
            TxtTime.Text = DateTime.Now.ToString("HH:mm:ss");

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _refreshTimer.Tick += (_, _) => LoadOrders();
            _refreshTimer.Start();

            DpHistFrom.SelectedDate = DateTime.Today.AddDays(-30);
            DpHistTo.SelectedDate = DateTime.Today;

            ShowEmpty();
            LoadOrders();
            InitOffline(); // oflayn tezkor sotish (kesh + navbat + sinxron)
        }

        // ===================== VIEW SWITCHING =====================
        private void BtnViewPos_Click(object sender, RoutedEventArgs e)
        {
            PanelPos.Visibility = Visibility.Visible;
            PanelHistory.Visibility = Visibility.Collapsed;
            PanelScan.Visibility = Visibility.Collapsed;
            BtnViewPos.Style = (Style)FindResource("ViewTabActive");
            BtnViewHistory.Style = (Style)FindResource("ViewTab");
            BtnViewScan.Style = (Style)FindResource("ViewTab");
            LoadOrders();
        }

        private void BtnViewHistory_Click(object sender, RoutedEventArgs e)
        {
            PanelPos.Visibility = Visibility.Collapsed;
            PanelHistory.Visibility = Visibility.Visible;
            PanelScan.Visibility = Visibility.Collapsed;
            BtnViewPos.Style = (Style)FindResource("ViewTab");
            BtnViewHistory.Style = (Style)FindResource("ViewTabActive");
            BtnViewScan.Style = (Style)FindResource("ViewTab");
            LoadHistory();
        }

        // ===================== TEZKOR SOTUV (SKANER) =====================
        private void BtnViewScan_Click(object sender, RoutedEventArgs e)
        {
            PanelPos.Visibility = Visibility.Collapsed;
            PanelHistory.Visibility = Visibility.Collapsed;
            PanelScan.Visibility = Visibility.Visible;
            BtnViewPos.Style = (Style)FindResource("ViewTab");
            BtnViewHistory.Style = (Style)FindResource("ViewTab");
            BtnViewScan.Style = (Style)FindResource("ViewTabActive");

            if (DgScanCart.ItemsSource == null)
                DgScanCart.ItemsSource = _scanCart;
            UpdateScanTotals();
            Dispatcher.BeginInvoke(new Action(() => TxtScanInput.Focus()),
                System.Windows.Threading.DispatcherPriority.Input);
        }

        private void TxtScanInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(TxtScanInput.Text))
            {
                _ = ProcessScanAsync(TxtScanInput.Text.Trim());
                e.Handled = true;
            }
        }

        private void BtnScanSearch_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(TxtScanInput.Text))
                _ = ProcessScanAsync(TxtScanInput.Text.Trim());
        }

        private async Task ProcessScanAsync(string code)
        {
            TxtScanInput.Clear();
            TxtScanInput.Focus();

            // Avval serverdan, server yo'q bo'lsa oflayn keshdan topadi.
            var product = await ResolveProductAsync(code);

            if (product == null)
            {
                ShowScanStatus($"\u274C  Bu maxsulot qo'shilmagan  (kod: {code})", false);
                try { System.Media.SystemSounds.Hand.Play(); } catch { }
                return;
            }

            var line = _scanCart.FirstOrDefault(l => l.Product.Id == product.Id);
            int inCart = line?.Quantity ?? 0;

            if (product.TotalPieces <= inCart)
            {
                ShowScanStatus($"\u26A0\uFE0F  '{product.Name}' \u2014 stok yetarli emas (qoldiq: {product.TotalPieces})", false);
                try { System.Media.SystemSounds.Hand.Play(); } catch { }
                return;
            }

            if (line != null)
            {
                line.Quantity += 1;
                DgScanCart.Items.Refresh();
            }
            else
            {
                _scanCart.Add(new ScanCartLine { Product = product, Quantity = 1 });
            }

            ShowScanStatus($"\u2705  {product.Name}  \u2014  {product.SellPricePiece:N0} so'm (dona)", true);
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
            UpdateScanTotals();
        }

        private void ShowScanStatus(string text, bool success)
        {
            TxtScanStatus.Text = text;
            TxtScanStatus.Foreground = success ? GreenText : RedText;
            bool l = ThemeManager.IsLight;
            ScanStatus.Background = success
                ? new SolidColorBrush(ThemeManager.Parse(l ? "#DCFCE7" : "#0D2A1A"))
                : new SolidColorBrush(ThemeManager.Parse(l ? "#FEE2E2" : "#2A0D0D"));
            ScanStatus.BorderBrush = success ? CashOnBorder : RedText;
            ScanStatus.Visibility = Visibility.Visible;
        }

        private void BtnScanQtyPlus_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not ScanCartLine line) return;
            AdjustScanQty(line, +1);
        }

        private void BtnScanQtyMinus_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not ScanCartLine line) return;
            AdjustScanQty(line, -1);
        }

        private void AdjustScanQty(ScanCartLine line, int delta)
        {
            if (line == null) return;
            if (delta > 0)
            {
                if (line.Quantity >= line.MaxStock)
                {
                    ShowScanStatus($"\u26A0\uFE0F  '{line.Name}' \u2014 stok yetarli emas (qoldiq: {line.MaxStock})", false);
                    return;
                }
                line.Quantity += 1;
            }
            else
            {
                if (line.Quantity <= 1) { _scanCart.Remove(line); }
                else line.Quantity -= 1;
            }
            DgScanCart.Items.Refresh();
            UpdateScanTotals();
        }

        private void CashierWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (PanelScan.Visibility != Visibility.Visible) return;
            if (_scanCart.Count == 0) return;

            bool plus = e.Key == Key.Add || e.Key == Key.OemPlus;
            bool minus = e.Key == Key.Subtract || e.Key == Key.OemMinus;
            if (!plus && !minus) return;

            var line = DgScanCart.SelectedItem as ScanCartLine ?? _scanCart.LastOrDefault();
            if (line == null) return;

            AdjustScanQty(line, plus ? +1 : -1);

            if (_scanCart.Contains(line)) DgScanCart.SelectedItem = line;
            e.Handled = true;
        }

        private void BtnScanRemove_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ScanCartLine line)
            {
                _scanCart.Remove(line);
                UpdateScanTotals();
            }
        }

        private void BtnScanClear_Click(object sender, RoutedEventArgs e)
        {
            _scanCart.Clear();
            ScanStatus.Visibility = Visibility.Collapsed;
            UpdateScanTotals();
            TxtScanInput.Focus();
        }

        private void UpdateScanTotals()
        {
            double total = _scanCart.Sum(l => l.LineTotal);
            TxtScanTotal.Text = $"{total:N0} so'm";
            BtnScanSell.IsEnabled = _scanCart.Count > 0;
            TxtScanEmpty.Visibility = _scanCart.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnScanSell_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCart.Count == 0) return;

            // Server yo'q bo'lsa - to'g'ridan-to'g'ri oflayn sotuv (savdo to'xtamaydi).
            if (!ConnectionManager.IsOnline)
            {
                await OfflineSellAsync();
                return;
            }

            BtnScanSell.IsEnabled = false;
            BtnScanSell.Content = "\u23F3  Sotilmoqda...";
            try
            {
                var body = new
                {
                    CashierId = _currentUser.Id,
                    PaymentType = "Cash",
                    OperationId = Guid.NewGuid().ToString("N"),
                    ClientCreatedAt = DateTime.UtcNow,
                    Items = _scanCart.Select(l => new
                    {
                        ProductId = l.Product.Id,
                        Quantity = l.Quantity,
                        Price = l.UnitPrice
                    }).ToList()
                };

                var (ok, status, respBody) = await ApiClient.PostDetailedAsync("api/Orders/quicksell", body);
                if (ok)
                {
                    var order = Newtonsoft.Json.JsonConvert.DeserializeObject<OrderDto>(respBody);
                    if (order != null)
                    {
                        double total = order.TotalSum;
                        ShowReceipt(order, total, 0, 0, "Cash", 0);
                    }
                    _scanCart.Clear();
                    UpdateScanTotals();
                    ShowScanStatus("\u2705  Sotuv muvaffaqiyatli yakunlandi. Keyingi mahsulotni skaner qiling.", true);
                    TxtScanInput.Focus();
                }
                else if (status == -1)
                {
                    // Server o'rtada uzildi - oflayn saqlab, savdoni davom ettiramiz.
                    await OfflineSellAsync();
                }
                else
                {
                    string msg = string.IsNullOrWhiteSpace(respBody) ? "Sotuvda xatolik." : respBody;
                    MessageBox.Show(msg, "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Server xatosi: {ex.Message}", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnScanSell.Content = "\uD83D\uDCB5  SOTISH (NAQD)";
                BtnScanSell.IsEnabled = _scanCart.Count > 0;
            }
        }

        // ===================== PENDING ORDERS =====================
        private async void LoadOrders()
        {
            int? keepId = _selectedOrder?.Id;
            var orders = await ApiClient.GetAsync<List<OrderDto>>("api/Orders/pending") ?? new List<OrderDto>();

            var currentIds = orders.Select(o => o.Id).ToHashSet();
            bool setChanged = !currentIds.SetEquals(_knownOrderIds);

            if (_initialOrdersLoaded && setChanged)
            {
                int newCount = orders.Count(o => !_knownOrderIds.Contains(o.Id));
                if (newCount > 0)
                    NotifyNewOrders(newCount);
            }

            if (!_initialOrdersLoaded || setChanged)
            {
                LbOrders.SelectionChanged -= LbOrders_SelectionChanged;
                LbOrders.ItemsSource = orders;

                if (keepId != null)
                {
                    var again = orders.FirstOrDefault(o => o.Id == keepId);
                    if (again != null)
                    {
                        LbOrders.SelectedItem = again;
                    }
                    else
                    {
                        _selectedOrder = null;
                        ShowEmpty();
                    }
                }

                LbOrders.SelectionChanged += LbOrders_SelectionChanged;

                TxtOrdersCount.Text = orders.Count.ToString();
                TxtNoOrders.Visibility = orders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            _knownOrderIds = currentIds;
            _initialOrdersLoaded = true;
        }

        private void NotifyNewOrders(int count)
        {
            try { System.Media.SystemSounds.Exclamation.Play(); } catch { }

            TxtBannerSub.Text = count == 1
                ? "Sotuvchidan 1 ta yangi buyurtma qabul qilindi"
                : $"Sotuvchidan {count} ta yangi buyurtma qabul qilindi";

            ShowBanner();
        }

        private void ShowBanner()
        {
            BannerNewOrder.Visibility = Visibility.Visible;
            BannerNewOrder.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));

            _bannerTimer?.Stop();
            _bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _bannerTimer.Tick += (_, _) =>
            {
                _bannerTimer!.Stop();
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400));
                fadeOut.Completed += (_, _) => BannerNewOrder.Visibility = Visibility.Collapsed;
                BannerNewOrder.BeginAnimation(OpacityProperty, fadeOut);
            };
            _bannerTimer.Start();
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => LoadOrders();

        private void LbOrders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LbOrders.SelectedItem is not OrderDto order)
            {
                ShowEmpty();
                return;
            }
            _selectedOrder = order;
            ShowDetail(order);
        }

        private void ShowEmpty()
        {
            PanelEmpty.Visibility = Visibility.Visible;
            PanelDetail.Visibility = Visibility.Collapsed;
            PanelItems.Visibility = Visibility.Collapsed;
            PanelPayment.Visibility = Visibility.Collapsed;
        }

        private void ShowDetail(OrderDto order)
        {
            PanelEmpty.Visibility = Visibility.Collapsed;
            PanelDetail.Visibility = Visibility.Visible;
            PanelItems.Visibility = Visibility.Visible;
            PanelPayment.Visibility = Visibility.Visible;

            TxtDetailId.Text = $"BUYURTMA #{order.Id}";
            TxtDetailClient.Text = order.ClientName;
            TxtDetailSeller.Text = order.SellerName;
            TxtDetailDate.Text = order.CreatedAt.ToString("dd.MM.yyyy  HH:mm");
            TxtDetailTotal.Text = $"{order.TotalSum:N0} so'm";

            if (order.Client != null && order.Client.DebtBalance > 0.5)
            {
                PanelClientDebt.Visibility = Visibility.Visible;
                TxtDetailClientDebt.Text = $"{order.Client.DebtBalance:N0} so'm";
            }
            else PanelClientDebt.Visibility = Visibility.Collapsed;

            BtnClientHistory.Visibility = order.Client != null ? Visibility.Visible : Visibility.Collapsed;

            DgOrderItems.ItemsSource = order.Items;

            TxtPaidAmount.Text = order.TotalSum.ToString("F0", CultureInfo.InvariantCulture);
            ResetPaymentType();
            UpdateChange();
        }

        // ===================== PAYMENT TYPE =====================
        private void ResetPaymentType()
        {
            _paymentType = null;
            BdrCash.Background = DefaultCardBg; BdrCash.BorderBrush = DefaultBorder;
            BdrCard.Background = DefaultCardBg; BdrCard.BorderBrush = DefaultBorder;
            BdrMixed.Background = DefaultCardBg; BdrMixed.BorderBrush = DefaultBorder;
            PanelMixed.Visibility = Visibility.Collapsed;
            TxtPaidAmount.IsReadOnly = false;
            TxtPayHint.Visibility = Visibility.Visible;
            UpdatePayState();
        }

        private void SelectCash(object sender, MouseButtonEventArgs e)
        {
            _paymentType = "Cash";
            BdrCash.Background = CashOnBg; BdrCash.BorderBrush = CashOnBorder;
            BdrCard.Background = DefaultCardBg; BdrCard.BorderBrush = DefaultBorder;
            BdrMixed.Background = DefaultCardBg; BdrMixed.BorderBrush = DefaultBorder;
            PanelMixed.Visibility = Visibility.Collapsed;
            TxtPaidAmount.IsReadOnly = false;
            TxtPayHint.Visibility = Visibility.Collapsed;
            UpdatePayState();
        }

        private void SelectCard(object sender, MouseButtonEventArgs e)
        {
            _paymentType = "Card";
            BdrCard.Background = CardOnBg; BdrCard.BorderBrush = CardOnBorder;
            BdrCash.Background = DefaultCardBg; BdrCash.BorderBrush = DefaultBorder;
            BdrMixed.Background = DefaultCardBg; BdrMixed.BorderBrush = DefaultBorder;
            PanelMixed.Visibility = Visibility.Collapsed;
            TxtPaidAmount.IsReadOnly = false;
            TxtPayHint.Visibility = Visibility.Collapsed;
            UpdatePayState();
        }

        private void SelectMixed(object sender, MouseButtonEventArgs e)
        {
            _paymentType = "Mixed";
            BdrMixed.Background = MixedOnBg; BdrMixed.BorderBrush = MixedOnBorder;
            BdrCash.Background = DefaultCardBg; BdrCash.BorderBrush = DefaultBorder;
            BdrCard.Background = DefaultCardBg; BdrCard.BorderBrush = DefaultBorder;
            TxtPayHint.Visibility = Visibility.Collapsed;
            PanelMixed.Visibility = Visibility.Visible;

            TxtPaidAmount.IsReadOnly = true;

            double total = _selectedOrder?.TotalSum ?? 0;
            _mixUpdating = true;
            TxtMixCash.Text = SpaceFormat(total);
            TxtMixCard.Text = "0";
            _mixUpdating = false;
            SyncMixedToPaid();
        }

        private void TxtMixCash_Changed(object sender, TextChangedEventArgs e)
        {
            if (_mixUpdating) return;
            _mixUpdating = true;
            FormatBoxWithSpaces(TxtMixCash);
            double total = _selectedOrder?.TotalSum ?? 0;
            double cash = ParseBox(TxtMixCash);
            if (cash > total) { cash = total; TxtMixCash.Text = SpaceFormat(cash); }
            double card = Math.Max(0, Math.Round(total - cash));
            TxtMixCard.Text = SpaceFormat(card);
            _mixUpdating = false;
            SyncMixedToPaid();
        }

        private void TxtMixCard_Changed(object sender, TextChangedEventArgs e)
        {
            if (_mixUpdating) return;
            _mixUpdating = true;
            FormatBoxWithSpaces(TxtMixCard);
            double total = _selectedOrder?.TotalSum ?? 0;
            double card = ParseBox(TxtMixCard);
            if (card > total) { card = total; TxtMixCard.Text = SpaceFormat(card); }
            double cash = Math.Max(0, Math.Round(total - card));
            TxtMixCash.Text = SpaceFormat(cash);
            _mixUpdating = false;
            SyncMixedToPaid();
        }

        private void SyncMixedToPaid()
        {
            double cash = ParseBox(TxtMixCash);
            double card = ParseBox(TxtMixCard);
            _formattingAmount = true;
            TxtPaidAmount.Text = SpaceFormat(cash + card);
            _formattingAmount = false;
            UpdateChange();
            UpdatePayState();
        }

        private static double ParseBox(TextBox b)
        {
            var raw = (b.Text ?? "").Replace(" ", "").Replace(",", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        private static string SpaceFormat(double val) =>
            val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");

        private static void FormatBoxWithSpaces(TextBox box)
        {
            string raw = box.Text ?? "";
            string digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length == 0) return;
            if (!double.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out double val)) return;
            string formatted = SpaceFormat(val);
            if (formatted == raw) return;

            int caret = box.CaretIndex;
            int digitsBeforeCaret = raw.Take(Math.Min(caret, raw.Length)).Count(char.IsDigit);
            box.Text = formatted;
            int newCaret = 0, seen = 0;
            while (newCaret < formatted.Length && seen < digitsBeforeCaret)
            {
                if (char.IsDigit(formatted[newCaret])) seen++;
                newCaret++;
            }
            box.CaretIndex = newCaret;
        }

        // ===================== AMOUNT / CHANGE =====================
        private void BtnExact_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null || _paymentType == "Mixed") return;
            TxtPaidAmount.Text = _selectedOrder.TotalSum.ToString("F0", CultureInfo.InvariantCulture);
        }

        private void BtnQuickAdd_Click(object sender, RoutedEventArgs e)
        {
            if (_paymentType == "Mixed") return;
            if (sender is not Button b || b.Tag is not string tag) return;
            if (!double.TryParse(tag, NumberStyles.Any, CultureInfo.InvariantCulture, out double add)) return;
            double cur = ParseAmount();
            TxtPaidAmount.Text = (cur + add).ToString("F0", CultureInfo.InvariantCulture);
        }

        private double ParseAmount()
        {
            var raw = (TxtPaidAmount.Text ?? "").Replace(" ", "").Replace(",", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        private void TxtPaidAmount_Changed(object sender, TextChangedEventArgs e)
        {
            if (!_formattingAmount)
            {
                _formattingAmount = true;
                FormatPaidAmount();
                _formattingAmount = false;
            }
            UpdateChange();
            UpdatePayState();
        }

        private void FormatPaidAmount()
        {
            string raw = TxtPaidAmount.Text ?? "";
            string digits = new string(raw.Where(char.IsDigit).ToArray());

            if (digits.Length == 0)
            {
                if (raw.Length != 0) TxtPaidAmount.Text = "";
                return;
            }

            if (!double.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out double val))
                return;

            string formatted = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
            if (formatted == raw) return;

            int caret = TxtPaidAmount.CaretIndex;
            int digitsBeforeCaret = raw.Take(Math.Min(caret, raw.Length)).Count(char.IsDigit);

            TxtPaidAmount.Text = formatted;

            int newCaret = 0, seen = 0;
            while (newCaret < formatted.Length && seen < digitsBeforeCaret)
            {
                if (char.IsDigit(formatted[newCaret])) seen++;
                newCaret++;
            }
            TxtPaidAmount.CaretIndex = newCaret;
        }

        private void UpdateChange()
        {
            if (_selectedOrder == null) return;
            double received = ParseAmount();
            double total = _selectedOrder.TotalSum;
            double clientDebt = _selectedOrder.Client?.DebtBalance ?? 0;

            double orderDebt = received < total ? total - received : 0;
            double leftover = received > total ? received - total : 0;
            double oldDebtPaid = Math.Min(leftover, clientDebt);
            double change = leftover - oldDebtPaid;

            TxtChange.Text = $"+{change:N0} so'm";
            TxtChange.Foreground = GreenText;

            if (oldDebtPaid > 0.5)
            {
                RowOldDebtPaid.Visibility = Visibility.Visible;
                TxtOldDebtPaid.Text = $"{oldDebtPaid:N0} so'm";
            }
            else
            {
                RowOldDebtPaid.Visibility = Visibility.Collapsed;
            }

            TxtDebt.Text = $"{orderDebt:N0} so'm";
            TxtDebt.Foreground = orderDebt > 0 ? RedText : MutedText;
        }

        private void UpdatePayState()
        {
            bool ok = _selectedOrder != null && _paymentType != null;
            BtnPay.IsEnabled = ok;
        }

        // ===================== PAY + RECEIPT =====================
        private async void BtnPay_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null || _paymentType == null) return;

            double received = ParseAmount();
            double total = _selectedOrder.TotalSum;
            double clientDebt = _selectedOrder.Client?.DebtBalance ?? 0;

            double orderDebt = received < total ? total - received : 0;
            double leftover = received > total ? received - total : 0;
            double oldDebtPaid = Math.Min(leftover, clientDebt);
            double change = leftover - oldDebtPaid;

            if (orderDebt > 0 && _selectedOrder.Client == null)
            {
                MessageBox.Show("Qarzga sotish faqat ro'yxatdagi mijozga mumkin.\n" +
                                "Naqd xaridor uchun to'liq summani kiriting.",
                    "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (orderDebt > 0)
            {
                var confirm = MessageBox.Show(
                    (received <= 0 ? "To'liq qarzga sotish!\n\n" : "Qisman to'lov!\n\n") +
                    $"Jami: {total:N0} so'm\nQabul qilindi: {received:N0} so'm\n" +
                    $"Mijoz qarziga yoziladi: {orderDebt:N0} so'm\n\nDavom etilsinmi?",
                    "Qarzga sotish", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }
            else if (oldDebtPaid > 0.5)
            {
                var confirm = MessageBox.Show(
                    $"Joriy xarid: {total:N0} so'm\n" +
                    $"Qabul qilingan: {received:N0} so'm\n\n" +
                    $"Ortiqcha {oldDebtPaid:N0} so'm mijozning eski qarzidan ayriladi.\n" +
                    (change > 0.5 ? $"Qaytim: {change:N0} so'm\n" : "") +
                    $"\nEski qarz: {clientDebt:N0} \u2192 {Math.Max(0, clientDebt - oldDebtPaid):N0} so'm\n\nTasdiqlaysizmi?",
                    "Eski qarzga to'lov", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }

            double paidToServer = Math.Min(received, total);

            double cashSend = 0, cardSend = 0;
            if (_paymentType == "Mixed")
            {
                cashSend = ParseBox(TxtMixCash);
                cardSend = ParseBox(TxtMixCard);
                _selectedOrder.CashAmount = cashSend;
                _selectedOrder.CardAmount = cardSend;
            }

            BtnPay.IsEnabled = false;
            BtnPay.Content = "\u23F3   Qayta ishlanmoqda...";

            try
            {
                var result = await ApiClient.PostAsync<OrderDto>(
                    $"api/Orders/{_selectedOrder.Id}/pay",
                    new
                    {
                        PaidSum = paidToServer,
                        PaymentType = _paymentType,
                        CashierId = _currentUser.Id,
                        DebtPaymentSum = oldDebtPaid,
                        CashAmount = cashSend,
                        CardAmount = cardSend
                    });

                if (result != null)
                {
                    double clientPrevDebt = _selectedOrder.Client?.DebtBalance ?? 0;

                    ShowReceipt(_selectedOrder, received, change, orderDebt, _paymentType,
                                clientPrevDebt, oldDebtPaid);

                    _selectedOrder = null;
                    ShowEmpty();
                    LoadOrders();
                }
                else
                {
                    MessageBox.Show("Server bilan aloqa yo'q. Buyurtma to'lovi uchun server ulanishi kerak.", "Diqqat",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Server xatosi: {ex.Message}", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnPay.IsEnabled = true;
                BtnPay.Content = "\uD83E\uDDFE   CHEK CHIQARISH VA TO'LOV";
            }
        }

        private void BtnClientHistory_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder?.Client == null)
            {
                MessageBox.Show("Bu buyurtma naqd xaridorga tegishli (mijoz tanlanmagan).",
                    "Diqqat", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new ClientHistoryDialog(_selectedOrder.Client) { Owner = this }.ShowDialog();
        }

        // ===================== RECEIPT =====================
        private void ShowReceipt(OrderDto order, double paid, double change, double debt,
                                 string payType, double clientPrevDebt, double oldDebtPaid = 0)
        {
            ShowReceiptOverlay(
                () => BuildReceiptVisual(order, paid, change, debt, payType, clientPrevDebt, oldDebtPaid),
                order.Id);
        }

        private FrameworkElement BuildReceiptVisual(OrderDto order, double paid, double change,
                                                    double debt, string payType, double clientPrevDebt,
                                                    double oldDebtPaid = 0)
        {
            var black = Brushes.Black;
            var gray = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
            var greenPrint = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));

            var paper = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(18),
                Width = 300,
                SnapsToDevicePixels = true
            };

            var sp = new StackPanel();

            void Center(string text, double size, FontWeight w, Brush? c = null)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = text,
                    FontSize = size,
                    FontWeight = w,
                    Foreground = c ?? black,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    FontFamily = new FontFamily("Consolas")
                });
            }

            void Dashed()
            {
                sp.Children.Add(new TextBlock
                {
                    Text = new string('-', 36),
                    Foreground = gray,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 4)
                });
            }

            void Row(string left, string right, bool bold = false, Brush? c = null, bool strike = false)
            {
                var g = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var lft = new TextBlock
                {
                    Text = left,
                    FontSize = 12,
                    Foreground = c ?? black,
                    FontFamily = new FontFamily("Consolas"),
                    FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    TextDecorations = strike ? TextDecorations.Strikethrough : null
                };
                var rgt = new TextBlock
                {
                    Text = right,
                    FontSize = 12,
                    Foreground = c ?? black,
                    FontFamily = new FontFamily("Consolas"),
                    TextAlignment = TextAlignment.Right,
                    FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    TextDecorations = strike ? TextDecorations.Strikethrough : null
                };
                Grid.SetColumn(rgt, 1);
                g.Children.Add(lft); g.Children.Add(rgt);
                sp.Children.Add(g);
            }

            Center("JESKO SAVDO", 20, FontWeights.Black);
            Center("Savdo cheki", 11, FontWeights.Normal, gray);
            Dashed();

            Row($"Chek #:", order.Id > 0 ? order.Id.ToString() : "OFLAYN", true);
            Row("Sana:", DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
            Row("Kassir:", _currentUser.FullName);
            Row("Sotuvchi:", order.SellerName);
            Row("Mijoz:", order.ClientName);
            Dashed();

            Center("MAHSULOTLAR", 11, FontWeights.Bold, gray);
            foreach (var it in order.Items)
            {
                var name = it.Product?.Name ?? $"#{it.ProductId}";
                sp.Children.Add(new TextBlock
                {
                    Text = name,
                    FontSize = 12,
                    Foreground = black,
                    FontFamily = new FontFamily("Consolas"),
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                });

                if (it.HasDiscount)
                {
                    // Asl narx: ustidan chizilgan (strikethrough), kulrang
                    Row($"  {it.Quantity} x {it.OriginalPrice:N0}",
                        $"{it.Quantity * it.OriginalPrice:N0}",
                        false, gray, strike: true);
                    // Skidkali narx: yashil, qalin
                    Row($"  {it.Quantity} x {it.Price:N0} (skidka)",
                        $"{it.Total:N0}",
                        true, greenPrint);
                }
                else
                {
                    Row($"  {it.Quantity} x {it.Price:N0}", $"{it.Total:N0}");
                }

                if (it.ReturnedQuantity > 0)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = $"    \u21A9 qaytarildi: {it.ReturnedQuantity} dona",
                        FontSize = 11,
                        Foreground = RedTextPrint(),
                        FontFamily = new FontFamily("Consolas")
                    });
                }
            }
            Dashed();

            // discOrig: OriginalPrice bo'lsa undan hisoblash (skidka uchun to'g'ri)
            double discOrig = Math.Round(order.Items.Sum(di =>
                di.HasDiscount ? di.OriginalPrice * di.Quantity : di.Total));
            double discAmount = discOrig - Math.Round(order.TotalSum);
            if (discAmount > 0.5)
            {
                double discPct = discOrig > 0.5 ? discAmount / discOrig * 100 : 0;
                Row("Chegirmagacha:", $"{discOrig:N0} so'm");
                Row($"Chegirma ({discPct:0.#}%):", $"-{discAmount:N0} so'm", true, greenPrint);
            }

            Row("JAMI:", $"{order.TotalSum:N0} so'm", true);
            if (string.Equals(payType, "Mixed", StringComparison.OrdinalIgnoreCase))
            {
                Row("  \uD83D\uDCB5 Naqd:", $"{order.CashAmount:N0} so'm", true);
                Row("  \uD83D\uDCB3 Plastik:", $"{order.CardAmount:N0} so'm", true);
                Row("To'landi (jami):", $"{paid:N0} so'm", true);
            }
            else
            {
                Row($"To'landi ({(payType == "Card" ? "Plastik" : "Naqd")}):", $"{paid:N0} so'm", true);
            }
            if (oldDebtPaid > 0.5)
                Row("Eski qarzga:", $"{oldDebtPaid:N0} so'm", true, new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8)));
            if (change > 0)
                Row("Qaytim:", $"{change:N0} so'm", true);
            if (debt > 0)
            {
                Row("QARZ:", $"{debt:N0} so'm", true, RedTextPrint());
            }
            if (order.Client != null)
            {
                double newDebt = Math.Max(0, clientPrevDebt + debt - oldDebtPaid);
                if (clientPrevDebt > 0.5 || debt > 0.5 || oldDebtPaid > 0.5)
                    Row("Mijoz umumiy qarzi:", $"{newDebt:N0} so'm", false,
                        newDebt > 0.5 ? RedTextPrint() : greenPrint);
            }

            if (order.RefundedSum > 0.5)
            {
                Dashed();
                Row("Qaytarilgan (vozvrat):", $"-{order.RefundedSum:N0} so'm", true, RedTextPrint());
                Row("Yakuniy (sof) summa:", $"{Math.Max(0, Math.Round(order.TotalSum - order.RefundedSum)):N0} so'm", true);
            }
            Dashed();

            Center("Xaridingiz uchun rahmat! \uD83D\uDE4F", 12, FontWeights.SemiBold);
            Center("Developer by ISA", 10, FontWeights.Normal, gray);

            try
            {
                var qb = new System.Text.StringBuilder();
                qb.AppendLine("JESKO SAVDO - Chek");
                if (order.Id > 0) qb.AppendLine($"Chek #{order.Id}");
                qb.AppendLine(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                qb.AppendLine("-----------------------------");
                foreach (var it in order.Items)
                {
                    var nm = it.Product?.Name ?? $"#{it.ProductId}";
                    if (it.HasDiscount)
                        qb.AppendLine($"{nm}  {it.Quantity} x {it.OriginalPrice:N0} -> {it.Price:N0} = {it.Total:N0}");
                    else
                        qb.AppendLine($"{nm}  {it.Quantity} x {it.Price:N0} = {it.Total:N0}");
                }
                qb.AppendLine("-----------------------------");
                qb.AppendLine($"JAMI: {order.TotalSum:N0} so'm");
                qb.AppendLine("");
                qb.AppendLine("Aloqa uchun:");
                qb.AppendLine("+998902927770 Abdulazizxon");

                var qr = ReceiptPrinter.MakeQr(qb.ToString(), 160);
                if (qr != null)
                {
                    qr.HorizontalAlignment = HorizontalAlignment.Center;
                    sp.Children.Add(qr);
                    Center("Aloqa uchun: +998 90 292 77 70 (Abdulazizxon)", 9, FontWeights.Normal, gray);
                }
            }
            catch { }

            paper.Child = sp;
            return paper;
        }

        private static Brush RedTextPrint() => new SolidColorBrush(Color.FromRgb(0xC0, 0x20, 0x20));

        // ===================== HISTORY (my sales) =====================
        private async void LoadHistory() => await ReloadHistoryAsync();

        private async Task ReloadHistoryAsync()
        {
            var from = DpHistFrom.SelectedDate ?? DateTime.Today.AddDays(-30);
            var to = DpHistTo.SelectedDate ?? DateTime.Today;

            var orders = await ApiClient.GetAsync<List<OrderDto>>(
                $"api/Orders/history?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}") ?? new List<OrderDto>();

            _historyOrders = orders
                .Where(o => o.Cashier != null && o.Cashier.Id == _currentUser.Id)
                .OrderByDescending(o => o.CreatedAt)
                .ToList();

            DgHistory.ItemsSource = _historyOrders;
            TxtHistEmpty.Visibility = _historyOrders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            var returns = await ApiClient.GetAsync<List<ReturnDto>>(
                $"api/Returns?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&cashierId={_currentUser.Id}") ?? new List<ReturnDto>();
            double retCash = returns.Sum(r => r.CashAmount);
            double retCard = returns.Sum(r => r.CardAmount);
            double retTotal = returns.Sum(r => r.TotalSum);

            double paid = _historyOrders.Sum(o => o.PaidSum) - (retCash + retCard);
            double cash = _historyOrders.Sum(CashPart) - retCash;
            double card = _historyOrders.Sum(CardPart) - retCard;

            TxtSumCount.Text = $"{_historyOrders.Count} ta";
            TxtSumPaid.Text = $"{paid:N0}";
            TxtSumCash.Text = $"{cash:N0}";
            TxtSumCard.Text = $"{card:N0}";
            TxtSumDebt.Text = $"{_historyOrders.Sum(o => o.Debt):N0}";

            if (returns.Count > 0)
            {
                TxtHistReturnInfo.Visibility = Visibility.Visible;
                TxtHistReturnInfo.Text = $"\u21A9\uFE0F Shu davrda qaytarilgan (vozvrat): {retTotal:N0} so'm  \u2022  {returns.Count} ta  (tushumdan ayirildi)";
            }
            else
            {
                TxtHistReturnInfo.Visibility = Visibility.Collapsed;
            }
        }

        private static bool IsCash(string? pt) =>
            pt != null && (pt.Equals("Cash", StringComparison.OrdinalIgnoreCase) || pt.StartsWith("Naq", StringComparison.OrdinalIgnoreCase));

        private static bool IsCard(string? pt) =>
            pt != null && (pt.Equals("Card", StringComparison.OrdinalIgnoreCase) || pt.StartsWith("Plas", StringComparison.OrdinalIgnoreCase));

        private static double CashPart(OrderDto o)
        {
            if (o.CashAmount > 0.5 || o.CardAmount > 0.5) return o.CashAmount;
            return IsCard(o.PaymentType) ? 0 : o.PaidSum;
        }

        private static double CardPart(OrderDto o)
        {
            if (o.CashAmount > 0.5 || o.CardAmount > 0.5) return o.CardAmount;
            return IsCard(o.PaymentType) ? o.PaidSum : 0;
        }

        private void BtnHistFilter_Click(object sender, RoutedEventArgs e) => LoadHistory();

        private void BtnReprint_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not OrderDto o) return;
            double debt = o.Debt > 0 ? o.Debt : 0;
            double change = 0;
            double clientPrevDebt = o.Client?.DebtBalance ?? 0;
            ShowReceipt(o, o.PaidSum, change, debt, o.PaymentType, Math.Max(0, clientPrevDebt - debt));
        }

        private void BtnReturn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not OrderDto o) return;

            if (o.Status == "Pending")
            {
                MessageBox.Show("To'lanmagan buyurtmadan qaytarib bo'lmaydi.", "Diqqat",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (o.Items == null || o.Items.All(i => (i.Quantity - i.ReturnedQuantity) <= 0))
            {
                MessageBox.Show("Bu chekdagi barcha mahsulotlar allaqachon qaytarilgan.", "Diqqat",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ShowReturnOverlay(o);
        }

        // ===================== WINDOW CONTROLS =====================
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            _refreshTimer.Stop();
            new LoginWindow().Show();
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _refreshTimer.Stop();
            Close();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState.Minimized;

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Normal)
            {
                this.MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;
                WindowState = WindowState.Maximized;
                BtnMaximizeCashier.Content = "\uD83D\uDDD7";
            }
            else
            {
                WindowState = WindowState.Normal;
                BtnMaximizeCashier.Content = "\uD83D\uDDD6";
            }
        }

        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }
    }
}
