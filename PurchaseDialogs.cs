using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // Firma qo'shish / tahrirlash.
    public class SupplierDialog : Window
    {
        private readonly TextBox _name, _phone, _note;
        private readonly SupplierDto? _existing;
        private readonly IosSwitch _debtSwitch;
        private readonly Border _debtPanel;
        private readonly TextBox _debtAmount;
        private readonly DatePicker _debtDue;
        private bool _debtOn;
        private bool _formatting;
        public SupplierDto? Created { get; private set; }

        public SupplierDialog(SupplierDto? s = null)
        {
            _existing = s;
            bool isNew = s == null;
            var body = DialogKit.BuildShell(this, isNew ? "🏾d" : "✏️",
                isNew ? "Yangi firma qo'shish" : "Firmani tahrirlash", 460);
            body.Children.Add(DialogKit.Label("FIRMA NOMI"));
            var f1 = DialogKit.TextField(s?.Name ?? ""); _name = f1.box; _name.Focus(); body.Children.Add(f1.border);
            body.Children.Add(DialogKit.Label("TELEFON RAQAMI (ixtiyoriy)"));
            var f2 = DialogKit.TextField(s?.Phone ?? ""); _phone = f2.box; body.Children.Add(f2.border);
            body.Children.Add(DialogKit.Label("IZOH (ixtiyoriy)"));
            var f3 = DialogKit.TextField(s?.Note ?? ""); _note = f3.box; body.Children.Add(f3.border);
            body.Children.Add(DialogKit.Divider());
            var switchRow = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            switchRow.ColumnDefinitions.Add(new ColumnDefinition());
            switchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var switchLabel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            switchLabel.Children.Add(new TextBlock { Text = "💳  Boshlang'ich qarz", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = DialogKit.TextPrimary });
            switchLabel.Children.Add(new TextBlock { Text = "Ilovagacha shu firmadan qolgan eski qarz bo'lsa — yoqing.", FontSize = 11, Foreground = DialogKit.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 8, 0) });
            Grid.SetColumn(switchLabel, 0); switchRow.Children.Add(switchLabel);
            _debtSwitch = new IosSwitch(false);
            _debtSwitch.Toggled += (_, _) => { _debtOn = _debtSwitch.IsOn; UpdateDebtPanel(); };
            Grid.SetColumn(_debtSwitch, 1); switchRow.Children.Add(_debtSwitch); body.Children.Add(switchRow);
            var debtSp = new StackPanel();
            debtSp.Children.Add(DialogKit.LabelCompact(isNew ? "FIRMADAN JAMI QARZINGIZ (so'm)" : "JORIY QARZ (to'lov/kirim orqali o'zgaradi)"));
            var fa = DialogKit.TextField(isNew ? "" : ((long)Math.Round(s!.DebtBalance)).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "), 44);
            _debtAmount = fa.box;
            if (!isNew) _debtAmount.IsReadOnly = true;
            else _debtAmount.TextChanged += DebtAmount_Changed;
            debtSp.Children.Add(fa.border);
            debtSp.Children.Add(DialogKit.LabelCompact("QARZNI ESLATISH SANASI (ixtiyoriy)"));
            _debtDue = new DatePicker { Height = 44, FontSize = 14, SelectedDate = s?.DebtDueDate };
            debtSp.Children.Add(_debtDue);
            debtSp.Children.Add(new TextBlock { Text = isNew ? "💡 Bu summa firma qarzi sifatida yoziladi." : "💡 Sana tanlasangiz — o'sha kuni eslatma chiqadi.", FontSize = 11, Foreground = DialogKit.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 2) });
            _debtPanel = new Border { Child = debtSp, Margin = new Thickness(0, 6, 0, 0) };
            body.Children.Add(_debtPanel);
            _debtOn = !isNew && (s!.HasDebt || s.DebtDueDate.HasValue);
            _debtSwitch.SetOn(_debtOn, raise: false, animate: false);
            UpdateDebtPanel();
            var row = DialogKit.ButtonRow();
            row.Children.Add(DialogKit.CancelButton(this));
            var save = DialogKit.GoldButton(isNew ? "➕  Saqlash" : "💾  Yangilash", 150, 44);
            save.Click += Save_Click; row.Children.Add(save); body.Children.Add(row);
        }
        private void UpdateDebtPanel() => _debtPanel.Visibility = _debtOn ? Visibility.Visible : Visibility.Collapsed;
        private void DebtAmount_Changed(object sender, TextChangedEventArgs e)
        {
            if (_formatting) return; _formatting = true;
            string digits = new string((_debtAmount.Text ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length > 0 && double.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out double val))
            { string f = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "); if (f != _debtAmount.Text) { _debtAmount.Text = f; _debtAmount.CaretIndex = f.Length; } }
            else if (digits.Length == 0 && (_debtAmount.Text?.Length ?? 0) != 0) _debtAmount.Text = "";
            _formatting = false;
        }
        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_name.Text)) { MessageBox.Show("Firma nomini kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            double openingDebt = (_debtOn && _existing == null) ? FirmPaymentPanel.ParseNum(_debtAmount.Text) : 0;
            if (openingDebt < 0) openingDebt = 0;
            DateTime? due = _debtOn ? _debtDue.SelectedDate : null;
            if (_existing == null)
            {
                var data = new { Name = _name.Text.Trim(), Phone = _phone.Text.Trim(), Note = _note.Text.Trim(), DebtBalance = openingDebt, DebtDueDate = openingDebt > 0.5 ? due : null };
                var created = await ApiClient.PostAsync<SupplierDto>("api/Suppliers", data);
                if (created != null) { Created = created; DialogResult = true; Close(); }
                else MessageBox.Show("Xatolik!", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                var data = new { Name = _name.Text.Trim(), Phone = _phone.Text.Trim(), Note = _note.Text.Trim(), DebtDueDate = (_debtOn && _existing.HasDebt) ? due : (DateTime?)null };
                bool ok = await ApiClient.PutAsync<object>($"api/Suppliers/{_existing.Id}", data) != null;
                if (ok) { DialogResult = true; Close(); }
                else MessageBox.Show("Xatolik!", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    // Firmaga qarz to'lash + to'lovlar tarixi
    public class SupplierDebtDialog : Window
    {
        public bool PaymentMade { get; private set; }
        private readonly SupplierDto _supplier;
        private readonly TextBox _amount;
        private readonly TextBlock _debtNow, _remainPreview;
        private readonly StackPanel _historyPanel;
        private readonly Button _payBtn;
        private bool _formatting;
        private double _currentDebt;

        public SupplierDebtDialog(SupplierDto supplier)
        {
            _supplier = supplier; _currentDebt = supplier.DebtBalance;
            var body = DialogKit.BuildShell(this, "💵", $"Firmaga to'lash — {supplier.Name}", 460);
            var debtCard = new Border { Background = DialogKit.InfoBg, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 4, 0, 6) };
            var debtSp = new StackPanel();
            debtSp.Children.Add(new TextBlock { Text = "BIZNING QARZIMIZ", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextMuted });
            _debtNow = new TextBlock { Text = $"{_currentDebt:N0} so'm", FontSize = 30, FontWeight = FontWeights.Black, Foreground = DialogKit.Red };
            debtSp.Children.Add(_debtNow); debtCard.Child = debtSp; body.Children.Add(debtCard);
            body.Children.Add(DialogKit.Label("TO'LANAYOTGAN SUMMA"));
            var f = DialogKit.TextField(""); _amount = f.box; _amount.TextChanged += Amount_Changed; body.Children.Add(f.border);
            var quickRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            var payAllBtn = DialogKit.MakeButton("Hammasini to'lash", DialogKit.InputBg, DialogKit.InputBorder, DialogKit.TextPrimary, 150, 36, 12);
            payAllBtn.HorizontalAlignment = HorizontalAlignment.Left;
            payAllBtn.Click += (_, _) => _amount.Text = ((long)Math.Round(_currentDebt)).ToString();
            quickRow.Children.Add(payAllBtn);
            _remainPreview = new TextBlock { Text = $"Qoladi: {_currentDebt:N0} so'm", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextSecond, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            quickRow.Children.Add(_remainPreview); body.Children.Add(quickRow);
            body.Children.Add(DialogKit.Label("TO'LOVLAR TARIXI"));
            _historyPanel = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 200, Content = _historyPanel };
            _historyPanel.Children.Add(new TextBlock { Text = "Yuklanmoqda...", FontSize = 12, Foreground = DialogKit.TextMuted, Margin = new Thickness(2, 4, 0, 0) });
            body.Children.Add(scroll);
            var row = DialogKit.ButtonRow(); row.Children.Add(DialogKit.CancelButton(this));
            _payBtn = DialogKit.GoldButton("💵  To'lash", 150, 44); _payBtn.Click += Pay_Click; row.Children.Add(_payBtn); body.Children.Add(row);
            Loaded += async (_, _) => await LoadHistoryAsync();
        }
        private double ParseAmount() { var raw = (_amount.Text ?? "").Replace(" ", "").Replace(",", ""); return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0; }
        private void Amount_Changed(object sender, TextChangedEventArgs e)
        {
            if (!_formatting)
            {
                _formatting = true;
                string digits = new string((_amount.Text ?? "").Where(char.IsDigit).ToArray());
                if (digits.Length > 0 && double.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out double val))
                { string formatted = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " "); if (formatted != _amount.Text) { _amount.Text = formatted; _amount.CaretIndex = formatted.Length; } }
                else if (digits.Length == 0 && _amount.Text?.Length != 0) _amount.Text = "";
                _formatting = false;
            }
            double amt = Math.Min(ParseAmount(), _currentDebt); double remain = _currentDebt - amt;
            _remainPreview.Text = $"Qoladi: {remain:N0} so'm";
            _remainPreview.Foreground = remain > 0.01 ? DialogKit.Red : DialogKit.GreenHover;
        }
        private async Task LoadHistoryAsync()
        {
            var list = await ApiClient.GetAsync<List<SupplierPaymentDto>>($"api/Suppliers/{_supplier.Id}/payments") ?? new();
            _historyPanel.Children.Clear();
            if (list.Count == 0) { _historyPanel.Children.Add(new TextBlock { Text = "Hozircha to'lovlar yo'q.", FontSize = 12, Foreground = DialogKit.TextMuted, Margin = new Thickness(2, 4, 0, 0) }); return; }
            foreach (var p in list)
            {
                var rowBd = new Border { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6) };
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = $"- {p.AmountDisplay}", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = DialogKit.GreenHover });
                left.Children.Add(new TextBlock { Text = p.DateDisplay, FontSize = 11, Foreground = DialogKit.TextMuted });
                if (p.HasNote) left.Children.Add(new TextBlock { Text = "📝 " + p.NoteDisplay, FontSize = 11, Foreground = DialogKit.TextSecond, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 8, 0) });
                Grid.SetColumn(left, 0); g.Children.Add(left);
                var right = new TextBlock { Text = $"Qoldiq: {p.RemainingDisplay}", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = p.RemainingAfter > 0.01 ? DialogKit.Red : DialogKit.TextMuted, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(right, 1); g.Children.Add(right);
                rowBd.Child = g; _historyPanel.Children.Add(rowBd);
            }
        }
        private async void Pay_Click(object sender, RoutedEventArgs e)
        {
            double amount = ParseAmount();
            if (amount <= 0) { MessageBox.Show("To'lov summasini kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (_currentDebt <= 0.01) { MessageBox.Show("Bu firmaga qarzimiz yo'q.", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            _payBtn.IsEnabled = false;
            var (ok, _, bodyText) = await ApiClient.PostDetailedAsync($"api/Suppliers/{_supplier.Id}/payments", new { Amount = amount });
            if (ok)
            {
                double applied = Math.Min(amount, _currentDebt);
                _currentDebt = Math.Round(_currentDebt - applied, 2);
                _supplier.DebtBalance = _currentDebt;
                _debtNow.Text = $"{_currentDebt:N0} so'm";
                _amount.Text = "";
                await LoadHistoryAsync();
                MessageBox.Show($"To'lov qabul qilindi: {applied:N0} so'm\nQolgan qarz: {_currentDebt:N0} so'm", "\u2705 Bajarildi", MessageBoxButton.OK, MessageBoxImage.Information);
                PaymentMade = true;
            }
            else
            {
                string msg = string.IsNullOrWhiteSpace(bodyText) ? "To'lovda xatolik." : bodyText;
                MessageBox.Show(msg, "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            _payBtn.IsEnabled = true;
        }
    }

    // Firma tarixi: kirimlar va to'lovlar
    public class SupplierHistoryDialog : Window
    {
        public SupplierHistoryDialog(SupplierDto s, List<PurchaseDto> purchases, List<SupplierPaymentDto> payments)
        {
            var body = DialogKit.BuildShell(this, "📜", $"Tarix — {s.Name}", 560);
            body.Children.Add(DialogKit.InfoCard("💰", "BIZNING QARZIMIZ", $"{s.DebtBalance:N0} so'm", s.DebtBalance > 0.5 ? DialogKit.Red : DialogKit.GreenHover));
            body.Children.Add(DialogKit.Label("KIRIMLAR (xaridlar) — tafsilot uchun ustiga bosing"));
            var purPanel = new StackPanel();
            if (purchases.Count == 0) purPanel.Children.Add(MutedLine("Kirimlar yo'q."));
            else foreach (var p in purchases)
            {
                var rowB = HistoryRow($"#{p.Id} \u2022 {p.CreatedDisplay}", $"Jami: {p.TotalDisplay}  \u2022  To'langan: {p.PaidDisplay}", p.HasDebt ? $"Qarz: {p.DebtDisplay}" : "\u2705 To'langan", p.HasDebt ? DialogKit.Red : DialogKit.GreenHover);
                rowB.Cursor = Cursors.Hand;
                var captured = p;
                rowB.MouseLeftButtonDown += (_, _) => new PurchaseDetailsDialog(captured) { Owner = this }.ShowDialog();
                purPanel.Children.Add(rowB);
            }
            body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 200, Content = purPanel });
            body.Children.Add(DialogKit.Label("FIRMAGA TO'LOVLAR"));
            var payPanel = new StackPanel();
            if (payments.Count == 0) payPanel.Children.Add(MutedLine("To'lovlar yo'q."));
            else foreach (var p in payments)
                payPanel.Children.Add(HistoryRow(p.DateDisplay, $"- {p.AmountDisplay}", $"Qoldiq: {p.RemainingDisplay}", p.RemainingAfter > 0.5 ? DialogKit.Red : DialogKit.TextMuted));
            body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 160, Content = payPanel });
            var row = DialogKit.ButtonRow();
            var ok = DialogKit.GoldButton("Yopish", 130, 44);
            ok.Click += (_, _) => { DialogResult = true; Close(); };
            row.Children.Add(ok); body.Children.Add(row);
        }
        private static TextBlock MutedLine(string text) => new() { Text = text, FontSize = 12, Foreground = DialogKit.TextMuted, Margin = new Thickness(2, 4, 0, 0) };
        private static Border HistoryRow(string title, string mid, string right, Brush rightColor)
        {
            var bd = new Border { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6) };
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextPrimary });
            left.Children.Add(new TextBlock { Text = mid, FontSize = 11, Foreground = DialogKit.TextSecond, Margin = new Thickness(0, 2, 8, 0) });
            Grid.SetColumn(left, 0); g.Children.Add(left);
            var r = new TextBlock { Text = right, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = rightColor, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(r, 1); g.Children.Add(r);
            bd.Child = g; return bd;
        }
    }

    // Kirim tafsilotlari
    public class PurchaseDetailsDialog : Window
    {
        public PurchaseDetailsDialog(PurchaseDto p)
        {
            var body = DialogKit.BuildShell(this, "📋", $"Kirim #{p.Id} — {p.SupplierName}", 540);
            var info = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            info.Children.Add(WrapCard(DialogKit.InfoCard("📅", "SANA", p.CreatedDisplay, DialogKit.TextPrimary)));
            info.Children.Add(WrapCard(DialogKit.InfoCard("💰", "JAMI", p.TotalDisplay, DialogKit.GoldHover)));
            info.Children.Add(WrapCard(DialogKit.InfoCard("\u2705", "TO'LANGAN", p.PaidDisplay, DialogKit.GreenHover)));
            info.Children.Add(WrapCard(DialogKit.InfoCard("\ud83d\udd34", "QARZ", p.DebtDisplay, p.HasDebt ? DialogKit.Red : DialogKit.TextMuted)));
            if (p.DueDate.HasValue) info.Children.Add(WrapCard(DialogKit.InfoCard("\u23f0", "TO'LASH MUDDATI", p.DueDisplay, DialogKit.GoldHover)));
            body.Children.Add(info);
            if (!string.IsNullOrWhiteSpace(p.Note)) body.Children.Add(new TextBlock { Text = "📝 " + p.NoteDisplay, FontSize = 12, Foreground = DialogKit.TextSecond, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 0, 0) });
            body.Children.Add(DialogKit.Label("MAHSULOTLAR"));
            var list = new StackPanel();
            foreach (var it in p.Items)
            {
                var bd = new Border { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6) };
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = it.ProductName, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextPrimary });
                left.Children.Add(new TextBlock { Text = $"{it.QtyDisplay}  \u00d7  {it.UnitCostDisplay}", FontSize = 11, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 2, 8, 0) });
                Grid.SetColumn(left, 0); g.Children.Add(left);
                var r = new TextBlock { Text = it.LineTotalDisplay, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = DialogKit.GoldHover, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(r, 1); g.Children.Add(r);
                bd.Child = g; list.Children.Add(bd);
            }
            body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 260, Content = list });
            var row = DialogKit.ButtonRow(); var ok = DialogKit.GoldButton("Yopish", 130, 44);
            ok.Click += (_, _) => { DialogResult = true; Close(); }; row.Children.Add(ok); body.Children.Add(row);
        }
        private static Border WrapCard(Border card) { card.Margin = new Thickness(0, 0, 8, 8); card.MinWidth = 150; return card; }
    }

    // Qarz muddati eslatma oynasi
    public class DueRemindersDialog : Window
    {
        public bool Changed { get; private set; }
        private readonly List<PurchaseDto> _items;
        private readonly List<SupplierDto> _supplierItems;
        private readonly List<ClientDto> _clientItems;
        private readonly StackPanel _listPanel;
        private readonly TextBlock _emptyText;

        public DueRemindersDialog(List<PurchaseDto> due) : this(due, new List<SupplierDto>(), new List<ClientDto>()) { }
        public DueRemindersDialog(List<PurchaseDto> due, List<SupplierDto> supplierDue) : this(due, supplierDue, new List<ClientDto>()) { }
        public DueRemindersDialog(List<PurchaseDto> due, List<SupplierDto> supplierDue, List<ClientDto> clientDue)
        {
            _items = due ?? new(); _supplierItems = supplierDue ?? new(); _clientItems = clientDue ?? new();
            var body = DialogKit.BuildShell(this, "🔔", "To'lov muddati kelgan qarzlar", 620);
            int totalCount = _items.Count + _supplierItems.Count + _clientItems.Count;
            double totalDebt = _items.Sum(p => p.Debt) + _supplierItems.Sum(s => s.DebtBalance) + _clientItems.Sum(c => c.DebtBalance);
            body.Children.Add(DialogKit.InfoCard("⏰", "BUGUN / MUDDATI O'TGAN QARZLAR", $"{totalCount} ta \u2022 jami {totalDebt:N0} so'm", totalCount > 0 ? DialogKit.Red : DialogKit.GreenHover));
            _emptyText = new TextBlock { Text = "\u2705 Hammasi ko'rib chiqildi.", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.GreenHover, Margin = new Thickness(2, 10, 0, 0), Visibility = Visibility.Collapsed };
            body.Children.Add(_emptyText);
            _listPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 420, Content = _listPanel });
            RenderList();
            var row = DialogKit.ButtonRow(); var ok = DialogKit.GoldButton("Yopish", 130, 44);
            ok.Click += (_, _) => { DialogResult = true; Close(); }; row.Children.Add(ok); body.Children.Add(row);
        }
        private void RenderList()
        {
            _listPanel.Children.Clear();
            if (_items.Count == 0 && _supplierItems.Count == 0 && _clientItems.Count == 0) { _emptyText.Visibility = Visibility.Visible; return; }
            _emptyText.Visibility = Visibility.Collapsed;
            foreach (var p in _items.ToList()) _listPanel.Children.Add(BuildCard(p));
            foreach (var s in _supplierItems.ToList()) _listPanel.Children.Add(BuildSupplierCard(s));
            foreach (var c in _clientItems.ToList()) _listPanel.Children.Add(BuildClientCard(c));
        }
        private Border BuildSupplierCard(SupplierDto s)
        {
            var card = MakeCard();
            var sp = new StackPanel();
            var head = MakeHead("🏾d " + s.Name, "⏰ Muddat: " + s.DueDisplay);
            sp.Children.Add(head);
            sp.Children.Add(new TextBlock { Text = "💳 Boshlang'ich qarz", FontSize = 11, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 4, 0, 0) });
            if (!string.IsNullOrWhiteSpace(s.Phone)) sp.Children.Add(new TextBlock { Text = "📞 " + s.Phone, FontSize = 11, Foreground = DialogKit.TextSecond, Margin = new Thickness(0, 2, 0, 0) });
            sp.Children.Add(new TextBlock { Text = $"Bizning qarzimiz: {s.DebtBalance:N0} so'm", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.Red, Margin = new Thickness(0, 6, 0, 0) });
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ackBtn = DialogKit.MakeButton("\u2705 Tushunarli", DialogKit.InputBg, DialogKit.InputBorder, DialogKit.TextPrimary, 150, 38, 13);
            ackBtn.Margin = new Thickness(0, 0, 10, 0);
            ackBtn.Click += async (_, _) => await AckSupplierAsync(s, card); btnRow.Children.Add(ackBtn);
            var payBtn = DialogKit.MakeButton("💵 To'landi", DialogKit.Green, DialogKit.GreenHover, Brushes.White, 150, 38, 13);
            payBtn.Click += async (_, _) => await PaySupplierAsync(s, card); btnRow.Children.Add(payBtn);
            sp.Children.Add(btnRow); card.Child = sp; return card;
        }
        private async Task AckSupplierAsync(SupplierDto s, Border card)
        {
            if (!await ApiClient.PostVoidAsync($"api/Suppliers/{s.Id}/ack")) { MessageBox.Show("Eslatmani yopib bo'lmadi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            Changed = true; RemoveSupplierCard(s, card);
        }
        private async Task PaySupplierAsync(SupplierDto s, Border card)
        {
            var dlg = new SupplierDebtDialog(s) { Owner = this }; dlg.ShowDialog();
            if (dlg.PaymentMade) { Changed = true; await ApiClient.PostVoidAsync($"api/Suppliers/{s.Id}/ack"); RemoveSupplierCard(s, card); }
        }
        private void RemoveSupplierCard(SupplierDto s, Border card) { _supplierItems.Remove(s); _listPanel.Children.Remove(card); if (_items.Count == 0 && _supplierItems.Count == 0 && _clientItems.Count == 0) _emptyText.Visibility = Visibility.Visible; }
        private Border BuildClientCard(ClientDto c)
        {
            var card = MakeCard();
            var sp = new StackPanel();
            sp.Children.Add(MakeHead("\ud83d\udc64 " + c.Name, "\u23f0 Muddat: " + c.DueDisplay));
            sp.Children.Add(new TextBlock { Text = "\ud83d\udcb3 Boshlang'ich qarz", FontSize = 11, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 4, 0, 0) });
            if (!string.IsNullOrWhiteSpace(c.Phone)) sp.Children.Add(new TextBlock { Text = "\ud83d\udcde " + c.Phone, FontSize = 11, Foreground = DialogKit.TextSecond, Margin = new Thickness(0, 2, 0, 0) });
            sp.Children.Add(new TextBlock { Text = $"Mijoz qarzi: {c.DebtBalance:N0} so'm", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.Red, Margin = new Thickness(0, 6, 0, 0) });
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ackBtn = DialogKit.MakeButton("\u2705 Tushunarli", DialogKit.InputBg, DialogKit.InputBorder, DialogKit.TextPrimary, 150, 38, 13);
            ackBtn.Margin = new Thickness(0, 0, 10, 0);
            ackBtn.Click += async (_, _) => await AckClientAsync(c, card); btnRow.Children.Add(ackBtn);
            var payBtn = DialogKit.MakeButton("\ud83d\udcb5 To'landi", DialogKit.Green, DialogKit.GreenHover, Brushes.White, 150, 38, 13);
            payBtn.Click += async (_, _) => await PayClientAsync(c, card); btnRow.Children.Add(payBtn);
            sp.Children.Add(btnRow); card.Child = sp; return card;
        }
        private async Task AckClientAsync(ClientDto c, Border card)
        {
            if (!await ApiClient.PostVoidAsync($"api/Clients/{c.Id}/ack")) { MessageBox.Show("Eslatmani yopib bo'lmadi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            Changed = true; RemoveClientCard(c, card);
        }
        private async Task PayClientAsync(ClientDto c, Border card)
        {
            var dlg = new ClientDebtDialog(c) { Owner = this }; dlg.ShowDialog();
            if (dlg.PaymentMade) { Changed = true; await ApiClient.PostVoidAsync($"api/Clients/{c.Id}/ack"); RemoveClientCard(c, card); }
        }
        private void RemoveClientCard(ClientDto c, Border card) { _clientItems.Remove(c); _listPanel.Children.Remove(card); if (_items.Count == 0 && _supplierItems.Count == 0 && _clientItems.Count == 0) _emptyText.Visibility = Visibility.Visible; }
        private Border BuildCard(PurchaseDto p)
        {
            var card = MakeCard();
            var sp = new StackPanel();
            sp.Children.Add(MakeHead("\ud83c\udffed " + p.SupplierName, "\u23f0 Muddat: " + p.DueDisplay));
            sp.Children.Add(new TextBlock { Text = $"\ud83d\udcc5 Olingan: {p.CreatedDisplay}", FontSize = 11, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 4, 0, 0) });
            if (p.Items?.Count > 0)
            {
                string prods = string.Join(", ", p.Items.Select(i => $"{i.ProductName} ({i.QtyDisplay})"));
                sp.Children.Add(new TextBlock { Text = "\ud83d\udce6 " + prods, FontSize = 12, Foreground = DialogKit.TextSecond, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            }
            sp.Children.Add(new TextBlock { Text = $"Jami: {p.TotalDisplay}   \u2022   To'langan: {p.PaidDisplay}   \u2022   Qarz: {p.DebtDisplay}", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextPrimary, Margin = new Thickness(0, 6, 0, 0) });
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ackBtn = DialogKit.MakeButton("\u2705 Tushunarli", DialogKit.InputBg, DialogKit.InputBorder, DialogKit.TextPrimary, 150, 38, 13);
            ackBtn.Margin = new Thickness(0, 0, 10, 0);
            ackBtn.Click += async (_, _) => await AckAsync(p, card); btnRow.Children.Add(ackBtn);
            var payBtn = DialogKit.MakeButton("\ud83d\udcb5 To'landi", DialogKit.Green, DialogKit.GreenHover, Brushes.White, 150, 38, 13);
            payBtn.Click += async (_, _) => await PayAsync(p, card); btnRow.Children.Add(payBtn);
            sp.Children.Add(btnRow); card.Child = sp; return card;
        }
        private async Task AckAsync(PurchaseDto p, Border card)
        {
            if (!await ApiClient.PostVoidAsync($"api/Purchases/{p.Id}/ack")) { MessageBox.Show("Eslatmani yopib bo'lmadi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            Changed = true; RemoveCard(p, card);
        }
        private async Task PayAsync(PurchaseDto p, Border card)
        {
            if (p.Supplier == null) { MessageBox.Show("Firma topilmadi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            var dlg = new SupplierDebtDialog(p.Supplier) { Owner = this }; dlg.ShowDialog();
            if (dlg.PaymentMade) { Changed = true; await ApiClient.PostVoidAsync($"api/Purchases/{p.Id}/ack"); RemoveCard(p, card); }
        }
        private void RemoveCard(PurchaseDto p, Border card) { _items.Remove(p); _listPanel.Children.Remove(card); if (_items.Count == 0 && _supplierItems.Count == 0) _emptyText.Visibility = Visibility.Visible; }
        private static Border MakeCard() => new() { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Red, BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 10) };
        private static Grid MakeHead(string left, string right)
        {
            var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(new TextBlock { Text = left, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = DialogKit.TextPrimary });
            var badge = new TextBlock { Text = right, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.GoldHover, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(badge, 1); head.Children.Add(badge); return head;
        }
    }


    // ═════════════════════════════════════════════════════════
    //  YANGI KIRIM (OLUV) DIALOGI
    //  - Mahsulot: TextBox qidiruv + filtrlangan popup
    //  - Blok / Dona toggle (aniq labellar)
    //  - Jonli jami preview
    //  - Dona rejimida PiecesPerBlock=1
    // ═════════════════════════════════════════════════════════
    public class PurchaseDialog : Window
    {
        private class PurchaseLine
        {
            public ProductDto Product { get; set; } = null!;
            public int Quantity { get; set; }
            public double UnitCost { get; set; }
            public bool IsBlock { get; set; }
            public int EffectivePPB => IsBlock ? (Product.QuantityInBlock > 0 ? Product.QuantityInBlock : 1) : 1;
            public double LineTotal => Quantity * UnitCost;
        }

        private List<ProductDto> _products = new();
        private readonly List<PurchaseLine> _lines = new();
        private ProductDto? _selectedProduct;
        private bool _isBlockMode = true;

        private readonly TextBox _searchBox;
        private readonly System.Windows.Controls.Primitives.Popup _searchPopup;
        private readonly ListBox _searchList;
        private readonly TextBlock _selectedDisplay;
        private readonly Button _blokBtn, _donaBtn;
        private readonly TextBox _qtyBox, _costBox;
        private readonly TextBlock _qtyLabel, _costLabel, _linePreview;
        private readonly TextBox _noteBox;
        private readonly StackPanel _itemsPanel;
        private readonly TextBlock _totalText;
        private readonly FirmPaymentPanel _firmPay;

        public PurchaseDialog()
        {
            var body = DialogKit.BuildShell(this, "📥", "Yangi kirim (oluv)", 660);

            // ── MAHSULOT QIDIRISH ────────────────────
            body.Children.Add(DialogKit.Label("MAHSULOT QIDIRISH"));
            _selectedDisplay = new TextBlock { Text = "Mahsulot tanlanmagan", FontSize = 12, Foreground = DialogKit.TextMuted, Margin = new Thickness(2, 0, 0, 6) };
            body.Children.Add(_selectedDisplay);

            var searchBorder = new Border { Background = DialogKit.InputBg, BorderBrush = DialogKit.InputBorder, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(8), Height = 44 };
            var searchGrid = new Grid();
            var hint = new TextBlock { Text = "Mahsulot nomini yozing...", Foreground = DialogKit.TextMuted, FontSize = 14, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            _searchBox = new TextBox { Background = Brushes.Transparent, Foreground = DialogKit.TextPrimary, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(12, 0, 12, 0), FontSize = 14 };
            _searchBox.TextChanged += (_, _) => { hint.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed; OnSearchChanged(_searchBox.Text); };
            searchGrid.Children.Add(hint); searchGrid.Children.Add(_searchBox); searchBorder.Child = searchGrid;

            _searchList = new ListBox { Background = DialogKit.InputBg, Foreground = DialogKit.TextPrimary, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), MaxHeight = 200, FontSize = 13 };
            _searchList.SelectionChanged += (_, _) => { if (_searchList.Tag is List<ProductDto> tag && _searchList.SelectedIndex >= 0 && _searchList.SelectedIndex < tag.Count) PickProduct(tag[_searchList.SelectedIndex]); };
            _searchPopup = new System.Windows.Controls.Primitives.Popup { PlacementTarget = searchBorder, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, Width = 610, Child = new Border { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), Child = _searchList } };
            var searchWrap = new Grid(); searchWrap.Children.Add(searchBorder); searchWrap.Children.Add(_searchPopup);
            body.Children.Add(searchWrap);

            // ── BLOK/DONA + MIQDOR + NARX ──────────
            var inputGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition());
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var toggleSp = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            toggleSp.Children.Add(new TextBlock { Text = "TURI", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 0, 0, 3) });
            var toggleRow = new StackPanel { Orientation = Orientation.Horizontal };
            _blokBtn = DialogKit.MakeButton("📦 Blok", DialogKit.Blue, DialogKit.BlueHover, Brushes.White, 76, 36, 12);
            _donaBtn = DialogKit.MakeButton("🔹 Dona", DialogKit.InputBg, DialogKit.InputBorder, DialogKit.TextPrimary, 76, 36, 12);
            _blokBtn.Click += (_, _) => ApplyMode(true);
            _donaBtn.Click += (_, _) => ApplyMode(false);
            toggleRow.Children.Add(_blokBtn); toggleRow.Children.Add(_donaBtn);
            toggleSp.Children.Add(toggleRow);
            Grid.SetColumn(toggleSp, 0); inputGrid.Children.Add(toggleSp);

            var qtySp = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            _qtyLabel = new TextBlock { Text = "BLOK SONI", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 0, 0, 3) };
            _qtyBox = new TextBox { Height = 36, FontSize = 13, Background = DialogKit.InputBg, Foreground = DialogKit.TextPrimary, BorderBrush = DialogKit.InputBorder, BorderThickness = new Thickness(1.5), VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 6, 0) };
            _qtyBox.TextChanged += (_, _) => RefreshPreview();
            qtySp.Children.Add(_qtyLabel); qtySp.Children.Add(_qtyBox);
            Grid.SetColumn(qtySp, 1); inputGrid.Children.Add(qtySp);

            var costSp = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            _costLabel = new TextBlock { Text = "1 BLOK NARXI (so'm)", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 0, 0, 3) };
            _costBox = new TextBox { Height = 36, FontSize = 13, Background = DialogKit.InputBg, Foreground = DialogKit.TextPrimary, BorderBrush = DialogKit.InputBorder, BorderThickness = new Thickness(1.5), VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 6, 0) };
            _costBox.TextChanged += (_, _) => RefreshPreview();
            costSp.Children.Add(_costLabel); costSp.Children.Add(_costBox);
            Grid.SetColumn(costSp, 2); inputGrid.Children.Add(costSp);

            var addSp = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var addBtn = DialogKit.MakeButton("➕", DialogKit.Blue, DialogKit.BlueHover, Brushes.White, 46, 36, 16);
            addBtn.Click += AddLine_Click; addSp.Children.Add(addBtn);
            Grid.SetColumn(addSp, 3); inputGrid.Children.Add(addSp);
            body.Children.Add(inputGrid);

            _linePreview = new TextBlock { Text = "", FontSize = 12, Foreground = DialogKit.TextSecond, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
            body.Children.Add(_linePreview);

            // ── QATORLAR ──────────
            _itemsPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 200, Content = _itemsPanel });
            _totalText = new TextBlock { Text = "Mahsulotlar jami: 0 so'm", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = DialogKit.GoldHover, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 2, 0) };
            body.Children.Add(_totalText);

            body.Children.Add(DialogKit.Divider());
            _firmPay = new FirmPaymentPanel(this);
            body.Children.Add(_firmPay.Root);

            body.Children.Add(DialogKit.Label("IZOH (ixtiyoriy)"));
            var nf = DialogKit.TextField(""); _noteBox = nf.box; body.Children.Add(nf.border);

            var row = DialogKit.ButtonRow(); row.Children.Add(DialogKit.CancelButton(this));
            var save = DialogKit.MakeButton("📥  Kirimni saqlash", DialogKit.Green, DialogKit.GreenHover, Brushes.White, 190, 46, 14);
            save.Click += Save_Click; row.Children.Add(save); body.Children.Add(row);

            Loaded += async (_, _) => await LoadDataAsync();
        }

        private void ApplyMode(bool isBlock)
        {
            _isBlockMode = isBlock;
            _blokBtn.Background = isBlock ? DialogKit.Blue : DialogKit.InputBg;
            _blokBtn.BorderBrush = isBlock ? DialogKit.BlueHover : DialogKit.InputBorder;
            _blokBtn.Foreground = isBlock ? Brushes.White : DialogKit.TextPrimary;
            _donaBtn.Background = !isBlock ? DialogKit.Blue : DialogKit.InputBg;
            _donaBtn.BorderBrush = !isBlock ? DialogKit.BlueHover : DialogKit.InputBorder;
            _donaBtn.Foreground = !isBlock ? Brushes.White : DialogKit.TextPrimary;
            _qtyLabel.Text = isBlock ? "BLOK SONI" : "DONA SONI";
            _costLabel.Text = isBlock ? "1 BLOK NARXI (so'm)" : "1 DONA NARXI (so'm)";
            RefreshPreview();
        }

        private void OnSearchChanged(string text)
        {
            if (_products.Count == 0) return;
            if (string.IsNullOrWhiteSpace(text)) { _searchPopup.IsOpen = false; return; }
            var filtered = _products.Where(p => p.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
            _searchList.ItemsSource = filtered.Select(p => $"{p.Name}  ({p.StockDisplay})").ToList();
            _searchList.Tag = filtered;
            _searchPopup.IsOpen = filtered.Count > 0;
        }

        private void PickProduct(ProductDto p)
        {
            _selectedProduct = p;
            _searchPopup.IsOpen = false;
            _searchBox.Text = "";
            _selectedDisplay.Text = $"\u2705 Tanlangan: {p.Name}   ({p.StockDisplay})";
            _selectedDisplay.Foreground = DialogKit.GreenHover;
            if (p.BuyPriceBlock > 0) _costBox.Text = ((long)Math.Round(p.BuyPriceBlock)).ToString();
            bool shouldBeBlock = p.QuantityInBlock > 1;
            if (_isBlockMode != shouldBeBlock) ApplyMode(shouldBeBlock);
            _qtyBox.Focus();
            RefreshPreview();
        }

        private void RefreshPreview()
        {
            if (_selectedProduct == null || !int.TryParse(_qtyBox.Text.Trim(), out int qty) || qty <= 0) { _linePreview.Text = ""; return; }
            var raw = (_costBox.Text ?? "").Replace(" ", "").Replace(",", "");
            if (!double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double cost) || cost <= 0) { _linePreview.Text = ""; return; }
            double total = qty * cost;
            int ppb = _isBlockMode && _selectedProduct.QuantityInBlock > 1 ? _selectedProduct.QuantityInBlock : 1;
            _linePreview.Text = ppb > 1
                ? $"📦 {qty} blok \u00d7 {ppb} dona = {qty * ppb} dona  \u2022  Jami: {total:N0} so'm"
                : $"\ud83d\udd39 {qty} dona  \u2022  Jami: {total:N0} so'm";
        }

        private async Task LoadDataAsync()
        {
            _products = await ApiClient.GetAsync<List<ProductDto>>("api/Products") ?? new();
            await _firmPay.LoadSuppliersAsync();
            if (_firmPay.SupplierCount == 0)
                MessageBox.Show("Hali firma yo'q. Pastdagi \uff0b tugma orqali yangi firma qo'shing.", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static double ParseNum(string? s) { var raw = (s ?? "").Replace(" ", "").Replace(",", ""); return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0; }

        private void AddLine_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedProduct == null) { MessageBox.Show("Avval mahsulot nomini yozing va ro'yxatdan tanlang!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            int qty = (int)Math.Round(ParseNum(_qtyBox.Text));
            if (qty <= 0) { MessageBox.Show("Miqdorni to'g'ri kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            double cost = ParseNum(_costBox.Text);
            if (cost <= 0) cost = _selectedProduct.BuyPriceBlock;
            bool isBlock = _isBlockMode && _selectedProduct.QuantityInBlock > 1;
            var existing = _lines.FirstOrDefault(l => l.Product.Id == _selectedProduct.Id && l.IsBlock == isBlock);
            if (existing != null) { existing.Quantity += qty; existing.UnitCost = cost; }
            else _lines.Add(new PurchaseLine { Product = _selectedProduct, Quantity = qty, UnitCost = cost, IsBlock = isBlock });
            _qtyBox.Text = ""; _costBox.Text = ""; _linePreview.Text = "";
            _selectedProduct = null; _selectedDisplay.Text = "Mahsulot tanlanmagan"; _selectedDisplay.Foreground = DialogKit.TextMuted;
            RenderLines();
        }

        private void RenderLines()
        {
            _itemsPanel.Children.Clear();
            foreach (var line in _lines.ToList())
            {
                var bd = new Border { Background = DialogKit.Dark0F, BorderBrush = DialogKit.Border2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 10, 8), Margin = new Thickness(0, 0, 0, 6) };
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = line.Product.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = DialogKit.TextPrimary });
                string qtyStr = line.IsBlock
                    ? $"\ud83d\udce6 {line.Quantity} blok ({line.Quantity * line.EffectivePPB} dona)  \u00d7  {line.UnitCost:N0} so'm/blok"
                    : $"\ud83d\udd39 {line.Quantity} dona  \u00d7  {line.UnitCost:N0} so'm/dona";
                left.Children.Add(new TextBlock { Text = qtyStr, FontSize = 11, Foreground = DialogKit.TextMuted, Margin = new Thickness(0, 2, 8, 0) });
                Grid.SetColumn(left, 0); g.Children.Add(left);
                var total = new TextBlock { Text = $"{line.LineTotal:N0} so'm", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = DialogKit.GoldHover, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                Grid.SetColumn(total, 1); g.Children.Add(total);
                var del = DialogKit.MakeButton("\ud83d\uddd1", DialogKit.RedDim, DialogKit.Red, Brushes.White, 34, 30, 13);
                del.VerticalAlignment = VerticalAlignment.Center;
                var captured = line; del.Click += (_, _) => { _lines.Remove(captured); RenderLines(); };
                Grid.SetColumn(del, 2); g.Children.Add(del);
                bd.Child = g; _itemsPanel.Children.Add(bd);
            }
            UpdateTotals();
        }

        private void UpdateTotals() { double total = _lines.Sum(l => l.LineTotal); _totalText.Text = $"Mahsulotlar jami: {total:N0} so'm"; _firmPay.SetTotal(total); }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!_firmPay.ValidateSupplier()) return;
            if (_lines.Count == 0) { MessageBox.Show("Kamida bitta mahsulot qo'shing!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var req = new
            {
                SupplierId = _firmPay.SupplierId,
                PaidSum = _firmPay.PaidSum,
                DueDate = _firmPay.DueDate,
                Note = _noteBox.Text.Trim(),
                Items = _lines.Select(l => new
                {
                    ProductId = l.Product.Id,
                    Quantity = l.Quantity,
                    UnitCost = l.UnitCost,
                    PiecesPerBlock = l.IsBlock ? (l.Product.QuantityInBlock > 0 ? l.Product.QuantityInBlock : 1) : 1,
                    UpdateBuyPrice = true
                }).ToList()
            };
            var (ok, _, bodyText) = await ApiClient.PostDetailedAsync("api/Purchases", req);
            if (ok) { DialogResult = true; Close(); }
            else { string msg = string.IsNullOrWhiteSpace(bodyText) ? "Kirimni saqlashda xatolik." : bodyText; MessageBox.Show(msg, "Xato", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
