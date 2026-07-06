using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════════════════════
    //  REVIZIYA (INVENTARIZATSIYA) bo'limi. BUTUNLAY QO'SHIMCHA —
    //  mavjud navigatsiya (ShowPanel / SetActiveNav / BtnNav_Click) kodiga
    //  TEGILMAYDI. Hamma narsa shu yerda dasturiy quriladi. InitReviziya()
    //  MainWindow.Extras.cs ichidagi InitExtras() dan bir marta chaqiriladi.
    //
    //  Faqat "Yakunlash" bosilganda server Product.TotalPieces ni yangilaydi.
    //  Boshqa hech narsa (savdo/kirim/qaytarish) o'zgarmaydi.
    // ═════════════════════════════════════════════════════════
    public partial class MainWindow
    {
        private bool _revInit;
        private bool _revReady;

        private Button? _btnNavRevision;
        private StackPanel? _panelRevision;
        private DataGrid? _dgRev;
        private DataGrid? _dgRevHistory;
        private TextBox? _txtRevSearch;

        private TextBlock? _revStatTotal, _revStatLast, _revStatDraft, _revStatShortage;
        private TextBlock? _revHeaderInfo;
        private Button? _btnRevStart, _btnRevSave, _btnRevComplete, _btnRevDelete;

        private readonly List<Button> _revFilterButtons = new();
        private string _revFilter = "all";

        private RevisionDetailDto? _currentRev;
        private readonly ObservableCollection<RevisionItemVM> _revItemsVM = new();
        private List<RevisionSummaryDto> _allRevisions = new();

        // ───── KIRISH NUQTASI ─────
        internal void InitReviziya()
        {
            if (_revInit) return;
            _revInit = true;

            // Nav tugmasi — "Ombor" bo'lsa undan keyin, bo'lmasa "Mahsulotlar" dan keyin
            var anchor = _btnNavWarehouse ?? BtnNavProducts;
            if (anchor?.Parent is StackPanel navPanel)
            {
                _btnNavRevision = new Button
                {
                    Content = "\U0001F9EE   Reviziya",
                    Tag = "Revision",
                    Margin = new Thickness(0, 3, 0, 3)
                };
                _btnNavRevision.Style = TryFindResource("NavButton") as Style;
                _btnNavRevision.Click += (_, __) => ShowRevision();

                int idx = navPanel.Children.IndexOf(anchor);
                if (idx < 0) navPanel.Children.Add(_btnNavRevision);
                else navPanel.Children.Insert(idx + 1, _btnNavRevision);
            }

            if (PanelProducts?.Parent is Grid contentGrid)
            {
                _panelRevision = BuildRevisionPanel();
                _panelRevision.Visibility = Visibility.Collapsed;
                contentGrid.Children.Add(_panelRevision);
            }

            // Boshqa nav tugmalar bosilganda Reviziya panelini yashiramiz
            foreach (var b in NativeNavButtons())
                if (b != null) b.Click += NativeNav_HideRevision;
            if (_btnNavWarehouse != null) _btnNavWarehouse.Click += NativeNav_HideRevision;

            _revReady = true;
        }

        private void NativeNav_HideRevision(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, _btnNavRevision)) return;
            if (_panelRevision != null) _panelRevision.Visibility = Visibility.Collapsed;
            SetRevNavActive(false);
        }

        private void SetRevNavActive(bool active)
        {
            if (_btnNavRevision == null) return;
            _btnNavRevision.Style = TryFindResource(active ? "NavButtonActive" : "NavButton") as Style;
        }

        private void ShowRevision()
        {
            PanelDashboard.Visibility = Visibility.Collapsed;
            PanelProducts.Visibility = Visibility.Collapsed;
            PanelClients.Visibility = Visibility.Collapsed;
            PanelOrders.Visibility = Visibility.Collapsed;
            PanelUsers.Visibility = Visibility.Collapsed;
            PanelPurchases.Visibility = Visibility.Collapsed;
            PanelSuppliers.Visibility = Visibility.Collapsed;
            if (_panelWarehouse != null) _panelWarehouse.Visibility = Visibility.Collapsed;

            if (_panelRevision != null) _panelRevision.Visibility = Visibility.Visible;
            TxtPageTitle.Text = "\U0001F9EE Reviziya (inventarizatsiya)";

            foreach (var b in NativeNavButtons())
                if (b != null) b.Style = TryFindResource("NavButton") as Style;
            SetWhNavActive(false);
            SetRevNavActive(true);

            LoadRevStats();
            LoadRevHistory();
            LoadCurrentDraft();
        }

        // ═════ PANEL QURISH ═════
        private StackPanel BuildRevisionPanel()
        {
            var root = new StackPanel();
            root.Style = TryFindResource("PagePanel") as Style;

            root.Children.Add(BuildRevStatsChips());
            root.Children.Add(BuildRevActionBar());
            root.Children.Add(BuildRevFilterBar());

            _dgRev = BuildRevGrid();
            root.Children.Add(_dgRev);

            root.Children.Add(new TextBlock
            {
                Text = "\U0001F4DC Reviziyalar tarixi (2 marta bosib ochish)",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Res("TextPrimaryBrush", "#E5EDF7"),
                Margin = new Thickness(0, 18, 0, 10)
            });

            _dgRevHistory = BuildRevHistoryGrid();
            root.Children.Add(_dgRevHistory);

            return root;
        }

        // ── Status chiplar ──
        private UIElement BuildRevStatsChips()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(StatChip("\U0001F4CB JAMI REVIZIYA", out _revStatTotal, "#38BDF8"));
            sp.Children.Add(StatChip("\U0001F4C5 OXIRGI REVIZIYA", out _revStatLast, "#A78BFA"));
            sp.Children.Add(StatChip("\u270F\uFE0F OCHIQ REVIZIYA", out _revStatDraft, "#FBBF24"));
            sp.Children.Add(StatChip("\U0001F534 JAMI KAMOMAD", out _revStatShortage, "#F87171"));
            return sp;
        }

        // ── Amal paneli: holat matni + tugmalar ──
        private UIElement BuildRevActionBar()
        {
            var outer = new StackPanel();

            _revHeaderInfo = new TextBlock
            {
                Text = "Yuklanmoqda...",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Res("TextPrimaryBrush", "#E5EDF7"),
                Margin = new Thickness(0, 0, 0, 10),
                TextWrapping = TextWrapping.Wrap
            };
            outer.Children.Add(_revHeaderInfo);

            var btns = new StackPanel { Orientation = Orientation.Horizontal };

            _btnRevStart = MakeActionButton("\u2795  Yangi reviziya boshlash", "GreenButton", "#16A34A", StartRevision);
            _btnRevSave = MakeActionButton("\U0001F4BE  Saqlash", "BlueButton", "#1D4ED8", SaveRevision);
            _btnRevComplete = MakeActionButton("\u2705  Yakunlash", "GoldButton", "#B45309", CompleteRevision);
            _btnRevDelete = MakeActionButton("\U0001F5D1  Bekor qilish", "GhostButton", "#B91C1C", DeleteRevision);

            btns.Children.Add(_btnRevStart);
            btns.Children.Add(_btnRevSave);
            btns.Children.Add(_btnRevComplete);
            btns.Children.Add(_btnRevDelete);
            outer.Children.Add(btns);

            return new Border
            {
                Background = Res("CardBgBrush", "#131D33"),
                BorderBrush = Res("BorderBrush2", "#1F2A44"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 14),
                Child = outer
            };
        }

        private Button MakeActionButton(string text, string styleKey, string fallbackHex, Action onClick)
        {
            var b = new Button
            {
                Content = text,
                Height = 44,
                Padding = new Thickness(18, 0, 18, 0),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontWeight = FontWeights.SemiBold
            };
            var st = TryFindResource(styleKey) as Style;
            if (st != null) b.Style = st;
            else
            {
                b.Background = Hex(fallbackHex);
                b.Foreground = Brushes.White;
                b.BorderThickness = new Thickness(0);
            }
            b.Click += (_, __) =>
            {
                try { onClick(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Xato: " + ex.Message, "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            return b;
        }

        // ── Qidiruv + filtrlar + Excel ──
        private UIElement BuildRevFilterBar()
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _txtRevSearch = new TextBox
            {
                Width = 220,
                Height = 40,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _txtRevSearch.Style = TryFindResource("DarkTextBox") as Style;
            _txtRevSearch.Tag = "Mahsulot qidirish...";
            _txtRevSearch.TextChanged += (_, __) => ApplyRevFilter();
            left.Children.Add(_txtRevSearch);

            left.Children.Add(BuildRevFilterButton("Hammasi", "all"));
            left.Children.Add(BuildRevFilterButton("Sanalgan", "counted"));
            left.Children.Add(BuildRevFilterButton("Sanalmagan", "uncounted"));
            left.Children.Add(BuildRevFilterButton("Farqli", "diff"));
            left.Children.Add(BuildRevFilterButton("Kamomad", "shortage"));
            left.Children.Add(BuildRevFilterButton("Minus qoldiq", "minus"));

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
            excel.Click += (_, __) => ExportRevision();
            Grid.SetColumn(excel, 1);
            grid.Children.Add(excel);

            return grid;
        }

        private Button BuildRevFilterButton(string text, string key)
        {
            var b = new Button
            {
                Content = text,
                Tag = key,
                Height = 40,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Style = TryFindResource(key == _revFilter ? "BlueButton" : "GhostButton") as Style;
            b.Click += (_, __) => { _revFilter = key; UpdateRevFilterButtons(); ApplyRevFilter(); };
            _revFilterButtons.Add(b);
            return b;
        }

        private void UpdateRevFilterButtons()
        {
            foreach (var b in _revFilterButtons)
            {
                var key = b.Tag?.ToString() ?? "";
                b.Style = TryFindResource(key == _revFilter ? "BlueButton" : "GhostButton") as Style;
            }
        }

        // ── Asosiy jadval (sanoq kiritiladi) ──
        private DataGrid BuildRevGrid()
        {
            var dg = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                SelectionMode = DataGridSelectionMode.Single,
                MinHeight = 260,
                MaxHeight = 520,
                IsReadOnly = true
            };
            ApplyGridColors(dg);

            dg.Columns.Add(RevCol("Mahsulot", "ProductName", 2.4));
            dg.Columns.Add(RevCol("Birlik", "Unit", 0.7));
            dg.Columns.Add(RevCol("Tizimda", "SystemDisplay", 0.9));
            dg.Columns.Add(RevCol("Sanaldi (kiriting)", "CountedQty", 1.1, editable: true));
            dg.Columns.Add(RevCol("Farq", "DiffDisplay", 0.8));
            dg.Columns.Add(RevCol("Farq summa", "DiffValueDisplay", 1.3));
            dg.Columns.Add(RevCol("Holat", "StatusBadge", 1.2));

            dg.CellEditEnding += (s, e) =>
            {
                if (e.Row?.Item is RevisionItemVM vm) vm.MarkCounted();
            };

            return dg;
        }

        private DataGridTextColumn RevCol(string header, string path, double star, bool editable = false)
        {
            var binding = editable
                ? new Binding(path) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }
                : new Binding(path);
            return new DataGridTextColumn
            {
                Header = header,
                Binding = binding,
                Width = new DataGridLength(star, DataGridLengthUnitType.Star),
                IsReadOnly = !editable
            };
        }

        // ── Tarix jadvali ──
        private DataGrid BuildRevHistoryGrid()
        {
            var dg = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                SelectionMode = DataGridSelectionMode.Single,
                MinHeight = 160,
                MaxHeight = 320
            };
            ApplyGridColors(dg);

            dg.Columns.Add(RevCol("Sana", "DateDisplay", 1.4));
            dg.Columns.Add(RevCol("Kim", "CreatedByDisplay", 1.2));
            dg.Columns.Add(RevCol("Holat", "StatusBadge", 1.2));
            dg.Columns.Add(RevCol("Sanalgan", "CountedDisplay", 0.9));
            dg.Columns.Add(RevCol("Kamomad", "ShortageDisplay", 1.1));
            dg.Columns.Add(RevCol("Ortiqcha", "SurplusDisplay", 1.1));

            dg.MouseDoubleClick += DgRevHistory_DoubleClick;
            return dg;
        }

        private void ApplyGridColors(DataGrid dg)
        {
            dg.Background = Res("CardBgBrush", "#131D33");
            dg.Foreground = Res("TextPrimaryBrush", "#E5EDF7");
            dg.BorderBrush = Res("BorderBrush2", "#1F2A44");
            dg.BorderThickness = new Thickness(1);
            dg.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
            dg.HorizontalGridLinesBrush = Res("BorderBrush2", "#1F2A44");
            dg.RowBackground = Res("CardBgBrush", "#131D33");
            dg.AlternatingRowBackground = Res("CardBg2Brush", "#0F182C");
            dg.AlternationCount = 2;
            dg.MinRowHeight = 38;
            dg.ColumnHeaderHeight = 42;
            dg.ColumnHeaderStyle = BuildWhHeaderStyle();
            dg.CellStyle = BuildWhCellStyle();
        }

        private void DgRevHistory_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_dgRevHistory?.SelectedItem is RevisionSummaryDto s) LoadRevisionDetail(s.Id);
        }

        // ═════ MA'LUMOT YUKLASH ═════
        private async void LoadRevStats()
        {
            try
            {
                var st = await ApiClient.GetAsync<RevisionStatsDto>("api/Revisions/summary");
                if (st == null) return;
                if (_revStatTotal != null) _revStatTotal.Text = st.TotalRevisions.ToString();
                if (_revStatLast != null) _revStatLast.Text = st.LastDate.HasValue ? st.LastDate.Value.ToLocalTime().ToString("dd.MM.yyyy") : "\u2014";
                if (_revStatDraft != null) _revStatDraft.Text = st.Drafts > 0 ? "Bor (ochiq)" : "Yo'q";
                if (_revStatShortage != null) _revStatShortage.Text = $"{st.TotalShortageValue:N0}";
            }
            catch { }
        }

        private async void LoadRevHistory()
        {
            try
            {
                _allRevisions = await ApiClient.GetAsync<List<RevisionSummaryDto>>("api/Revisions") ?? new();
                if (_dgRevHistory != null) _dgRevHistory.ItemsSource = _allRevisions;
            }
            catch { }
        }

        private async void LoadCurrentDraft()
        {
            try
            {
                var rev = await ApiClient.GetAsync<RevisionDetailDto>("api/Revisions/current");
                BindRevision(rev);
            }
            catch { BindRevision(null); }
        }

        private async void LoadRevisionDetail(int id)
        {
            try
            {
                var rev = await ApiClient.GetAsync<RevisionDetailDto>($"api/Revisions/{id}");
                if (rev != null) BindRevision(rev);
            }
            catch { }
        }

        // Reviziyani gridga bog'laydi va tugma holatlarini yangilaydi
        private void BindRevision(RevisionDetailDto? rev)
        {
            _currentRev = rev;
            _revItemsVM.Clear();

            if (rev != null)
            {
                foreach (var it in rev.Items)
                {
                    var vm = new RevisionItemVM
                    {
                        ProductId = it.ProductId,
                        ProductName = it.ProductName,
                        Unit = it.Unit,
                        QuantityInBlock = it.QuantityInBlock,
                        SystemQty = it.SystemQty,
                        BuyPriceBlock = it.BuyPriceBlock,
                        IsCounted = it.IsCounted
                    };
                    // CountedQty ni to'g'ridan-to'g'ri (setter IsCounted ni o'zgartirmasin)
                    vm.GetType();
                    vm.SetCountedSilently(it.CountedQty);
                    vm.IsCounted = it.IsCounted;
                    _revItemsVM.Add(vm);
                }
            }

            bool isDraft = rev != null && rev.Status == "Draft";
            if (_dgRev != null) _dgRev.IsReadOnly = !isDraft;
            if (_btnRevStart != null) _btnRevStart.IsEnabled = !isDraft;
            if (_btnRevSave != null) _btnRevSave.IsEnabled = isDraft;
            if (_btnRevComplete != null) _btnRevComplete.IsEnabled = isDraft;
            if (_btnRevDelete != null) _btnRevDelete.IsEnabled = isDraft;

            if (_revHeaderInfo != null)
            {
                if (rev == null)
                    _revHeaderInfo.Text = "Ochiq reviziya yo'q. Yangi reviziya boshlang \u2014 barcha mahsulotlar ro'yxati olinadi.";
                else if (isDraft)
                    _revHeaderInfo.Text = $"\u270F\uFE0F Ochiq reviziya #{rev.Id} \u2014 {rev.DateDisplay}. Haqiqiy sonlarni \"Sanaldi\" ustuniga kiriting, so'ng Saqlash yoki Yakunlash bosing.";
                else
                    _revHeaderInfo.Text = $"\u2705 Reviziya #{rev.Id} yakunlangan ({rev.CompletedDisplay}). Bu ko'rish rejimi.";
            }

            ApplyRevFilter();
        }

        private void ApplyRevFilter()
        {
            if (_dgRev == null) return;
            IEnumerable<RevisionItemVM> q = _revItemsVM;

            string s = _txtRevSearch?.Text?.Trim().ToLower() ?? "";
            if (!string.IsNullOrEmpty(s))
                q = q.Where(v => v.ProductName.ToLower().Contains(s));

            q = _revFilter switch
            {
                "counted" => q.Where(v => v.IsCounted),
                "uncounted" => q.Where(v => !v.IsCounted),
                "diff" => q.Where(v => v.IsCounted && v.Difference != 0),
                "shortage" => q.Where(v => v.IsCounted && v.Difference < 0),
                "minus" => q.Where(v => v.SystemQty < 0),
                _ => q
            };

            _dgRev.ItemsSource = q.ToList();
        }

        // ═════ AMALLAR ═════
        private async void StartRevision()
        {
            if (MessageBox.Show(
                "Yangi reviziya boshlansinmi?\n\nBarcha mahsulotlar ro'yxati olinadi. Siz haqiqiy (sanab chiqilgan) sonlarni kiritasiz. Yakunlamaguningizcha hech narsa o'zgarmaydi.",
                "Reviziya", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            var body = new { UserId = _currentUser.Id, UserName = _currentUser.FullName, Note = (string?)null };
            var rev = await ApiClient.PostAsync<RevisionDetailDto>("api/Revisions/start", body);
            if (rev == null)
            {
                MessageBox.Show("Reviziya boshlanmadi (server bilan aloqa yo'q?).", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            BindRevision(rev);
            LoadRevStats();
            LoadRevHistory();
        }

        private async void SaveRevision()
        {
            if (_currentRev == null || _currentRev.Status != "Draft") return;
            CommitRevEdits();

            var items = _revItemsVM.Select(v => new { v.ProductId, v.CountedQty, v.IsCounted }).ToList();
            var body = new { Note = (string?)null, Items = items };
            var rev = await ApiClient.PutAsync<RevisionDetailDto>($"api/Revisions/{_currentRev.Id}/items", body);
            if (rev == null)
            {
                MessageBox.Show("Saqlashda xato (server bilan aloqa yo'q?).", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            BindRevision(rev);
            LoadRevStats();
            MessageBox.Show("Saqlandi. Keyinroq davom ettirishingiz mumkin.", "Reviziya",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void CompleteRevision()
        {
            if (_currentRev == null || _currentRev.Status != "Draft") return;
            CommitRevEdits();

            int counted = _revItemsVM.Count(v => v.IsCounted);
            if (counted == 0)
            {
                MessageBox.Show("Hech qanday mahsulot sanalmagan. Avval \"Sanaldi\" ustuniga sonlarni kiriting.",
                    "Diqqat", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            int shortages = _revItemsVM.Count(v => v.IsCounted && v.Difference < 0);
            int surplus = _revItemsVM.Count(v => v.IsCounted && v.Difference > 0);
            double shortageVal = _revItemsVM.Where(v => v.IsCounted && v.Difference < 0).Sum(v => -v.DiffValueRaw);

            if (MessageBox.Show(
                $"Reviziya yakunlansinmi?\n\n" +
                $"Sanalgan mahsulot: {counted} ta\n" +
                $"Kamomad: {shortages} ta ({shortageVal:N0} so'm)\n" +
                $"Ortiqcha: {surplus} ta\n\n" +
                $"DIQQAT: sanalgan mahsulotlar soni haqiqiy songa o'zgartiriladi. Buni ortga qaytarib bo'lmaydi.",
                "Yakunlash", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            // Avval eng so'nggi sonlarni saqlaymiz, keyin yakunlaymiz
            var items = _revItemsVM.Select(v => new { v.ProductId, v.CountedQty, v.IsCounted }).ToList();
            await ApiClient.PutAsync<RevisionDetailDto>($"api/Revisions/{_currentRev.Id}/items",
                new { Note = (string?)null, Items = items });

            var rev = await ApiClient.PostAsync<RevisionDetailDto>($"api/Revisions/{_currentRev.Id}/complete",
                new { OnlyCounted = true, Note = (string?)null });
            if (rev == null)
            {
                MessageBox.Show("Yakunlashda xato (server bilan aloqa yo'q?).", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            BindRevision(rev);
            LoadRevStats();
            LoadRevHistory();
            MessageBox.Show("\u2705 Reviziya yakunlandi. Mahsulot qoldiqlari haqiqiy songa yangilandi.",
                "Tayyor", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void DeleteRevision()
        {
            if (_currentRev == null || _currentRev.Status != "Draft") return;
            if (MessageBox.Show(
                "Ochiq reviziya bekor qilinsinmi?\n\nKiritilgan sanoqlar o'chadi. Mahsulot qoldiqlari O'ZGARMAYDI.",
                "Bekor qilish", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            bool ok = await ApiClient.DeleteAsync($"api/Revisions/{_currentRev.Id}");
            if (!ok)
            {
                MessageBox.Show("Bekor qilishda xato.", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            BindRevision(null);
            LoadRevStats();
            LoadRevHistory();
        }

        private void CommitRevEdits()
        {
            try
            {
                _dgRev?.CommitEdit(DataGridEditingUnit.Cell, true);
                _dgRev?.CommitEdit(DataGridEditingUnit.Row, true);
            }
            catch { }
        }

        private void ExportRevision()
        {
            try
            {
                var items = _revItemsVM.ToList();
                if (items.Count == 0)
                {
                    MessageBox.Show("Eksport uchun ma'lumot yo'q. Avval reviziya oching.", "Diqqat",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var headers = new List<string>
                {
                    "Mahsulot", "Birlik", "Tizimda", "Sanaldi", "Farq", "Farq summa (so'm)", "Holat"
                };
                var rows = items.Select(v => (IList<object?>)new List<object?>
                {
                    v.ProductName, v.Unit, v.SystemQty, v.CountedQty, v.Difference,
                    Math.Round(v.DiffValueRaw), RevStatusPlain(v)
                });
                ExcelExport.Export(this, "Reviziya", "Reviziya", headers, rows);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excelga saqlashda xato: " + ex.Message, "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string RevStatusPlain(RevisionItemVM v)
        {
            if (!v.IsCounted) return "Sanalmagan";
            int d = v.Difference;
            if (d == 0) return "To'g'ri";
            return d < 0 ? "Kamomad" : "Ortiqcha";
        }
    }
}
