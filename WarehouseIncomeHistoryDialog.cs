using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═══════════════════════════════════════════
    //  OMBOR: bitta mahsulotning TO'LIQ kirim tarixi.
    //  Har bir kirim: qaysi firma, nechta blok/dona, birlik narxi, summa, sana.
    //  Manba: GET api/Warehouse/product/{id}/income-history  (faqat o'qiydi).
    // ═══════════════════════════════════════════
    public class WarehouseIncomeHistoryDialog : Window
    {
        private readonly int _productId;
        private readonly string _productName;
        private readonly DataGrid _grid = new();
        private readonly TextBlock _subtitle = new();
        private List<IncomeHistoryEntryDto> _entries = new();

        private static Brush B(string hex) =>
            (Brush)(new BrushConverter().ConvertFromString(hex) ?? Brushes.Gray);

        public WarehouseIncomeHistoryDialog(int productId, string productName)
        {
            _productId = productId;
            _productName = productName ?? "";
            Title = "Kirim tarixi";
            Width = 940;
            Height = 640;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.SingleBorderWindow;
            Background = B("#0B1220");
            Build();
            Loaded += async (_, __) => await LoadAsync();
        }

        private void Build()
        {
            var root = new Grid { Margin = new Thickness(20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var title = new TextBlock
            {
                Text = "\U0001F4E6 " + _productName,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = B("#E5EDF7")
            };
            Grid.SetRow(title, 0);
            root.Children.Add(title);

            _subtitle.FontSize = 13;
            _subtitle.Foreground = B("#94A3B8");
            _subtitle.Margin = new Thickness(0, 4, 0, 14);
            _subtitle.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(_subtitle, 1);
            root.Children.Add(_subtitle);

            _grid.AutoGenerateColumns = false;
            _grid.IsReadOnly = true;
            _grid.CanUserAddRows = false;
            _grid.HeadersVisibility = DataGridHeadersVisibility.Column;
            _grid.Background = B("#0F182C");
            _grid.Foreground = B("#E5EDF7");
            _grid.BorderBrush = B("#1F2A44");
            _grid.BorderThickness = new Thickness(1);
            _grid.RowBackground = B("#131D33");
            _grid.AlternatingRowBackground = B("#0F182C");
            _grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
            _grid.HorizontalGridLinesBrush = B("#1F2A44");
            _grid.FontSize = 13;

            _grid.Columns.Add(Col("Sana", "DateDisplay", 1.4));
            _grid.Columns.Add(Col("Manba", "Source", 0.8));
            _grid.Columns.Add(Col("Firma", "SupplierDisplay", 1.6));
            _grid.Columns.Add(Col("Bloklar", "BlocksDisplay", 0.8));
            _grid.Columns.Add(Col("Dona", "PiecesDisplay", 0.8));
            _grid.Columns.Add(Col("Narx", "UnitCostDisplay", 1.0));
            _grid.Columns.Add(Col("Summa", "SumDisplay", 1.1));
            _grid.Columns.Add(Col("Izoh", "Note", 1.6));

            Grid.SetRow(_grid, 2);
            root.Children.Add(_grid);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var excel = new Button
            {
                Content = "\u2B07  Excelga yuklash",
                Padding = new Thickness(18, 8, 18, 8),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = B("#CA9A3F"),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            excel.Click += (_, __) => ExportExcel();

            var close = new Button
            {
                Content = "Yopish",
                Padding = new Thickness(18, 8, 18, 8),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = B("#1F2A44"),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            close.Click += (_, __) => Close();

            buttons.Children.Add(excel);
            buttons.Children.Add(close);
            Grid.SetRow(buttons, 3);
            root.Children.Add(buttons);

            Content = root;
        }

        private static DataGridTextColumn Col(string header, string path, double star) => new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path),
            Width = new DataGridLength(star, DataGridLengthUnitType.Star)
        };

        private async Task LoadAsync()
        {
            try
            {
                var data = await ApiClient.GetAsync<IncomeHistoryDto>(
                    $"api/Warehouse/product/{_productId}/income-history");
                _entries = data?.Entries ?? new();
                _grid.ItemsSource = _entries;

                if (_entries.Count == 0)
                {
                    _subtitle.Text = "Bu mahsulotga hali kirim (prixod) qilinmagan.";
                    return;
                }

                int totalPieces = _entries.Sum(e => e.Pieces);
                double totalSum = _entries.Where(e => e.Sum.HasValue).Sum(e => e.Sum!.Value);
                int remaining = data?.Remaining ?? 0;
                _subtitle.Text =
                    $"Hozirgi qoldiq: {remaining} dona   \u2022   Kirimlar: {_entries.Count} ta   \u2022   " +
                    $"Jami kelgan: {totalPieces:N0} dona   \u2022   Jami summa: {totalSum:N0} so'm";
            }
            catch (Exception ex)
            {
                _subtitle.Text = "Yuklashda xato: " + ex.Message;
            }
        }

        private void ExportExcel()
        {
            try
            {
                var headers = new List<string>
                { "Sana", "Manba", "Firma", "Bloklar", "Dona", "Narx (birlik)", "Summa (so'm)", "Izoh" };
                var rows = _entries.Select(e => (IList<object?>)new List<object?>
                {
                    e.DateDisplay, e.Source, e.SupplierDisplay, e.BlocksDisplay, e.Pieces,
                    e.UnitCost, e.Sum, e.Note
                });
                ExcelExport.Export(this, $"Kirim_tarixi_{_productName}", "Kirim tarixi", headers, rows);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excelga saqlashda xato: " + ex.Message, "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
