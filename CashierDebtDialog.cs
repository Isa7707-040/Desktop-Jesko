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
    // Kassir uchun: mijozni topib, eski qarziga to'lov yozish oynasi.
    // Mahsulot sotmasdan, faqat qarz to'lovini qabul qiladi. To'lov server'ga
    // CashierId va Source="Kassa" bilan yuboriladi -> "Mening sotuvlarim" va
    // kunlik kassa hisobida ko'rinadi.
    public class CashierDebtDialog : Window
    {
        private readonly UserDto _cashier;
        private List<ClientDto> _allClients = new();
        private ClientDto? _selected;
        private string _paymentType = "Cash";

        private TextBox _txtSearch = null!;
        private ListBox _lst = null!;
        private Border _selCard = null!;
        private TextBlock _txtSelName = null!;
        private TextBlock _txtSelDebt = null!;
        private TextBox _txtAmount = null!;
        private Button _btnCash = null!;
        private Button _btnCard = null!;
        private TextBox _txtNote = null!;
        private Button _btnSave = null!;
        private TextBlock _txtMsg = null!;

        public bool Saved { get; private set; }

        private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20));
        private static readonly Brush CardBg = new SolidColorBrush(Color.FromRgb(0x13, 0x1D, 0x33));
        private static readonly Brush InputBg = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
        private static readonly Brush BorderC = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
        private static readonly Brush TextP = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
        private static readonly Brush TextS = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        private static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
        private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
        private static readonly Brush Red = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
        private static readonly Brush Gold = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));

        public CashierDebtDialog(UserDto cashier)
        {
            _cashier = cashier;
            Title = "Qarz qabul qilish";
            Width = 560; Height = 700;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Bg;
            BuildUI();
            _ = LoadClientsAsync();
        }

        private void BuildUI()
        {
            var root = new Grid { Margin = new Thickness(22) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            header.Children.Add(new TextBlock { Text = "💰 Qarz qabul qilish", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Gold });
            header.Children.Add(new TextBlock { Text = "Mijozni toping va eski qarziga to'lov yozing.", FontSize = 12, Foreground = TextS, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetRow(header, 0); root.Children.Add(header);

            var searchWrap = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            searchWrap.Children.Add(new TextBlock { Text = "MIJOZNI QIDIRISH (ism yoki telefon)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextS, Margin = new Thickness(0, 0, 0, 6) });
            _txtSearch = new TextBox { Height = 44, FontSize = 14, Background = InputBg, Foreground = TextP, BorderBrush = BorderC, BorderThickness = new Thickness(1.5), Padding = new Thickness(12, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = Gold };
            _txtSearch.TextChanged += (_, _) => ApplyFilter();
            searchWrap.Children.Add(_txtSearch);
            Grid.SetRow(searchWrap, 1); root.Children.Add(searchWrap);

            _lst = new ListBox { Background = CardBg, BorderBrush = BorderC, BorderThickness = new Thickness(1), Foreground = TextP, FontSize = 14, Margin = new Thickness(0, 0, 0, 12) };
            _lst.SelectionChanged += Lst_SelectionChanged;
            Grid.SetRow(_lst, 2); root.Children.Add(_lst);

            var mid = new StackPanel();

            _selCard = new Border { Background = CardBg, BorderBrush = BorderC, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
            var selSp = new StackPanel();
            _txtSelName = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = TextP };
            _txtSelDebt = new TextBlock { FontSize = 13, Foreground = Red, Margin = new Thickness(0, 4, 0, 0) };
            selSp.Children.Add(_txtSelName); selSp.Children.Add(_txtSelDebt);
            _selCard.Child = selSp;
            mid.Children.Add(_selCard);

            mid.Children.Add(new TextBlock { Text = "TO'LOV SUMMASI", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextS, Margin = new Thickness(0, 0, 0, 6) });
            _txtAmount = new TextBox { Height = 48, FontSize = 20, FontWeight = FontWeights.Bold, Background = InputBg, Foreground = TextP, BorderBrush = BorderC, BorderThickness = new Thickness(1.5), Padding = new Thickness(12, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = Gold, Margin = new Thickness(0, 0, 0, 12) };
            _txtAmount.TextChanged += (_, _) => FormatAmount();
            mid.Children.Add(_txtAmount);

            var payRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            payRow.ColumnDefinitions.Add(new ColumnDefinition());
            payRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            payRow.ColumnDefinitions.Add(new ColumnDefinition());
            _btnCash = MakeToggle("💵  Naqd", true);
            _btnCash.Click += (_, _) => SetPaymentType("Cash");
            _btnCard = MakeToggle("💳  Plastik", false);
            _btnCard.Click += (_, _) => SetPaymentType("Card");
            Grid.SetColumn(_btnCash, 0); Grid.SetColumn(_btnCard, 2);
            payRow.Children.Add(_btnCash); payRow.Children.Add(_btnCard);
            mid.Children.Add(payRow);

            mid.Children.Add(new TextBlock { Text = "IZOH (ixtiyoriy)", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = TextS, Margin = new Thickness(0, 0, 0, 6) });
            _txtNote = new TextBox { Height = 38, FontSize = 13, Background = InputBg, Foreground = TextP, BorderBrush = BorderC, BorderThickness = new Thickness(1.5), Padding = new Thickness(12, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = Gold };
            mid.Children.Add(_txtNote);

            _txtMsg = new TextBlock { FontSize = 12, Foreground = Gold, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
            mid.Children.Add(_txtMsg);

            Grid.SetRow(mid, 3); root.Children.Add(mid);

            var btnRow = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition());
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var btnClose = new Button { Content = "Yopish", Width = 120, Height = 46, Cursor = Cursors.Hand, Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            btnClose.Click += (_, _) => Close();
            _btnSave = new Button { Content = "✅  Saqlash", Width = 200, Height = 46, Cursor = Cursors.Hand, Background = Green, Foreground = Brushes.White, BorderThickness = new Thickness(0), FontWeight = FontWeights.Bold, FontSize = 15, IsEnabled = false };
            _btnSave.Click += BtnSave_Click;
            Grid.SetColumn(btnClose, 0); Grid.SetColumn(_btnSave, 2);
            btnRow.Children.Add(btnClose); btnRow.Children.Add(_btnSave);
            Grid.SetRow(btnRow, 4); root.Children.Add(btnRow);

            Content = root;
        }

        private Button MakeToggle(string text, bool on)
        {
            return new Button
            {
                Content = text,
                Height = 46,
                Cursor = Cursors.Hand,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Background = on ? new SolidColorBrush(Color.FromRgb(0x0D, 0x2A, 0x1A)) : InputBg,
                Foreground = TextP,
                BorderBrush = on ? Green : BorderC,
                BorderThickness = new Thickness(2)
            };
        }

        private void SetPaymentType(string type)
        {
            _paymentType = type;
            bool cash = type == "Cash";
            _btnCash.Background = cash ? new SolidColorBrush(Color.FromRgb(0x0D, 0x2A, 0x1A)) : InputBg;
            _btnCash.BorderBrush = cash ? Green : BorderC;
            _btnCard.Background = !cash ? new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x2A)) : InputBg;
            _btnCard.BorderBrush = !cash ? Blue : BorderC;
        }

        private async Task LoadClientsAsync()
        {
            var list = await ApiClient.GetAsync<List<ClientDto>>("api/Clients") ?? new List<ClientDto>();
            _allClients = list.OrderByDescending(c => c.DebtBalance).ThenBy(c => c.Name).ToList();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string q = (_txtSearch.Text ?? "").Trim().ToLowerInvariant();
            var items = _allClients
                .Where(c => string.IsNullOrEmpty(q)
                            || (c.Name ?? "").ToLowerInvariant().Contains(q)
                            || (c.Phone ?? "").ToLowerInvariant().Contains(q))
                .Take(200)
                .Select(c => new ClientRow(c))
                .ToList();
            _lst.ItemsSource = items;
        }

        private void Lst_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_lst.SelectedItem is ClientRow row)
            {
                _selected = row.Client;
                _txtSelName.Text = "👤 " + _selected.Name +
                    (string.IsNullOrWhiteSpace(_selected.Phone) ? "" : "  •  " + _selected.Phone);
                if (_selected.DebtBalance > 0.5)
                {
                    _txtSelDebt.Text = $"Joriy qarz: {_selected.DebtBalance:N0} so'm";
                    _txtSelDebt.Foreground = Red;
                }
                else
                {
                    _txtSelDebt.Text = "Bu mijozda qarz yo'q";
                    _txtSelDebt.Foreground = Green;
                }
                _selCard.Visibility = Visibility.Visible;
                UpdateSaveState();
            }
        }

        private void FormatAmount()
        {
            string raw = _txtAmount.Text ?? "";
            string digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length == 0)
            {
                if (raw.Length != 0) _txtAmount.Text = "";
                UpdateSaveState();
                return;
            }
            if (!double.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out double val))
                return;
            string f = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
            if (f != raw)
            {
                int caret = _txtAmount.CaretIndex;
                int dbc = raw.Take(Math.Min(caret, raw.Length)).Count(char.IsDigit);
                _txtAmount.Text = f;
                int nc = 0, seen = 0;
                while (nc < f.Length && seen < dbc) { if (char.IsDigit(f[nc])) seen++; nc++; }
                _txtAmount.CaretIndex = nc;
            }
            UpdateSaveState();
        }

        private double Amount()
        {
            var raw = (_txtAmount.Text ?? "").Replace(" ", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        private void UpdateSaveState()
        {
            _btnSave.IsEnabled = _selected != null && _selected.DebtBalance > 0.5 && Amount() > 0;
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (_selected == null) return;
            double amount = Amount();
            if (amount <= 0) { Msg("To'lov summasini kiriting.", Red); return; }
            if (_selected.DebtBalance <= 0.5) { Msg("Bu mijozda qarz yo'q.", Red); return; }

            _btnSave.IsEnabled = false;
            _btnSave.Content = "⏳  Saqlanmoqda...";
            try
            {
                var (ok, status, body) = await ApiClient.PostDetailedAsync(
                    $"api/Clients/{_selected.Id}/payments",
                    new
                    {
                        Amount = amount,
                        CashierId = _cashier.Id,
                        PaymentType = _paymentType,
                        Source = "Kassa",
                        Note = string.IsNullOrWhiteSpace(_txtNote.Text) ? null : _txtNote.Text.Trim()
                    });

                if (ok)
                {
                    Saved = true;
                    double applied = Math.Min(amount, _selected.DebtBalance);
                    double remaining = Math.Max(0, _selected.DebtBalance - applied);
                    Msg($"✅ Saqlandi! {applied:N0} so'm qabul qilindi. Qolgan qarz: {remaining:N0} so'm.", Green);
                    _txtAmount.Text = "";
                    _txtNote.Text = "";
                    await LoadClientsAsync();
                    _selCard.Visibility = Visibility.Collapsed;
                    _selected = null;
                }
                else
                {
                    string m = status == 404
                        ? "Server bu amalni qo'llab-quvvatlamayapti (eski versiya)."
                        : string.IsNullOrWhiteSpace(body) ? "Saqlashda xatolik." : body;
                    Msg("❌ " + m, Red);
                }
            }
            catch (Exception ex)
            {
                Msg("❌ Server xatosi: " + ex.Message, Red);
            }
            finally
            {
                _btnSave.Content = "✅  Saqlash";
                UpdateSaveState();
            }
        }

        private void Msg(string text, Brush color)
        {
            _txtMsg.Text = text;
            _txtMsg.Foreground = color;
        }

        private class ClientRow
        {
            public ClientDto Client { get; }
            public ClientRow(ClientDto c) { Client = c; }
            public override string ToString() =>
                Client.DebtBalance > 0.5
                    ? $"{Client.Name}   -   {Client.DebtBalance:N0} so'm"
                    : $"{Client.Name}   -   qarzsiz";
        }
    }
}
