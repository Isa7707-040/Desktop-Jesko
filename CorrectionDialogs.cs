using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════════
    //  MIJOZ / FIRMA TAHRIRLASH OYNALARI
    //  Maqsad: mijoz yoki firma kiritilgach, boshlang'ich (yoki joriy) qarz
    //  summasi XATO kiritilgan bo'lsa — uni to'g'rilash (tahrirlash) mumkin.
    //  Mavjud "qo'shish" oynalari (ClientDialog / SupplierDialog) o'zgartirilmagan;
    //  bu faqat tahrirlash uchun alohida, mustaqil oynalar. Server PUT endi
    //  DebtBalance ni ham (aniq yuborilsa) qabul qiladi.
    // ═════════════════════════════════════════════
    internal static class DebtEditKit
    {
        // "12 000" / "12000" kabi matnni songa aylantiradi.
        public static double ParseNum(string? s)
        {
            var raw = (s ?? "").Replace(" ", "").Replace(",", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        // Sonni minglik bo'shliqlar bilan ko'rsatadi: 12000 -> "12 000".
        public static string Format(double v)
            => ((long)Math.Round(v)).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
    }

    // ── MIJOZNI TAHRIRLASH ───────────────────────────────────
    public class ClientEditDialog : Window
    {
        private readonly ClientDto _existing;
        private readonly TextBox _name, _phone, _amount;
        private readonly DatePicker _due;
        private bool _formatting;

        public ClientEditDialog(ClientDto c)
        {
            _existing = c;

            var body = DialogKit.BuildShell(this, "✏️", "Mijozni tahrirlash", 460);

            body.Children.Add(DialogKit.Label("MIJOZ TO'LIQ ISMI"));
            var f1 = DialogKit.TextField(c.Name ?? "");
            _name = f1.box;
            _name.Focus();
            body.Children.Add(f1.border);

            body.Children.Add(DialogKit.Label("TELEFON RAQAMI (ixtiyoriy)"));
            var f2 = DialogKit.TextField(c.Phone ?? "");
            _phone = f2.box;
            body.Children.Add(f2.border);

            body.Children.Add(DialogKit.Divider());

            body.Children.Add(DialogKit.Label("MIJOZ QARZI (so'm) — xato bo'lsa to'g'rilang"));
            var fa = DialogKit.TextField(DebtEditKit.Format(c.DebtBalance), 44);
            _amount = fa.box;
            _amount.TextChanged += Amount_Changed;
            body.Children.Add(fa.border);

            body.Children.Add(DialogKit.Label("QARZNI ESLATISH SANASI (ixtiyoriy)"));
            _due = new DatePicker { Height = 44, FontSize = 14, SelectedDate = c.DebtDueDate };
            body.Children.Add(_due);

            body.Children.Add(new TextBlock
            {
                Text = "💡 Bu summa mijozning joriy qarzini bevosita o'rnatadi. "
                     + "Boshlang'ich summani xato kiritgan bo'lsangiz — shu yerda to'g'rilang.",
                FontSize = 11,
                Foreground = DialogKit.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 8, 0, 2)
            });

            var row = DialogKit.ButtonRow();
            row.Children.Add(DialogKit.CancelButton(this));
            var save = DialogKit.GoldButton("💾  Yangilash", 150, 44);
            save.Click += Save_Click;
            row.Children.Add(save);
            body.Children.Add(row);
        }

        private void Amount_Changed(object sender, TextChangedEventArgs e)
        {
            if (_formatting) return;
            _formatting = true;
            string digits = new string((_amount.Text ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length > 0 && double.TryParse(digits, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out double val))
            {
                string formatted = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
                if (formatted != _amount.Text)
                {
                    _amount.Text = formatted;
                    _amount.CaretIndex = formatted.Length;
                }
            }
            else if (digits.Length == 0 && (_amount.Text?.Length ?? 0) != 0)
            {
                _amount.Text = "";
            }
            _formatting = false;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
            { MessageBox.Show("Mijoz ismini kiriting!"); return; }

            double debt = DebtEditKit.ParseNum(_amount.Text);
            if (debt < 0) debt = 0;
            DateTime? due = debt > 0.5 ? _due.SelectedDate : null;

            var data = new
            {
                Name = _name.Text.Trim(),
                Phone = _phone.Text.Trim(),
                DebtBalance = debt,
                DebtDueDate = due
            };

            bool ok = await ApiClient.PutAsync<object>($"api/Clients/{_existing.Id}", data) != null;
            if (ok) { DialogResult = true; Close(); }
            else MessageBox.Show("Xatolik!", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ── FIRMANI TAHRIRLASH ───────────────────────────────────
    public class SupplierEditDialog : Window
    {
        private readonly SupplierDto _existing;
        private readonly TextBox _name, _phone, _note, _amount;
        private readonly DatePicker _due;
        private bool _formatting;

        public SupplierEditDialog(SupplierDto s)
        {
            _existing = s;

            var body = DialogKit.BuildShell(this, "✏️", "Firmani tahrirlash", 460);

            body.Children.Add(DialogKit.Label("FIRMA NOMI"));
            var f1 = DialogKit.TextField(s.Name ?? "");
            _name = f1.box;
            _name.Focus();
            body.Children.Add(f1.border);

            body.Children.Add(DialogKit.Label("TELEFON RAQAMI (ixtiyoriy)"));
            var f2 = DialogKit.TextField(s.Phone ?? "");
            _phone = f2.box;
            body.Children.Add(f2.border);

            body.Children.Add(DialogKit.Label("IZOH (ixtiyoriy)"));
            var f3 = DialogKit.TextField(s.Note ?? "");
            _note = f3.box;
            body.Children.Add(f3.border);

            body.Children.Add(DialogKit.Divider());

            body.Children.Add(DialogKit.Label("BIZNING QARZ (so'm) — xato bo'lsa to'g'rilang"));
            var fa = DialogKit.TextField(DebtEditKit.Format(s.DebtBalance), 44);
            _amount = fa.box;
            _amount.TextChanged += Amount_Changed;
            body.Children.Add(fa.border);

            body.Children.Add(DialogKit.Label("QARZNI ESLATISH SANASI (ixtiyoriy)"));
            _due = new DatePicker { Height = 44, FontSize = 14, SelectedDate = s.DebtDueDate };
            body.Children.Add(_due);

            body.Children.Add(new TextBlock
            {
                Text = "💡 Bu summa firmaga bo'lgan qarzimizni bevosita o'rnatadi. "
                     + "Boshlang'ich summani xato kiritgan bo'lsangiz — shu yerda to'g'rilang.",
                FontSize = 11,
                Foreground = DialogKit.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 8, 0, 2)
            });

            var row = DialogKit.ButtonRow();
            row.Children.Add(DialogKit.CancelButton(this));
            var save = DialogKit.GoldButton("💾  Yangilash", 150, 44);
            save.Click += Save_Click;
            row.Children.Add(save);
            body.Children.Add(row);
        }

        private void Amount_Changed(object sender, TextChangedEventArgs e)
        {
            if (_formatting) return;
            _formatting = true;
            string digits = new string((_amount.Text ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length > 0 && double.TryParse(digits, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out double val))
            {
                string formatted = val.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
                if (formatted != _amount.Text)
                {
                    _amount.Text = formatted;
                    _amount.CaretIndex = formatted.Length;
                }
            }
            else if (digits.Length == 0 && (_amount.Text?.Length ?? 0) != 0)
            {
                _amount.Text = "";
            }
            _formatting = false;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
            { MessageBox.Show("Firma nomini kiriting!"); return; }

            double debt = DebtEditKit.ParseNum(_amount.Text);
            if (debt < 0) debt = 0;
            DateTime? due = debt > 0.5 ? _due.SelectedDate : null;

            var data = new
            {
                Name = _name.Text.Trim(),
                Phone = _phone.Text.Trim(),
                Note = _note.Text.Trim(),
                DebtBalance = debt,
                DebtDueDate = due
            };

            bool ok = await ApiClient.PutAsync<object>($"api/Suppliers/{_existing.Id}", data) != null;
            if (ok) { DialogResult = true; Close(); }
            else MessageBox.Show("Xatolik!", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
