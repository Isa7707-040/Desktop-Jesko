using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════
    // MainWindow qo'shimcha funksiyalari (mavjud kodga TEGILMAYDI):
    //   1) Dashboard "UMUMIY QARZ" kartasi = mijozlar qarzi + firmalar qarzi
    //   2) Mijozlar va Firmalar bo'limlari yuqorisida JAMI statistika
    //   3) Har bir bo'lim yuqorisida "Excelga yuklash" tugmasi
    //   4) Mijoz to'lovlari tarixi (qarz tugasa ham ko'rinadi)
    //   5) OMBOR bo'limi (yangi) — InitOmbor()
    //   6) REVIZIYA bo'limi (yangi) — InitReviziya()
    //   7) Dashboard/Savdolar sanasi har kirilganda BUGUNGI kun — SetupDailyDateDefaults()
    // InitExtras() oyna Loaded bo'lganda LoginWindow ichidagi global handler
    // tomonidan bir marta chaqiriladi.
    // ═════════════════════════════════════════
    public partial class MainWindow
    {
        private bool _extrasInit;
        private bool _debtBusy;

        private TextBlock? _cliCount, _cliDebt, _cliDebtors;
        private TextBlock? _supCount, _supDebt, _supDebtors;

        internal void InitExtras()
        {
            if (_extrasInit) return;
            _extrasInit = true;

            // 3) Eksport tugmalari (oddiy bo'limlar)
            TryRun(() => AddExportBar(PanelProducts, "Mahsulotlar", ExportProducts));
            TryRun(() => AddExportBar(PanelUsers, "Xodimlar", ExportUsers));
            TryRun(() => AddExportBar(PanelOrders, "Savdolar", ExportOrders));
            TryRun(() => AddExportBar(PanelPurchases, "Kirimlar", ExportPurchases));

            // 2 + 3) Mijozlar / Firmalar — statistika + eksport
            TryRun(AddClientsBar);
            TryRun(AddSuppliersBar);

            // 1) Dashboard qarz kartasi (mijoz + firma)
            TryRun(HookDebtCard);

            // 4) Mijoz to'lovlari tarixi (admin) — qarz tugasa ham ko'rinadi
            TryRun(AddClientHistoryAccess);

            // 5) OMBOR bo'limi (yangi bo'lim — nav tugma + panel)
            TryRun(InitOmbor);

            // 6) REVIZIYA bo'limi (yangi bo'lim — nav tugma + panel)
            TryRun(InitReviziya);

            // 7) Dashboard/Savdolar sanasi har safar BUGUNGI kun bilan ochilsin
            TryRun(SetupDailyDateDefaults);
        }

        private static void TryRun(Action a) { try { a(); } catch { } }

        // ════════ 7) KUNLIK SANA (default = bugun) ════════
        // Muammo: Savdolar bo'limi "oxirgi 30 kun" bilan ochilardi. Endi
        // Dashboard ham, Savdolar ham har safar bo'limga kirilganda BUGUNGI
        // kunga qaytadi (tun yarmidan o'tsa ham — ilova ochiq qolsa ham).
        // Kerak bo'lsa foydalanuvchi filtrdan boshqa sana oralig'ini tanlaydi;
        // "Filtr" tugmasi tanlangan sanani buzmaydi (u alohida handler).
        private void SetupDailyDateDefaults()
        {
            // Boshlang'ich (birinchi ochilish): Savdolar ham bugun bo'lsin.
            try { if (DpOrderFrom != null) DpOrderFrom.SelectedDate = DateTime.Today; } catch { }
            try { if (DpOrderTo != null) DpOrderTo.SelectedDate = DateTime.Today; } catch { }
            try { if (DpFrom != null) DpFrom.SelectedDate = DateTime.Today; } catch { }
            try { if (DpTo != null) DpTo.SelectedDate = DateTime.Today; } catch { }

            // Har safar "Dashboard" bo'limiga kirilganda — bugunga qaytar + qayta yukla
            if (BtnNavDashboard != null)
                BtnNavDashboard.Click += (_, _) =>
                {
                    try
                    {
                        DpFrom.SelectedDate = DateTime.Today;
                        DpTo.SelectedDate = DateTime.Today;
                        LoadDashboard();
                    }
                    catch { }
                };

            // Har safar "Savdolar" bo'limiga kirilganda — bugunga qaytar + qayta yukla
            if (BtnNavOrders != null)
                BtnNavOrders.Click += (_, _) =>
                {
                    try
                    {
                        DpOrderFrom.SelectedDate = DateTime.Today;
                        DpOrderTo.SelectedDate = DateTime.Today;
                        LoadOrders();
                    }
                    catch { }
                };
        }

        // ── Ranglar / yordamchilar ────────────────────────────
        private static Brush Hex(string hex) =>
            (Brush)(new BrushConverter().ConvertFromString(hex) ?? Brushes.White);

        private Brush Res(string key, string fallback)
        {
            // MUHIM: FindResource resursni topolmasa, xatoni to'g'ridan-to'g'ri emas,
            // Dispatcher orqali tashlaydi — shuning uchun bu yerdagi try/catch uni
            // USHLAY OLMAYDI va ilova "UI xatosi" bilan yiqiladi. TryFindResource esa
            // resurs topilmasa shunchaki null qaytaradi, xato tashlamaydi — xavfsiz.
            return (TryFindResource(key) as Brush) ?? Hex(fallback);
        }

        private Button BuildExcelButton(Action export)
        {
            var b = new Button
            {
                Content = "\u2B07 Excelga yuklash",
                Height = 42,
                Padding = new Thickness(18, 0, 18, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            try { b.Style = (Style)FindResource("GoldButton"); } catch { }
            b.Click += (s, e) =>
            {
                try { export(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Excelga saqlashda xato: " + ex.Message, "Xato",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            return b;
        }

        // Oddiy bo'lim uchun: faqat o'ngda eksport tugmasi
        private void AddExportBar(StackPanel panel, string name, Action export)
        {
            if (panel == null) return;
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var btn = BuildExcelButton(export);
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
            panel.Children.Insert(0, grid);
        }

        // ── Statistika chip (kichik karta) ──────────────────────
        private Border StatChip(string label, out TextBlock value, string accentHex)
        {
            var inner = new StackPanel();
            inner.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Res("TextSecondaryBrush", "#94A3B8")
            });
            value = new TextBlock
            {
                Text = "0",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Hex(accentHex),
                Margin = new Thickness(0, 3, 0, 0)
            };
            inner.Children.Add(value);

            return new Border
            {
                Background = Res("CardBgBrush", "#131D33"),
                BorderBrush = Res("BorderBrush2", "#1F2A44"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 9, 16, 9),
                Margin = new Thickness(0, 0, 10, 0),
                Child = inner
            };
        }

        private Grid StatsBarGrid(StackPanel stats, Button exportBtn)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(stats);
            Grid.SetColumn(exportBtn, 1);
            grid.Children.Add(exportBtn);
            return grid;
        }

        // ── MIJOZLAR bo'limi: statistika + eksport ────────────────
        private void AddClientsBar()
        {
            if (PanelClients == null || DgClients == null) return;

            var stats = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stats.Children.Add(StatChip("\uD83D\uDC65 JAMI MIJOZLAR", out _cliCount, "#38BDF8"));
            stats.Children.Add(StatChip("\u26A0\uFE0F UMUMIY QARZ", out _cliDebt, "#F87171"));
            stats.Children.Add(StatChip("\uD83D\uDD34 QARZDORLAR", out _cliDebtors, "#FCD34D"));

            PanelClients.Children.Insert(0, StatsBarGrid(stats, BuildExcelButton(ExportClients)));

            ((INotifyCollectionChanged)DgClients.Items).CollectionChanged += (s, e) => UpdateClientStats();
            UpdateClientStats();
        }

        private void UpdateClientStats()
        {
            try
            {
                var items = DgClients.Items.OfType<ClientDto>().ToList();
                if (_cliCount != null) _cliCount.Text = items.Count.ToString();
                if (_cliDebt != null) _cliDebt.Text = $"{items.Sum(c => c.DebtBalance):N0} so'm";
                if (_cliDebtors != null) _cliDebtors.Text = items.Count(c => c.HasDebt).ToString();
            }
            catch { }
        }

        // ── FIRMALAR bo'limi: statistika + eksport ────────────────
        private void AddSuppliersBar()
        {
            if (PanelSuppliers == null || DgSuppliers == null) return;

            var stats = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stats.Children.Add(StatChip("\uD83C\uDFED JAMI FIRMALAR", out _supCount, "#38BDF8"));
            stats.Children.Add(StatChip("\u26A0\uFE0F BIZNING QARZ", out _supDebt, "#F87171"));
            stats.Children.Add(StatChip("\uD83D\uDD34 QARZDORMIZ", out _supDebtors, "#FCD34D"));

            PanelSuppliers.Children.Insert(0, StatsBarGrid(stats, BuildExcelButton(ExportSuppliers)));

            ((INotifyCollectionChanged)DgSuppliers.Items).CollectionChanged += (s, e) => UpdateSupplierStats();
            UpdateSupplierStats();
        }

        private void UpdateSupplierStats()
        {
            try
            {
                var items = DgSuppliers.Items.OfType<SupplierDto>().ToList();
                if (_supCount != null) _supCount.Text = items.Count.ToString();
                if (_supDebt != null) _supDebt.Text = $"{items.Sum(s => s.DebtBalance):N0} so'm";
                if (_supDebtors != null) _supDebtors.Text = items.Count(s => s.HasDebt).ToString();
            }
            catch { }
        }

        // ── 1) DASHBOARD qarz kartasi = mijoz + firma ────────────────
        private void HookDebtCard()
        {
            if (TxtDebt == null) return;
            var dpd = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            dpd?.AddValueChanged(TxtDebt, OnDebtTextChanged);
            // Birinchi ko'rsatish uchun darhol bir marta hisoblaymiz
            OnDebtTextChanged(TxtDebt, EventArgs.Empty);
        }

        private async void OnDebtTextChanged(object? sender, EventArgs e)
        {
            if (_debtBusy) return;
            _debtBusy = true;
            try
            {
                var clients = await ApiClient.GetAsync<List<ClientDto>>("api/Clients") ?? new();
                var suppliers = await ApiClient.GetAsync<List<SupplierDto>>("api/Suppliers") ?? new();

                double clientDebt = clients.Sum(c => c.DebtBalance);
                double supplierDebt = suppliers.Sum(s => s.DebtBalance);
                double total = clientDebt + supplierDebt;

                TxtDebt.Text = $"{total:N0} so'm";

                if (TxtDebt.Parent is StackPanel sp && sp.Children.Count >= 3 &&
                    sp.Children[2] is TextBlock sub)
                {
                    sub.Text = $"Mijoz: {clientDebt:N0} \u2022 Firma: {supplierDebt:N0}";
                }
            }
            catch { }
            finally { _debtBusy = false; }
        }

        // ══════════════ 4) MIJOZ TO'LOVLARI TARIXI (admin) ══════════════
        // Firma (SupplierHistoryDialog) kabi — endi mijozda ham: har qatorda
        // "Tarix" tugmasi + qatorga 2 marta bosish. Qarz 0 bo'lsa ham butun
        // to'lovlar tarixi ko'rinadi (read-only ClientPaymentHistoryDialog).
        private void AddClientHistoryAccess()
        {
            if (DgClients == null) return;

            bool exists = DgClients.Columns
                .Any(c => (c.Header as string) == "\uD83D\uDCDC Tarix");
            if (!exists)
            {
                var tpl = new DataTemplate();
                var bf = new FrameworkElementFactory(typeof(Button));
                bf.SetValue(Button.ContentProperty, "\uD83D\uDCDC Tarix");
                bf.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
                bf.SetValue(Control.PaddingProperty, new Thickness(12, 5, 12, 5));
                bf.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
                bf.SetValue(Control.FontSizeProperty, 12.0);
                bf.SetValue(Control.FontWeightProperty, FontWeights.SemiBold);
                bf.SetValue(Control.BackgroundProperty, Hex("#1D4ED8"));
                bf.SetValue(Control.ForegroundProperty, Brushes.White);
                bf.SetValue(Control.BorderThicknessProperty, new Thickness(0));
                bf.AddHandler(Button.ClickEvent, new RoutedEventHandler(ClientHistoryBtn_Click));
                tpl.VisualTree = bf;

                DgClients.Columns.Add(new DataGridTemplateColumn
                {
                    Header = "\uD83D\uDCDC Tarix",
                    CellTemplate = tpl
                });
            }

            // Qatorga 2 marta bosilganda ham ochilsin (ikki marta ulanmasin)
            DgClients.MouseDoubleClick -= DgClients_HistoryDoubleClick;
            DgClients.MouseDoubleClick += DgClients_HistoryDoubleClick;
        }

        private void ClientHistoryBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is ClientDto c)
            {
                e.Handled = true;
                try { new ClientPaymentHistoryDialog(c) { Owner = this }.ShowDialog(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Tarixni ochishda xato: " + ex.Message, "Xato",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void DgClients_HistoryDoubleClick(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (DgClients?.SelectedItem is ClientDto c)
                    new ClientPaymentHistoryDialog(c) { Owner = this }.ShowDialog();
            }
            catch { }
        }

        // ══════════════ 3) EXCEL EKSPORT — har bo'lim ═══════════════
        private void ExportProducts()
        {
            var items = DgProducts.Items.OfType<ProductDto>().ToList();
            var headers = new List<string> { "ID", "Mahsulot nomi", "Barkod", "Blokdagi miqdor", "Stok", "Xarid narxi (blok)", "Sotuv narxi (blok)", "Sotuv narxi (dona)", "Qo'shilgan sana" };
            var rows = items.Select(p => (IList<object?>)new List<object?>
            {
                p.Id, p.Name, p.BarcodeDisplay, p.QuantityInBlock, p.StockDisplay,
                p.BuyPriceBlock, p.SellPriceBlock, p.SellPricePiece, p.CreatedDisplay
            });
            ExcelExport.Export(this, "Mahsulotlar", "Mahsulotlar", headers, rows);
        }

        private void ExportClients()
        {
            var items = DgClients.Items.OfType<ClientDto>().ToList();
            var headers = new List<string> { "ID", "Mijoz ismi", "Telefon", "Qarz (so'm)", "Holat" };
            var rows = items.Select(c => (IList<object?>)new List<object?>
            {
                c.Id, c.Name, string.IsNullOrWhiteSpace(c.Phone) ? "\u2014" : c.Phone,
                c.DebtBalance, c.HasDebt ? "Qarzdor" : "Qarzsiz"
            });
            ExcelExport.Export(this, "Mijozlar", "Mijozlar", headers, rows);
        }

        private void ExportSuppliers()
        {
            var items = DgSuppliers.Items.OfType<SupplierDto>().ToList();
            var headers = new List<string> { "ID", "Firma nomi", "Telefon", "Bizning qarz (so'm)", "Holat" };
            var rows = items.Select(s => (IList<object?>)new List<object?>
            {
                s.Id, s.Name, s.PhoneDisplay, s.DebtBalance, s.HasDebt ? "Qarz bor" : "Qarzsiz"
            });
            ExcelExport.Export(this, "Firmalar", "Firmalar", headers, rows);
        }

        private void ExportUsers()
        {
            var items = DgUsers.Items.OfType<UserDto>().ToList();
            var headers = new List<string> { "ID", "F.I.O", "Username", "Lavozim", "Holat" };
            var rows = items.Select(u => (IList<object?>)new List<object?>
            {
                u.Id, u.FullName, u.Username, RolePlain(u.Role), u.IsActive ? "Faol" : "Faol emas"
            });
            ExcelExport.Export(this, "Xodimlar", "Xodimlar", headers, rows);
        }

        private static string RolePlain(string role) => role switch
        {
            "Admin" => "Admin",
            "Accountant" => "Buxgalter",
            "Seller" => "Sotuvchi",
            "Cashier" => "Kassir",
            _ => role
        };

        private void ExportOrders()
        {
            var items = DgOrders.Items.OfType<OrderDto>().ToList();
            var headers = new List<string> { "ID", "Mijoz", "Sotuvchi", "Kassir", "Jami summa (so'm)", "To'langan (so'm)", "Qarz (so'm)", "Holat", "To'lov turi", "Sana" };
            var rows = items.Select(o => (IList<object?>)new List<object?>
            {
                o.Id, o.ClientName, o.SellerName, o.CashierName,
                o.TotalSum, o.PaidSum, o.Debt, StatusPlain(o.Status), o.PaymentType, o.CreatedAt
            });
            ExcelExport.Export(this, "Savdolar", "Savdolar", headers, rows);
        }

        private void ExportPurchases()
        {
            var items = DgPurchases.Items.OfType<PurchaseDto>().ToList();
            var headers = new List<string> { "ID", "Firma", "Mahsulot (xil)", "Jami (so'm)", "To'langan (so'm)", "Qarz (so'm)", "Holat", "To'lash muddati", "Sana" };
            var rows = items.Select(p => (IList<object?>)new List<object?>
            {
                p.Id, p.SupplierName, p.ItemCount, p.TotalSum, p.PaidSum, p.Debt,
                PurchaseStatusPlain(p.Status), p.DueDisplay, p.CreatedDisplay
            });
            ExcelExport.Export(this, "Kirimlar", "Kirimlar", headers, rows);
        }

        private static string StatusPlain(string s) => s switch
        {
            "Paid" => "To'langan",
            "Debt" => "Qarz",
            "Pending" => "Kutilmoqda",
            _ => s
        };

        private static string PurchaseStatusPlain(string s) => s switch
        {
            "Paid" => "To'langan",
            "Partial" => "Qisman",
            "Debt" => "Qarz",
            _ => s
        };
    }
}
