using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  TEZKOR SOTUV (POS) — TO'LIQ QAYTA ISHLANGAN ZAMONAVIY KO'RINISH
    //
    //  Bu fayl partial class — mavjud CashierWindow ga FAQAT qo'shimcha
    //  funksiya qo'shadi. Yuklanganda PanelScan (Tezkor sotuv) ichini
    //  butunlay yangi, zamonaviy POS UI bilan almashtiradi.
    //  Boshqa bo'limlar (Kassa, Mening sotuvlarim) UMUMAN o'zgarmaydi.
    //
    //  Yangi imkoniyatlar:
    //   • Shtrix skaner qatori DOIM faol (bo'limga kirilganda va har amaldan
    //     keyin avtomatik fokuslanadi — bosish shart emas).
    //   • Mahsulotlar KATTA, qulay kartalarda ko'rinadi.
    //   • JAMI summa juda katta va aniq ko'rinadi.
    //   • NAQD / PLASTIK to'lov turini tanlash.
    //   • Klaviaturadan: + son oshirish, − kamaytirish, Delete o'chirish
    //     (tanlangan yoki oxirgi mahsulot uchun).
    //   • Onlayn quicksell + oflayn navbat (mavjud mantiqdan foydalanadi).
    // ===================================================================
    public partial class CashierWindow
    {
        private static readonly bool _scanHookInstalled = InstallScanHook();

        private static bool InstallScanHook()
        {
            EventManager.RegisterClassHandler(
                typeof(CashierWindow),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is CashierWindow cw) { try { cw.InitScanRedesign(); } catch { } }
                }));
            return true;
        }

        private bool _scanRedesignDone;
        private string _scanPayType = "Cash";
        private ScanCartLine? _selScanLine;

        private TextBox _scanBox = null!;
        private TextBlock _scanTotalText = null!;
        private TextBlock _scanCountText = null!;
        private TextBlock _scanStatusText = null!;
        private Border _scanStatusBox = null!;
        private TextBlock _cartEmptyText = null!;
        private StackPanel _cartPanel = null!;
        private ScrollViewer _cartScroll = null!;
        private Button _btnSellNew = null!;
        private Border _bdrPayCash = null!;
        private Border _bdrPayCard = null!;

        // Ranglar (qorong'i mavzu — mavjud dizayn bilan bir xil)
        private static SolidColorBrush SB(string hex) =>
            (SolidColorBrush)(new BrushConverter().ConvertFromString(hex)!);

        private static readonly SolidColorBrush CardBg = SB("#131D33");
        private static readonly SolidColorBrush CardBgSel = SB("#1B2C46");
        private static readonly SolidColorBrush BorderCol = SB("#1F2A44");
        private static readonly SolidColorBrush InsetBg = SB("#0B1322");
        private static readonly SolidColorBrush TextPrimary = SB("#F8FAFC");
        private static readonly SolidColorBrush TextSecondary = SB("#94A3B8");
        private static readonly SolidColorBrush TextMuted = SB("#64748B");
        private static readonly SolidColorBrush Gold = SB("#F59E0B");
        private static readonly SolidColorBrush GoldLight = SB("#FCD34D");
        private static readonly SolidColorBrush Green = SB("#34D399");
        private static readonly SolidColorBrush GreenDeep = SB("#16A34A");
        private static readonly SolidColorBrush Blue = SB("#3B82F6");
        private static readonly SolidColorBrush BlueLight = SB("#38BDF8");
        private static readonly SolidColorBrush Red = SB("#F87171");

        private void InitScanRedesign()
        {
            if (_scanRedesignDone) return;
            if (PanelScan == null) return;
            _scanRedesignDone = true;

            // Eski klaviatura (+/-) ishlovchisini olib tashlaymiz — o'rniga
            // to'liqroq (Delete ham) yangi ishlovchi qo'yamiz.
            try { this.PreviewKeyDown -= CashierWindow_PreviewKeyDown; } catch { }
            this.PreviewKeyDown += ScanRedesign_PreviewKeyDown;

            BuildScanUi();

            // Bo'lim ko'rinsa — skaner qatorini avtomatik fokuslaymiz va yangilaymiz.
            PanelScan.IsVisibleChanged += (_, __) =>
            {
                if (PanelScan.Visibility == Visibility.Visible)
                {
                    UpdateScanUiNew();
                    Dispatcher.BeginInvoke(new Action(FocusScanBox), DispatcherPriority.Loaded);
                }
            };

            UpdateScanUiNew();
        }

        private void BuildScanUi()
        {
            PanelScan.Children.Clear();
            PanelScan.ColumnDefinitions.Clear();
            PanelScan.RowDefinitions.Clear();

            PanelScan.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            PanelScan.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            PanelScan.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(440) });

            // ============ CHAP TARAF ============
            var left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(left, 0);

            // Bo'sh joyga bosilsa — skaner qatoriga fokus qaytadi.
            left.PreviewMouseDown += (_, e) =>
            {
                var d = e.OriginalSource as DependencyObject;
                if (FindAncestor<Button>(d) == null && FindAncestor<TextBox>(d) == null)
                    Dispatcher.BeginInvoke(new Action(FocusScanBox), DispatcherPriority.Input);
            };

            // ---- Skaner kartasi ----
            var scanCard = MakeCard();
            scanCard.Margin = new Thickness(0, 0, 0, 16);
            Grid.SetRow(scanCard, 0);
            var scanStack = new StackPanel();

            scanStack.Children.Add(MiniLabel("\uD83D\uDCF7  MAHSULOTNI SKANER QILING"));

            var scanRow = new Grid();
            scanRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scanRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _scanBox = new TextBox
            {
                Height = 62,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Tag = "\uD83D\uDD16  Shtrix-kodni o'qiting yoki kiriting..."
            };
            try { _scanBox.Style = (Style)FindResource("DarkTextBox"); } catch { }
            _scanBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    _ = ScanAddAsync(_scanBox.Text);
                    e.Handled = true;
                }
            };
            Grid.SetColumn(_scanBox, 0);

            var btnSearch = new Button
            {
                Content = "\uD83D\uDD0E  Qidirish",
                Height = 62,
                MinWidth = 140,
                Margin = new Thickness(10, 0, 0, 0),
                FontSize = 15
            };
            try { btnSearch.Style = (Style)FindResource("BlueButton"); } catch { }
            btnSearch.Click += (_, __) => _ = ScanAddAsync(_scanBox.Text);
            Grid.SetColumn(btnSearch, 1);

            scanRow.Children.Add(_scanBox);
            scanRow.Children.Add(btnSearch);
            scanStack.Children.Add(scanRow);

            scanStack.Children.Add(new TextBlock
            {
                Text = "\u2328\uFE0F  Skaner doim faol \u2014 bosish shart emas.  +  son oshirish,  \u2212  kamaytirish,  Delete  o'chirish.",
                FontSize = 12,
                Foreground = TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 10, 0, 0)
            });

            _scanStatusBox = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 12, 0, 0),
                BorderThickness = new Thickness(1.2),
                Visibility = Visibility.Collapsed
            };
            _scanStatusText = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            _scanStatusBox.Child = _scanStatusText;
            scanStack.Children.Add(_scanStatusBox);

            scanCard.Child = scanStack;
            left.Children.Add(scanCard);

            // ---- Savat kartasi ----
            var cartCard = MakeCard();
            Grid.SetRow(cartCard, 1);
            var cartDock = new DockPanel();

            var cartHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(cartHeader, Dock.Top);
            var headLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headLeft.Children.Add(new TextBlock
            {
                Text = "\uD83D\uDED2  SAVAT",
                FontSize = 13, FontWeight = FontWeights.Bold, Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            _scanCountText = new TextBlock
            {
                Text = "", FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = GoldLight, Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            headLeft.Children.Add(_scanCountText);
            cartHeader.Children.Add(headLeft);

            var btnClear = new Button
            {
                Content = "\uD83D\uDDD1  Tozalash",
                HorizontalAlignment = HorizontalAlignment.Right,
                Height = 30, Padding = new Thickness(12, 0, 12, 0),
                BorderBrush = BorderCol, BorderThickness = new Thickness(1), FontSize = 12
            };
            try { btnClear.Style = (Style)FindResource("GhostButton"); } catch { }
            btnClear.Click += (_, __) => ClearCartNew();
            cartHeader.Children.Add(btnClear);
            cartDock.Children.Add(cartHeader);

            _cartEmptyText = new TextBlock
            {
                Text = "Savat bo'sh. Mahsulotni skaner qilib qo'shing.",
                FontSize = 14, Foreground = TextMuted,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 50, 0, 0)
            };
            DockPanel.SetDock(_cartEmptyText, Dock.Top);
            cartDock.Children.Add(_cartEmptyText);

            _cartPanel = new StackPanel();
            _cartScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _cartPanel
            };
            cartDock.Children.Add(_cartScroll);

            cartCard.Child = cartDock;
            left.Children.Add(cartCard);

            PanelScan.Children.Add(left);

            // ============ O'NG TARAF (TO'LOV) ============
            var right = MakeCard();
            right.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(right, 2);
            var rs = new StackPanel();

            rs.Children.Add(MiniLabel("\uD83D\uDCB0  JAMI SUMMA"));
            _scanTotalText = new TextBlock
            {
                Text = "0 so'm",
                FontSize = 54, FontWeight = FontWeights.Black,
                Foreground = GoldLight, Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            rs.Children.Add(_scanTotalText);

            rs.Children.Add(new Border { Height = 1, Background = BorderCol, Margin = new Thickness(0, 18, 0, 16) });

            rs.Children.Add(MiniLabel("\uD83D\uDCB3  TO'LOV TURI"));
            var payGrid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            payGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            payGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            payGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _bdrPayCash = MakePayOption("\uD83D\uDCB5", "NAQD", Green);
            _bdrPayCash.MouseLeftButtonDown += (_, __) => SetScanPayType("Cash");
            Grid.SetColumn(_bdrPayCash, 0);
            _bdrPayCard = MakePayOption("\uD83D\uDCB3", "PLASTIK", BlueLight);
            _bdrPayCard.MouseLeftButtonDown += (_, __) => SetScanPayType("Card");
            Grid.SetColumn(_bdrPayCard, 2);
            payGrid.Children.Add(_bdrPayCash);
            payGrid.Children.Add(_bdrPayCard);
            rs.Children.Add(payGrid);

            _btnSellNew = new Button
            {
                Content = "\uD83D\uDCB5  SOTISH (NAQD)",
                Height = 68, FontSize = 18, IsEnabled = false
            };
            try { _btnSellNew.Style = (Style)FindResource("GreenButton"); } catch { }
            _btnSellNew.Click += async (_, __) => await ScanSellNew();
            rs.Children.Add(_btnSellNew);

            rs.Children.Add(new TextBlock
            {
                Text = "Naqd xaridorga to'g'ridan-to'g'ri sotuv. Chek avtomatik chiqadi.",
                FontSize = 12, Foreground = TextSecondary,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0)
            });

            right.Child = rs;
            PanelScan.Children.Add(right);

            SetScanPayType("Cash");
        }

        // ---- Yordamchi UI quruvchilar ----
        private Border MakeCard()
        {
            var b = new Border
            {
                Background = CardBg,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20)
            };
            try { b.Effect = (System.Windows.Media.Effects.Effect)FindResource("SoftShadow"); } catch { }
            return b;
        }

        private TextBlock MiniLabel(string text) => new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSecondary,
            Margin = new Thickness(0, 0, 0, 8)
        };

        private Border MakePayOption(string icon, string label, Brush accent)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6, 16, 6, 16),
                Cursor = Cursors.Hand,
                Background = SB("#0D1A26"),
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(2)
            };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = icon, FontSize = 24, Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, Tag = "lbl" });
            b.Child = sp;
            return b;
        }

        // ---- Fokus ----
        private void FocusScanBox()
        {
            try { if (_scanBox != null) { _scanBox.Focus(); Keyboard.Focus(_scanBox); } } catch { }
        }

        private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
        {
            while (d != null)
            {
                if (d is T t) return t;
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        private static void PlayScanSound(bool ok)
        {
            try { if (ok) System.Media.SystemSounds.Asterisk.Play(); else System.Media.SystemSounds.Hand.Play(); }
            catch { }
        }

        private void SetScanPayType(string t)
        {
            _scanPayType = t == "Card" ? "Card" : "Cash";
            bool cash = _scanPayType == "Cash";

            _bdrPayCash.Background = cash ? SB("#0D2A1A") : SB("#0D1A26");
            _bdrPayCash.BorderBrush = cash ? GreenDeep : BorderCol;
            _bdrPayCard.Background = !cash ? SB("#0D1A2A") : SB("#0D1A26");
            _bdrPayCard.BorderBrush = !cash ? Blue : BorderCol;

            _btnSellNew.Content = cash ? "\uD83D\uDCB5  SOTISH (NAQD)" : "\uD83D\uDCB3  SOTISH (PLASTIK)";
            FocusScanBox();
        }

        // ---- Status ----
        private void ScanStatusNew(string text, bool ok)
        {
            _scanStatusText.Text = text;
            _scanStatusText.Foreground = ok ? Green : Red;
            _scanStatusBox.Background = ok ? SB("#0D2A1A") : SB("#2A0D0D");
            _scanStatusBox.BorderBrush = ok ? GreenDeep : Red;
            _scanStatusBox.Visibility = Visibility.Visible;
        }

        // ---- Skaner qo'shish ----
        private async Task ScanAddAsync(string? raw)
        {
            var code = (raw ?? "").Trim();
            _scanBox.Clear();
            FocusScanBox();
            if (code.Length == 0) return;

            ProductDto? product = null;
            try { product = await ResolveProductAsync(code); } catch { }

            if (product == null)
            {
                ScanStatusNew($"\u274C  Bu mahsulot topilmadi  (kod: {code})", false);
                PlayScanSound(false);
                return;
            }

            var line = _scanCart.FirstOrDefault(l => l.Product.Id == product.Id);
            int inCart = line?.Quantity ?? 0;
            if (product.TotalPieces <= inCart)
            {
                ScanStatusNew($"\u26A0\uFE0F  '{product.Name}' \u2014 stok yetarli emas (qoldiq: {product.TotalPieces})", false);
                PlayScanSound(false);
                return;
            }

            if (line != null) line.Quantity += 1;
            else { line = new ScanCartLine { Product = product, Quantity = 1 }; _scanCart.Add(line); }

            _selScanLine = line;
            ScanStatusNew($"\u2705  {product.Name}  \u2014  {product.SellPricePiece:N0} so'm (dona)", true);
            PlayScanSound(true);
            UpdateScanUiNew();
            try { _cartScroll.ScrollToBottom(); } catch { }
            FocusScanBox();
        }

        private void AdjustQtyNew(ScanCartLine line, int delta)
        {
            if (line == null) return;
            if (delta > 0)
            {
                if (line.Quantity >= line.MaxStock)
                {
                    ScanStatusNew($"\u26A0\uFE0F  '{line.Name}' \u2014 stok yetarli emas (qoldiq: {line.MaxStock})", false);
                    return;
                }
                line.Quantity += 1;
            }
            else
            {
                if (line.Quantity <= 1) { _scanCart.Remove(line); if (_selScanLine == line) _selScanLine = null; }
                else line.Quantity -= 1;
            }
            UpdateScanUiNew();
            FocusScanBox();
        }

        private void RemoveLineNew(ScanCartLine line)
        {
            if (line == null) return;
            _scanCart.Remove(line);
            if (_selScanLine == line) _selScanLine = null;
            UpdateScanUiNew();
            FocusScanBox();
        }

        private void ClearCartNew()
        {
            _scanCart.Clear();
            _selScanLine = null;
            UpdateScanUiNew();
            FocusScanBox();
        }

        private void SelectScanLine(ScanCartLine line)
        {
            _selScanLine = line;
            RebuildCart();
            FocusScanBox();
        }

        private void UpdateScanUiNew()
        {
            if (_scanTotalText == null) return;
            double total = _scanCart.Sum(l => l.LineTotal);
            _scanTotalText.Text = $"{total:N0} so'm";
            int kinds = _scanCart.Count;
            int pieces = _scanCart.Sum(l => l.Quantity);
            _scanCountText.Text = kinds == 0 ? "" : $"{kinds} xil \u2022 {pieces} dona";
            _btnSellNew.IsEnabled = kinds > 0;
            _cartEmptyText.Visibility = kinds == 0 ? Visibility.Visible : Visibility.Collapsed;
            RebuildCart();
        }

        private void RebuildCart()
        {
            if (_cartPanel == null) return;
            _cartPanel.Children.Clear();

            foreach (var line in _scanCart)
            {
                bool sel = ReferenceEquals(line, _selScanLine);
                var card = new Border
                {
                    Background = sel ? CardBgSel : CardBg,
                    BorderBrush = sel ? Gold : BorderCol,
                    BorderThickness = new Thickness(sel ? 2 : 1.5),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14, 12, 14, 12),
                    Margin = new Thickness(0, 0, 0, 10),
                    Cursor = Cursors.Hand
                };
                var capture = line;
                card.MouseLeftButtonDown += (_, __) => SelectScanLine(capture);

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // Nom + narx
                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = line.Name,
                    FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextPrimary,
                    TextWrapping = TextWrapping.Wrap
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"{line.UnitPrice:N0} so'm/dona  \u2022  omborda: {line.MaxStock}",
                    FontSize = 12, Foreground = TextSecondary, Margin = new Thickness(0, 3, 0, 0)
                });
                Grid.SetColumn(info, 0);
                g.Children.Add(info);

                // Miqdor boshqaruvi
                var qtyRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
                var minus = MakeMiniButton("\u2212", "RedButton");
                minus.Click += (_, __) => AdjustQtyNew(capture, -1);
                var qty = new TextBlock
                {
                    Text = line.Quantity.ToString(),
                    MinWidth = 46, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.Bold, FontSize = 18, Foreground = TextPrimary
                };
                var plus = MakeMiniButton("+", "GoldButton");
                plus.Click += (_, __) => AdjustQtyNew(capture, +1);
                qtyRow.Children.Add(minus);
                qtyRow.Children.Add(qty);
                qtyRow.Children.Add(plus);
                Grid.SetColumn(qtyRow, 1);
                g.Children.Add(qtyRow);

                // Qator jami
                var lineTotal = new TextBlock
                {
                    Text = $"{line.LineTotal:N0}",
                    FontSize = 18, FontWeight = FontWeights.Bold, Foreground = GoldLight,
                    VerticalAlignment = VerticalAlignment.Center, MinWidth = 90,
                    TextAlignment = TextAlignment.Right, Margin = new Thickness(6, 0, 10, 0)
                };
                Grid.SetColumn(lineTotal, 2);
                g.Children.Add(lineTotal);

                // O'chirish
                var del = MakeMiniButton("\uD83D\uDDD1", "RedButton");
                del.Click += (_, __) => RemoveLineNew(capture);
                Grid.SetColumn(del, 3);
                g.Children.Add(del);

                card.Child = g;
                _cartPanel.Children.Add(card);
            }
        }

        private Button MakeMiniButton(string content, string styleKey)
        {
            var b = new Button
            {
                Content = content,
                Width = 38, Height = 36, FontSize = 17, Padding = new Thickness(0),
                Margin = new Thickness(2, 0, 2, 0)
            };
            try { b.Style = (Style)FindResource(styleKey); } catch { }
            return b;
        }

        // ---- Klaviatura: + / − / Delete ----
        private void ScanRedesign_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (PanelScan == null || PanelScan.Visibility != Visibility.Visible) return;

                bool plus = e.Key == Key.Add || e.Key == Key.OemPlus;
                bool minus = e.Key == Key.Subtract || e.Key == Key.OemMinus;
                bool del = e.Key == Key.Delete;
                if (!plus && !minus && !del) return;

                // OemPlus/OemMinus/Delete faqat qidiruv qatori bo'sh bo'lsa
                // (kod yozayotganda xalaqit bermaslik uchun). Numpad +/- doim.
                bool numpad = e.Key == Key.Add || e.Key == Key.Subtract;
                bool boxEmpty = string.IsNullOrEmpty(_scanBox?.Text);
                if (!numpad && !boxEmpty) return;

                if (_scanCart.Count == 0) return;

                var line = (_selScanLine != null && _scanCart.Contains(_selScanLine))
                    ? _selScanLine : _scanCart.LastOrDefault();
                if (line == null) return;

                _selScanLine = line;
                if (plus) AdjustQtyNew(line, +1);
                else if (minus) AdjustQtyNew(line, -1);
                else if (del) RemoveLineNew(line);

                e.Handled = true;
            }
            catch { }
        }

        // ---- Sotish ----
        private async Task ScanSellNew()
        {
            if (_scanCart.Count == 0) return;
            double total = _scanCart.Sum(l => l.LineTotal);

            _btnSellNew.IsEnabled = false;
            var oldContent = _btnSellNew.Content;
            _btnSellNew.Content = "\u23F3  Sotilmoqda...";
            try
            {
                if (!ConnectionManager.IsOnline)
                {
                    ScanOfflineSellNew(total);
                    return;
                }

                var body = new
                {
                    CashierId = _currentUser.Id,
                    PaymentType = _scanPayType,
                    CashAmount = _scanPayType == "Card" ? 0 : total,
                    CardAmount = _scanPayType == "Card" ? total : 0,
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
                    if (order != null) ShowReceipt(order, total, 0, 0, _scanPayType, 0);
                    _scanCart.Clear();
                    _selScanLine = null;
                    UpdateScanUiNew();
                    ScanStatusNew("\u2705  Sotuv yakunlandi. Keyingi mahsulotni skaner qiling.", true);
                }
                else if (status == -1)
                {
                    ScanOfflineSellNew(total);
                }
                else
                {
                    MessageBox.Show(string.IsNullOrWhiteSpace(respBody) ? "Sotuvda xatolik." : respBody,
                        "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Server xatosi: {ex.Message}", "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _btnSellNew.Content = oldContent;
                _btnSellNew.IsEnabled = _scanCart.Count > 0;
                FocusScanBox();
            }
        }

        // Server yo'q paytida sotuvni mahalliy navbatga yozadi va chek chiqaradi.
        private void ScanOfflineSellNew(double total)
        {
            var order = new OrderDto
            {
                Id = 0,
                Cashier = _currentUser,
                TotalSum = total,
                PaidSum = total,
                Status = "Paid",
                PaymentType = _scanPayType,
                CashAmount = _scanPayType == "Card" ? 0 : total,
                CardAmount = _scanPayType == "Card" ? total : 0,
                CreatedAt = DateTime.Now,
                Items = _scanCart.Select(l => new OrderItemDto
                {
                    ProductId = l.Product.Id,
                    Product = l.Product,
                    Quantity = l.Quantity,
                    Price = l.UnitPrice
                }).ToList()
            };

            var sale = new OfflineSale
            {
                OperationId = Guid.NewGuid().ToString("N"),
                CashierId = _currentUser.Id,
                PaymentType = _scanPayType,
                CashAmount = order.CashAmount,
                CardAmount = order.CardAmount,
                CreatedAt = DateTime.UtcNow,
                Items = _scanCart.Select(l => new OfflineSaleItem
                {
                    ProductId = l.Product.Id,
                    Name = l.Product.Name,
                    Quantity = l.Quantity,
                    Price = l.UnitPrice
                }).ToList()
            };

            OfflineStore.EnqueueSale(sale);
            foreach (var it in sale.Items)
                OfflineStore.AdjustCachedStock(it.ProductId, -it.Quantity);

            ShowReceipt(order, total, 0, 0, _scanPayType, 0);

            _scanCart.Clear();
            _selScanLine = null;
            UpdateScanUiNew();
            ScanStatusNew("\u2705  Oflayn sotuv saqlandi. Server tiklangach avtomatik yuboriladi.", true);
        }
    }
}
