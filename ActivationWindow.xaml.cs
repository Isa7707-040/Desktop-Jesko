using System;
using System.Windows;

namespace StoreSystem.Desktop
{
    public partial class ActivationWindow : Window
    {
        public ActivationWindow()
        {
            InitializeComponent();
            try { ThemeManager.ApplyToWindow(this); } catch { }
            TxtMachineId.Text = LicenseManager.GetMachineId();
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            var s = LicenseManager.GetStatus();
            switch (s.Status)
            {
                case LicenseStatus.Active:
                    TxtStatus.Text = $"✅ Faol. Muddat: {s.Expiry:dd.MM.yyyy} ({s.DaysLeft} kun qoldi).";
                    break;
                case LicenseStatus.Expired:
                    TxtStatus.Text = "⛔ Litsenziya muddati tugagan. Yangi kod kiriting.";
                    break;
                case LicenseStatus.Tampered:
                    TxtStatus.Text = "⚠ Tizim soati o'zgartirilgani aniqlandi. Kompyuter sanasini to'g'rilab, ilovani qayta oching.";
                    break;
                case LicenseStatus.WrongMachine:
                    TxtStatus.Text = "⛔ Saqlangan kod bu qurilmaga mos emas. Yangi kod kiriting.";
                    break;
                default:
                    TxtStatus.Text = "🔑 Ilova hali faollashtirilmagan. Quyidagi Qurilma ID ni administratorga yuboring.";
                    break;
            }

            if (!LicenseKeys.IsConfigured)
                TxtMsg.Text = "⚠ Diqqat (ishlab chiquvchi uchun): ochiq kalit o'rnatilmagan. LicenseKeys.cs ichiga Generatordagi ochiq kalitni qo'ying va ilovani qayta yig'ing.";
        }

        private void BtnCopyId_Click(object sender, RoutedEventArgs e)
        {
            try { Clipboard.SetText(TxtMachineId.Text); BtnCopyId.Content = "✅ Olindi"; }
            catch { }
        }

        private void BtnActivate_Click(object sender, RoutedEventArgs e)
        {
            var (ok, msg, _) = LicenseManager.Activate(TxtCode.Text ?? "");
            TxtMsg.Text = msg;

            if (ok)
            {
                MessageBox.Show(msg, "JESKO — Litsenziya", MessageBoxButton.OK, MessageBoxImage.Information);
                try { DialogResult = true; } catch { }
                Close();
            }
            else
            {
                // Muvaffaqiyatsiz bo'lsa, mijoz xabarni KO'RSIN — jimgina o'tib ketmasin.
                MessageBox.Show(msg, "JESKO — Litsenziya faollashmadi", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            try { DialogResult = false; } catch { }
            Close();
        }
    }
}
