using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace StoreSystem.Desktop
{
    public partial class OnlineCustomersDialog : Window
    {
        private List<OnlineCustomerDto> _allCustomers = new();

        public OnlineCustomersDialog()
        {
            InitializeComponent();
            ThemeManager.ApplyToWindow(this);
            Loaded += async (_, _) => await LoadCustomersAsync();
        }

        // ════════════════════════════════════════════════════
        //  LOAD & REFRESH
        // ════════════════════════════════════════════════════
        private async Task LoadCustomersAsync()
        {
            _allCustomers = await ApiClient.GetAsync<List<OnlineCustomerDto>>("api/OnlineCustomers?includeInactive=true") ?? new();
            DgCustomers.ItemsSource = new ObservableCollection<OnlineCustomerDto>(_allCustomers);
        }

        private void TxtSearch_Changed(object sender, TextChangedEventArgs e)
        {
            var q = TxtSearch.Text.ToLower();
            DgCustomers.ItemsSource = _allCustomers.Where(c => 
                c.Name.ToLower().Contains(q) || c.PhoneNumber.Contains(q)).ToList();
        }

        // ════════════════════════════════════════════════════
        //  ADD NEW CUSTOMER
        // ════════════════════════════════════════════════════
        private void BtnAddCustomer_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AddOnlineCustomerDialog { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                LoadCustomersAsync();
            }
        }

        // ════════════════════════════════════════════════════
        //  EDIT CUSTOMER
        // ════════════════════════════════════════════════════
        private void BtnEditCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not OnlineCustomerDto c) return;
            var dlg = new EditOnlineCustomerDialog(c) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                LoadCustomersAsync();
            }
        }

        // ════════════════════════════════════════════════════
        //  DELETE CUSTOMER
        // ════════════════════════════════════════════════════
        private async void BtnDeleteCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not OnlineCustomerDto c) return;
            if (MessageBox.Show($"'{c.Name}' o'chirilsinmi?", "Tasdiqlash",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            await ApiClient.DeleteAsync($"api/OnlineCustomers/{c.Id}");
            await LoadCustomersAsync();
        }

        // ════════════════════════════════════════════════════
        //  CLOSE
        // ════════════════════════════════════════════════════
        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }

    // ════════════════════════════════════════════════════
    //  DATA TRANSFER OBJECT (DTO)
    // ════════════════════════════════════════════════════
    public class OnlineCustomerDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        public string StatusDisplay => IsActive ? "✅ Faol" : "❌ Faol emas";
        public string CreatedDisplay => CreatedAt.ToString("dd.MM.yyyy HH:mm");
    }

    // ════════════════════════════════════════════════════
    //  ADD NEW CUSTOMER DIALOG
    // ════════════════════════════════════════════════════
    public partial class AddOnlineCustomerDialog : Window
    {
        public AddOnlineCustomerDialog()
        {
            InitializeComponent();
            ThemeManager.ApplyToWindow(this);
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                MessageBox.Show("Ism kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtPhone.Text))
            {
                MessageBox.Show("Telefon raqam kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtPassword.Text))
            {
                MessageBox.Show("Parol kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var req = new { Name = TxtName.Text.Trim(), PhoneNumber = TxtPhone.Text.Trim(), Password = TxtPassword.Text };
            var result = await ApiClient.PostAsync<OnlineCustomerDto>("api/OnlineCustomers", req);
            
            if (result != null)
            {
                MessageBox.Show("✅ Mijoz qo'shildi!", "Tayyor", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("❌ Xato yuz berdi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // ════════════════════════════════════════════════════
    //  EDIT CUSTOMER DIALOG
    // ════════════════════════════════════════════════════
    public partial class EditOnlineCustomerDialog : Window
    {
        private readonly OnlineCustomerDto _customer;

        public EditOnlineCustomerDialog(OnlineCustomerDto customer)
        {
            InitializeComponent();
            ThemeManager.ApplyToWindow(this);
            _customer = customer;
            
            TxtName.Text = customer.Name;
            TxtPhone.Text = customer.PhoneNumber;
            ChkActive.IsChecked = customer.IsActive;
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                MessageBox.Show("Ism kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtPhone.Text))
            {
                MessageBox.Show("Telefon raqam kiriting!", "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var req = new 
            { 
                Name = TxtName.Text.Trim(), 
                PhoneNumber = TxtPhone.Text.Trim(), 
                Password = string.IsNullOrWhiteSpace(TxtPassword.Text) ? null : TxtPassword.Text,
                IsActive = ChkActive.IsChecked ?? true
            };
            
            var result = await ApiClient.PutAsync<OnlineCustomerDto>($"api/OnlineCustomers/{_customer.Id}", req);
            
            if (result != null)
            {
                MessageBox.Show("✅ Mijoz yangilandi!", "Tayyor", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("❌ Xato yuz berdi.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
