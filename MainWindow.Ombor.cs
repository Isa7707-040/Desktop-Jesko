using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════════════════════
    //  OMBOR (Warehouse) bo'limi. BUTUNLAY QO'SHIMCHA — mavjud navigatsiya
    //  (ShowPanel / SetActiveNav / BtnNav_Click) kodiga TEGILMAYDI. Hamma narsa
    //  shu yerda dasturiy tarzda quriladi. InitOmbor() MainWindow.Extras.cs
    //  ichidagi InitExtras() dan bir marta chaqiriladi (oyna Loaded bo'lganda).
    //
    //  Ombor faqat O'QIYDI (read-only hisobot) — hech qanday sonni o'zgartirmaydi,
    //  shu sabab mavjud savdo/kirim jarayonlarini buza olmaydi.
    // ═════════════════════════════════════════════════════════
    public partial class MainWindow
    {
        private bool _omborInit;
        private bool _omborReady;

        private Button? _btnNavWarehouse;
        private StackPanel? _panelWarehouse;
        private DataGrid? _dgWarehouse;
        private TextBox? _txtWarehouseSearch;

        private TextBlock? _whTotal, _whOut, _whLow, _whIn;
        private TextBlock? _whStatSummary;
        private StackPanel? _hostTop, _hostLeast, _hostUp, _hostDown;
        private ComboBox? _cbYear, _cbMonth;
        private int[] _whYears = Array.Empty<int>();

        private readonly List<Button> _whFilterButtons = new();
        private string _whFilter = "all";
        private List<WarehouseRowDto> _allWarehouse = new();

        private static readonly string[] _uzMonths =
        {
            "Yanvar", "Fevral", "Mart", "Aprel", "May", "Iyun",
            "Iyul", "Avgust", "Sentabr", "Oktabr", "Noyabr", "Dekabr"
        };

        // ───── KIRISH NUQTASI ─────
        internal void InitOmbor()
        {
            if (_omborInit) return;
            _omborInit = true;

            // 1) Nav tugmasi — "Mahsulotlar" tugmasidan keyin qo'yamiz
            if (BtnNavProducts?.Parent is StackPanel navPanel)
            {
                _btnNavWarehouse = new Button
                {
                    Content = "\U0001F3EC   Ombor",
                    Tag = "Warehouse",
                    Margin = new Thickness(0, 3, 0, 3)
                };
                _btnNavWarehouse.Style = TryFindResource("NavButton") as Style;
                _btnNavWarehouse.Click += (_, __) => ShowWarehouse();

                int idx = navPanel.Children.IndexOf(BtnNavProducts);
                if (idx < 0) navPanel.Children.Add(_btnNavWarehouse);
                else navPanel.Children.Insert(idx + 1, _btnNavWarehouse);
            }

            // 2) Panelni yaratamiz va panellar joylashgan Grid ichiga qo'shamiz
            if (PanelProducts?.Parent is Grid contentGrid)
            {
                _panelWarehouse = BuildWarehousePanel();
                _panelWarehouse.Visibility = Visibility.Collapsed;
                contentGrid.Children.Add(_panelWarehouse);
            }

            // 3) Boshqa nav tugmalar bosilganda Ombor panelini yashiramiz
            foreach (var b in NativeNavButtons())
                if (b != null) b.Click += NativeNav_HideWarehouse;

            _omborReady = true;
        }

        private Button[] NativeNavButtons() => new[]
        {
            BtnNavDashboard, BtnNavProducts, BtnNavClients,
            BtnNavOrders, BtnNavUsers, BtnNavPurchases, BtnNavSuppliers
        };

        private void NativeNav_HideWarehouse(object sender, RoutedEventArgs e)
        {
            if (_panelWarehouse != null) _panelWarehouse.Visibility = Visibility.Collapsed;
            SetWhNavActive(false);
        }

        private void SetWhNavActive(bool active)
        {
            if (_btnNavWarehouse == null) return;
            _btnNavWarehouse.Style = TryFindResource(active ? "NavButtonActive" : "NavButton") as Style;
        }

        private void ShowWarehouse()
        {
            // Mavjud panellarni yashiramiz (native navigatsiya bilan bir xil ro'yxat)
            PanelDashboard.Visibility = Visibility.Collapsed;
            PanelProducts.Visibility = Visibility.Collapsed;
            PanelClients.Visibility = Visibility.Collapsed;
            PanelOrders.Visibility = Visibility.Collapsed;
            PanelUsers.Visibility = Visibility.Collapsed;
            PanelPurchases.Visibility = Visibility.Collapsed;
            PanelSuppliers.Visibility = Visibility.Collapsed;

            if (_panelWarehouse != null) _panelWarehouse.Visibility = Visibility.Visible;
            TxtPageTitle.Text = "\U0001F3EC Ombor";

            foreach (var b in NativeNavButtons())
                if (b != null) b.Style = TryFindResource("NavButton") as Style;
            SetWhNavActive(true);

            LoadWarehouse();
            LoadMonthlyStats();
        }

        // ═════ PANEL QURISH ═════
        private StackPanel BuildWarehousePanel()
        {
            var root = new StackPanel();
            root.Style = TryFindResource("PagePanel") as Style;

            root.Children.Add(BuildStatsCard());     // yuqori: oylik statistika
            root.Children.Add(BuildStatusChips());   // jami / tugagan / kam / mavjud
            root.Children.Add(BuildToolbar());       // qidiruv + filtr + excel

            _dgWarehouse = BuildWarehouseGrid();      // asosiy jadval
            root.Children.Add(_dgWarehouse);

            return root;
        }

        // ── Oylik statistika kartasi ──
        private Border BuildStatsCard()
        {
            var outer = new StackPanel();

            var header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            header.Children.Add(new TextBlock
            {
                Text = "\U0001F4CA Oylik statistika",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Res("TextPrimaryBrush", "#E5EDF7"),
                VerticalAlignment = VerticalAlignment.Center
            });

            var pickers = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            _cbMonth = new ComboBox { Width = 130, Margin = new Thickness(0, 0, 8, 0) };
            for (int i = 0; i < 12; i++) _cbMonth.Items.Add(_uzMonths[i]);
            _cbMonth.SelectedIndex = DateTime.Today.Month - 1;
            _cbMonth.SelectionChanged += (_, __) => { if (_omborReady) LoadMonthlyStats(); };

            _cbYear = new ComboBox { Width = 90, Margin = new Thickness(0, 0, 8, 0) };
            int curYear = DateTime.Today.Year;
            _whYears = new[] { curYear - 3, curYear - 2, curYear - 1, curYear };
            foreach (var y in _whYears) _cbYear.Items.Add(y.ToString());
            _cbYear.SelectedIndex = _whYears.Length - 1;
            _cbYear.SelectionChanged += (_, __) => { if (_omborReady) LoadMonthlyStats(); };

            var refresh = new Button
            {
                Content = "\u21BB Yangilash",
                Cursor = System.Windows.Input.Cursors.Hand,
                Padding = new Thickness(12, 4, 12, 4)
            };
            refresh.Style = TryFindResource("GhostButton") as Style;
            refresh.Click += (_, __) => LoadMonthlyStats();

            pickers.Children.Add(_cbMonth);
            pickers.Children.Add(_cbYear);
            pickers.Children.Add(refresh);
            Grid.SetColumn(pickers, 1);
            header.Children.Add(pickers);

            outer.Children.Add(header);

            _whStatSummary = new TextBlock
            {
                Text = "",
                FontSize = 12,
                Foreground = Res("TextSecondaryBrush", "#94A3B8"),
                Margin = new Thickness(0, 0, 0, 12),
                TextWrapping = TextWrapping.Wrap
            };
            outer.Children.Add(_whStatSummary);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _hostTop = new StackPanel();
            _hostLeast = new StackPanel();
            _hostUp = new StackPanel();
            _hostDown = new StackPanel();

            var cTop = StatColumn("\U0001F51D Eng ko'p kirim qilingan", _hostTop, "#34D399");
            var cLeast = StatColumn("\U0001F53B Eng kam kirim qilingan", _hostLeast, "#FBBF24");
            var cUp = StatColumn("\U0001F4C8 Narxi qimmatlashgan", _hostUp, "#F87171");
            var cDown = StatColumn("\U0001F4C9 Narxi arzonlashgan", _hostDown, "#34D399");

            Grid.SetColumn(cTop, 0); Grid.SetRow(cTop, 0);
            Grid.SetColumn(cLeast, 1); Grid.SetRow(cLeast, 0);
            Grid.SetColumn(cUp, 0); Grid.SetRow(cUp, 1);
            Grid.SetColumn(cDown, 1); Grid.SetRow(cDown, 1);
            grid.Children.Add(cTop);
            grid.Children.Add(cLeast);
            grid.Children.Add(cUp);
            grid.Children.Add(cDown);

            outer.Children.Add(grid);

            return new Border
            {
                Background = Res("CardBgBrush", "#131D33"),
                BorderBrush = Res("BorderBrush2", "#1F2A44"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 16),
                Child = outer
            };
        }

        private Border StatColumn(string title, StackPanel host, string accentHex)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Hex(accentHex),
                Margin = new Thickness(0, 0, 0, 8)
            });
            sp.Children.Add(host);
            return new Border
            {
                Background = Res("CardBg2Brush", "#0F182C"),
                BorderBrush = Res("BorderBrush2", "#1F2A44"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(4),
                Child = sp
            };
        }

        private FrameworkElement TwoColRow(string left, string right, Brush rightColor)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock
            {
                Text = left,
                FontSize = 12,
                Foreground = Res("TextPrimaryBrush", "#E5EDF7"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var r = new TextBlock
            {
                Text = right,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = rightColor,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(r, 1);
            g.Children.Add(r);
            return g;
        }

        private FrameworkElement MutedRow(string text) => new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontStyle = FontStyles.Italic,
            Foreground = Res("TextSecondaryBrush", "#94A3B8"),
            Margin = new Thickness(0, 3, 0, 3)
        };

        // ── Status chiplar ──
        private UIElement BuildStatusChips()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(StatChip("\U0001F4E6 JAMI MAHSULOT", out _whTotal, "#38BDF8"));
            sp.Children.Add(StatChip("\U0001F534 TUGAGAN", out _whOut, "#F87171"));
            sp.Children.Add(StatChip("\U0001F7E1 KAM QOLGAN", out _whLow, "#FBBF24"));
            sp.Children.Add(StatChip("\U0001F7E2 MAVJUD", out _whIn, "#34D399"));
            return sp;
        }

        // ── Toolbar: qidiruv + filtrlar + excel ──
        private UIElement BuildToolbar()
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _txtWarehouseSearch = new TextBox
            {
                Width = 260,
                Height = 40,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _txtWarehouseSearch.Style = TryFindResource("DarkTextBox") as Style;
            _txtWarehouseSearch.Tag = "Mahsulot yoki firma qidirish...";
            _txtWarehouseSearch.TextChanged += (_, __) => ApplyWarehouseFilter();
            left.Children.Add(_txtWarehouseSearch);

            left.Children.Add(BuildFilterButton("Hammasi", "all"));
            left.Children.Add(BuildFilterButton("Kam qolgan", "low"));
            left.Children.Add(BuildFilterButton("Tugagan", "out"));
            left.Children.Add(BuildFilterButton("Ko'p mavjud", "high"));

            grid.Children.Add(left);

            var excel = new Button
            {
                Content = "\u2B07  Excelga yuklash",
                Height = 42,
                Padding = new Thickness(18, 0, 18, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            excel.Style = TryFindResource("GoldButton") as Style;
            excel.Click += (_, __) => ExportWarehouse();
            Grid.SetColumn(excel, 1);
            grid.Children.Add(excel);

            return grid;
        }

        private Button BuildFilterButton(string text, string key)
        {
            var b = new Button
            {
                Content = text,
                Tag = key,
                Height = 40,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Style = TryFindResource(key == _whFilter ? "BlueButton" : "GhostButton") as Style;
            b.Click += (_, __) => { _whFilter = key; UpdateFilterButtons(); ApplyWarehouseFilter(); };
            _whFilterButtons.Add(b);
            return b;
        }

        private void UpdateFilterButtons()
        {
            foreach (var b in _whFilterButtons)
            {
                var key = b.Tag?.ToString() ?? "";
                b.Style = TryFindResource(key == _whFilter ? "BlueButton" : "GhostButton") as Style;
            }
        }

        // ── Asosiy jadval ──
        private DataGrid BuildWarehouseGrid()
        {
            var dg = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                SelectionMode = DataGridSelectionMode.Single,
                MinHeight = 340,
                MaxHeight = 620
            };

            // ── RANGLAR (dark tema): jadval oq bo'lib qolmasligi va mahsulot matni
            //    har doim ko'rinib turishi uchun aniq ranglar beramiz. Bu faqat
            //    KO'RINISH — ma'lumot yoki mantiqqa umuman tegilmaydi. ──
            dg.Background = Res("CardBgBrush", "#131D33");
            dg.Foreground = Res("TextPrimaryBrush", "#E5EDF7");
            dg.BorderBrush = Res("BorderBrush2", "#1F2A44");
            dg.BorderThickness = new Thickness(1);
            dg.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
            dg.HorizontalGridLinesBrush = Res("BorderBrush2", "#1F2A44");
            dg.RowBackground = Res("CardBgBrush", "#131D33");
            dg.AlternatingRowBackground = Res("CardBg2Brush", "#0F182C");
            dg.AlternationCount = 2;
            dg.MinRowHeight = 40;
            dg.ColumnHeaderHeight = 42;
            dg.ColumnHeaderStyle = BuildWhHeaderStyle();
            dg.CellStyle = BuildWhCellStyle();

            dg.Columns.Add(TextCol("Mahsulot", "Name", 2.2));
            dg.Columns.Add(TextCol("Qoldiq", "RemainingDisplay", 1.3));
            dg.Columns.Add(TextCol("Holat", "StatusBadge", 1.2));
            dg.Columns.Add(TextCol("Oxirgi kirim", "LastIncomeDisplay", 1.1));
            dg.Columns.Add(TextCol("Oxirgi firma", "LastSupplierDisplay", 1.4));
            dg.Columns.Add(TextCol("Jami kirim", "TotalReceived", 0.9));
            dg.Columns.Add(TextCol("Xarid narxi", "BuyPriceDisplay", 1.0));
            dg.Columns.Add(TextCol("Sotuv narxi", "SellPriceDisplay", 1.0));

            dg.MouseDoubleClick += DgWarehouse_DoubleClick;

            // Qatorni holatiga qarab bo'yaymiz (mavjud uslubga tayanib, buzmasdan)
            try
            {
                var baseStyle = TryFindResource(typeof(DataGridRow)) as Style;
                var rs = baseStyle != null ? new Style(typeof(DataGridRow), baseStyle) : new Style(typeof(DataGridRow));

                var outTrigger = new DataTrigger { Binding = new Binding("Status"), Value = "out" };
                outTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Hex("#3B1315")));
                var lowTrigger = new DataTrigger { Binding = new Binding("Status"), Value = "low" };
                lowTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Hex("#33280F")));

                rs.Triggers.Add(outTrigger);
                rs.Triggers.Add(lowTrigger);
                dg.RowStyle = rs;
            }
            catch { }

            return dg;
        }

        private DataGridTextColumn TextCol(string header, string path, double star) => new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path),
            Width = new DataGridLength(star, DataGridLengthUnitType.Star)
        };

        // ── Jadval sarlavhasi (header) uslubi — dark tema ──
        private Style BuildWhHeaderStyle()
        {
            var st = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
            st.Setters.Add(new Setter(Control.BackgroundProperty, Res("CardBg2Brush", "#0F182C")));
            st.Setters.Add(new Setter(Control.ForegroundProperty, Res("TextSecondaryBrush", "#94A3B8")));
            st.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            st.Setters.Add(new Setter(Control.FontSizeProperty, 12.0));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 8, 12, 8)));
            st.Setters.Add(new Setter(Control.BorderBrushProperty, Res("BorderBrush2", "#1F2A44")));
            st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
            st.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
            st.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            return st;
        }

        // ── Jadval katakchasi (cell) uslubi — matn har doim ko'rinadi ──
        private Style BuildWhCellStyle()
        {
            var st = new Style(typeof(DataGridCell));
            st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            st.Setters.Add(new Setter(Control.ForegroundProperty, Res("TextPrimaryBrush", "#E5EDF7")));
            st.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
            st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            st.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 0, 12, 0)));
            st.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));

            var sel = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            sel.Setters.Add(new Setter(Control.BackgroundProperty, Hex("#1D4ED8")));
            sel.Setters.Add(new Setter(Control.ForegroundProperty, Hex("#FFFFFF")));
            sel.Setters.Add(new Setter(Control.BorderBrushProperty, Hex("#1D4ED8")));
            st.Triggers.Add(sel);
            return st;
        }

        private void DgWarehouse_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_dgWarehouse?.SelectedItem is WarehouseRowDto row)
            {
                try { new WarehouseIncomeHistoryDialog(row.Id, row.Name) { Owner = this }.ShowDialog(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Kirim tarixini ochishda xato: " + ex.Message, "Xato",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ═════ MA'LUMOT YUKLASH ═════
        private async void LoadWarehouse()
        {
            try
            {
                var data = await ApiClient.GetAsync<WarehouseOverviewDto>("api/Warehouse/overview?lowThreshold=5");
                _allWarehouse = data?.Products ?? new();
                if (_whTotal != null) _whTotal.Text = (data?.TotalProducts ?? _allWarehouse.Count).ToString();
                if (_whOut != null) _whOut.Text = (data?.OutOfStock ?? _allWarehouse.Count(x => x.IsOutOfStock)).ToString();
                if (_whLow != null) _whLow.Text = (data?.LowStock ?? _allWarehouse.Count(x => x.IsLow)).ToString();
                if (_whIn != null) _whIn.Text = (data?.InStock ?? _allWarehouse.Count(x => !x.IsOutOfStock)).ToString();
                ApplyWarehouseFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ombor ma'lumotlarini yuklashda xato: " + ex.Message, "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyWarehouseFilter()
        {
            if (_dgWarehouse == null) return;
            IEnumerable<WarehouseRowDto> q = _allWarehouse;

            string s = _txtWarehouseSearch?.Text?.Trim().ToLower() ?? "";
            if (!string.IsNullOrEmpty(s))
                q = q.Where(p => p.Name.ToLower().Contains(s) || (p.LastSupplier ?? "").ToLower().Contains(s));

            q = _whFilter switch
            {
                "out" => q.Where(p => p.IsOutOfStock),
                "low" => q.Where(p => p.IsLow),
                "high" => q.Where(p => p.Remaining > 0).OrderByDescending(p => p.Remaining),
                _ => q
            };

            _dgWarehouse.ItemsSource = q.ToList();
        }

        private void ExportWarehouse()
        {
            try
            {
                var items = (_dgWarehouse?.ItemsSource as IEnumerable<WarehouseRowDto>)?.ToList() ?? _allWarehouse;
                var headers = new List<string>
                {
                    "Mahsulot", "Qoldiq (dona)", "Holat", "Oxirgi kirim", "Oxirgi firma",
                    "Jami kirim (dona)", "Kirimlar soni", "Xarid narxi (blok)", "Sotuv narxi (blok)", "Yaratilgan"
                };
                var rows = items.Select(p => (IList<object?>)new List<object?>
                {
                    p.Name, p.Remaining, StatusPlainWh(p.Status), p.LastIncomeDisplay,
                    p.LastSupplierDisplay, p.TotalReceived, p.IncomeCount,
                    p.BuyPriceBlock, p.SellPriceBlock, p.CreatedDisplay
                });
                ExcelExport.Export(this, "Ombor", "Ombor", headers, rows);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excelga saqlashda xato: " + ex.Message, "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string StatusPlainWh(string status) => status switch
        {
            "out" => "Tugagan",
            "low" => "Kam qolgan",
            _ => "Yetarli"
        };

        // ═════ OYLIK STATISTIKA ═════
        private async void LoadMonthlyStats()
        {
            if (_cbYear == null || _cbMonth == null) return;
            try
            {
                int year = (_cbYear.SelectedIndex >= 0 && _cbYear.SelectedIndex < _whYears.Length)
                    ? _whYears[_cbYear.SelectedIndex] : DateTime.Today.Year;
                int month = _cbMonth.SelectedIndex >= 0 ? _cbMonth.SelectedIndex + 1 : DateTime.Today.Month;

                var st = await ApiClient.GetAsync<MonthlyStatsDto>(
                    $"api/Warehouse/monthly-stats?year={year}&month={month}&top=5");
                FillStats(st);
            }
            catch (Exception ex)
            {
                if (_whStatSummary != null) _whStatSummary.Text = "Statistikani yuklashda xato: " + ex.Message;
            }
        }

        private void FillStats(MonthlyStatsDto? st)
        {
            if (_hostTop == null || _hostLeast == null || _hostUp == null || _hostDown == null) return;

            _hostTop.Children.Clear();
            _hostLeast.Children.Clear();
            _hostUp.Children.Clear();
            _hostDown.Children.Clear();

            if (st == null)
            {
                _hostTop.Children.Add(MutedRow("Ma'lumot yo'q"));
                _hostLeast.Children.Add(MutedRow("Ma'lumot yo'q"));
                _hostUp.Children.Add(MutedRow("Ma'lumot yo'q"));
                _hostDown.Children.Add(MutedRow("Ma'lumot yo'q"));
                if (_whStatSummary != null) _whStatSummary.Text = "";
                return;
            }

            if (_whStatSummary != null)
            {
                int mi = Math.Max(0, Math.Min(11, st.Month - 1));
                _whStatSummary.Text =
                    $"{_uzMonths[mi]} {st.Year} \u2014 jami {st.TotalIncomePieces:N0} dona kirim, {st.ProductsReceived} xil mahsulot";
            }

            if (st.TopReceived.Count == 0) _hostTop.Children.Add(MutedRow("Bu oyda kirim bo'lmagan"));
            else foreach (var r in st.TopReceived) _hostTop.Children.Add(TwoColRow(r.Name, r.PiecesDisplay + " dona", Hex("#34D399")));

            if (st.LeastReceived.Count == 0) _hostLeast.Children.Add(MutedRow("Bu oyda kirim bo'lmagan"));
            else foreach (var r in st.LeastReceived) _hostLeast.Children.Add(TwoColRow(r.Name, r.PiecesDisplay + " dona", Hex("#FBBF24")));

            if (st.PriceIncreases.Count == 0) _hostUp.Children.Add(MutedRow("Qimmatlashgan mahsulot yo'q"));
            else foreach (var r in st.PriceIncreases) _hostUp.Children.Add(TwoColRow(r.Name, $"{r.NewPriceDisplay} ({r.PercentDisplay})", Hex("#F87171")));

            if (st.PriceDecreases.Count == 0) _hostDown.Children.Add(MutedRow("Arzonlashgan mahsulot yo'q"));
            else foreach (var r in st.PriceDecreases) _hostDown.Children.Add(TwoColRow(r.Name, $"{r.NewPriceDisplay} ({r.PercentDisplay})", Hex("#34D399")));
        }
    }
}
