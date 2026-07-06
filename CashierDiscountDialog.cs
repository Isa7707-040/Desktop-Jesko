using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // Kassir uchun chegirma (skidka) oynasi.
    // Har bir mahsulot uchun foiz (%) YOKI yangi dona narxini kiritish mumkin.
    // Biri o'zgarsa — ikkinchisi avtomatik hisoblanadi. Pastda umumiy chegirma
    // va yangi jami ko'rinadi. Saqlangach NewTotal yangi yakuniy summani beradi.
    public class CashierDiscountDialog : Window
    {
        public double NewTotal { get; private set; }

        private readonly List<Line> _lines = new();
        private TextBlock _txtOrig = null!;
        private TextBlock _txtDisc = null!;
        private TextBlock _txtNew = null!;

        private static readonly Brush BgBrush      = new SolidColorBrush(Color.FromRgb(0x0B, 0x11, 0x20));
        private static readonly Brush CardBrush    = new SolidColorBrush(Color.FromRgb(0x0D, 0x1A, 0x26));
        private static readonly Brush BorderBrushC = new SolidColorBrush(Color.FromRgb(0x1F, 0x2A, 0x44));
        private static readonly Brush MutedBrush   = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        private static readonly Brush GreenBrush   = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
        private static readonly Brush InputBg      = new SolidColorBrush(Color.FromRgb(0x10, 0x1A, 0x2C));

        private class Line
        {
            public string Name = "";
            public double OrigUnit;
            public int Qty;
            public double NewUnit;
            public TextBox PctBox = null!;
            public TextBox PriceBox = null!;
            public TextBlock LineTotalText = null!;
            public bool Updating;
            public double OrigLineTotal => OrigUnit * Qty;
            public double NewLineTotal => NewUnit * Qty;
        }

        public CashierDiscountDialog(OrderDto order)
        {
            Title = $"Skidka — Buyurtma #{order.Id}";
            Width = 580;
            Height = 660;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = BgBrush;

            var root = new DockPanel { Margin = new Thickness(18) };

            // Sarlavha
            var header = new TextBlock
            {
                Text = "🏷  Skidka qilish",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var sub = new TextBlock
            {
                Text = "Har bir mahsulot uchun foiz (%) yoki yangi dona narxini kiriting. Biri yozilsa, ikkinchisi avtomatik hisoblanadi.",
                FontSize = 12,
                Foreground = MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(sub, Dock.Top);
            root.Children.Add(sub);

            // Pastki panel (xulosa + tugmalar)
            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            _txtOrig = SummaryRow(bottom, "Chegirmagacha:", MutedBrush);
            _txtDisc = SummaryRow(bottom, "Umumiy chegirma:", GreenBrush);
            _txtNew  = SummaryRow(bottom, "Yangi jami:", Brushes.White, 18, true);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            var btnSave = new Button
            {
                Content = "✅  Saqlash",
                Width = 150,
                Height = 42,
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            btnSave.Click += (_, _) =>
            {
                NewTotal = Math.Round(_lines.Sum(l => l.NewLineTotal));
                DialogResult = true;
            };
            var btnCancel = new Button
            {
                Content = "Bekor qilish",
                Width = 120,
                Height = 42,
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnCancel.Click += (_, _) => DialogResult = false;
            btnPanel.Children.Add(btnSave);
            btnPanel.Children.Add(btnCancel);
            bottom.Children.Add(btnPanel);
            root.Children.Add(bottom);

            // Mahsulotlar ro'yxati (scroll)
            var listPanel = new StackPanel();
            foreach (var it in order.Items)
            {
                var line = new Line
                {
                    Name = it.Product?.Name ?? $"#{it.ProductId}",
                    OrigUnit = it.Price,
                    Qty = it.Quantity,
                    NewUnit = it.Price
                };
                listPanel.Children.Add(BuildLineCard(line));
                _lines.Add(line);
            }
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = listPanel
            };
            root.Children.Add(scroll);

            Content = root;
            Recalc();
        }

        private TextBlock SummaryRow(Panel parent, string label, Brush valueColor, double size = 13, bool bold = false)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = new TextBlock
            {
                Text = label,
                FontSize = size,
                Foreground = MutedBrush,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
            };
            var v = new TextBlock
            {
                FontSize = size,
                Foreground = valueColor,
                TextAlignment = TextAlignment.Right,
                FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold
            };
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
            parent.Children.Add(g);
            return v;
        }

        private Border BuildLineCard(Line line)
        {
            var card = new Border
            {
                Background = CardBrush,
                BorderBrush = BorderBrushC,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = line.Name,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"{line.Qty} dona × {line.OrigUnit:N0} so'm = {line.OrigLineTotal:N0} so'm",
                FontSize = 12,
                Foreground = MutedBrush,
                Margin = new Thickness(0, 2, 0, 8)
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            var pctPanel = new StackPanel();
            pctPanel.Children.Add(new TextBlock { Text = "% chegirma", FontSize = 11, Foreground = MutedBrush, Margin = new Thickness(0, 0, 0, 2) });
            line.PctBox = MakeInput("0");
            pctPanel.Children.Add(line.PctBox);
            Grid.SetColumn(pctPanel, 0);

            var pricePanel = new StackPanel();
            pricePanel.Children.Add(new TextBlock { Text = "Yangi dona narxi", FontSize = 11, Foreground = MutedBrush, Margin = new Thickness(0, 0, 0, 2) });
            line.PriceBox = MakeInput(line.OrigUnit.ToString("F0", CultureInfo.InvariantCulture));
            pricePanel.Children.Add(line.PriceBox);
            Grid.SetColumn(pricePanel, 2);

            grid.Children.Add(pctPanel);
            grid.Children.Add(pricePanel);
            sp.Children.Add(grid);

            line.LineTotalText = new TextBlock
            {
                Text = $"Yangi: {line.NewLineTotal:N0} so'm",
                FontSize = 12,
                Foreground = GreenBrush,
                TextAlignment = TextAlignment.Right,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            };
            sp.Children.Add(line.LineTotalText);

            // Foiz kiritilsa — narx avtomatik hisoblanadi
            line.PctBox.TextChanged += (_, _) =>
            {
                if (line.Updating) return;
                line.Updating = true;
                double pct = ParseNum(line.PctBox.Text);
                if (pct < 0) pct = 0;
                if (pct > 100) { pct = 100; line.PctBox.Text = "100"; }
                line.NewUnit = Math.Round(line.OrigUnit * (1 - pct / 100));
                line.PriceBox.Text = line.NewUnit.ToString("F0", CultureInfo.InvariantCulture);
                line.Updating = false;
                UpdateLine(line);
            };
            // Narx kiritilsa — foiz avtomatik hisoblanadi
            line.PriceBox.TextChanged += (_, _) =>
            {
                if (line.Updating) return;
                line.Updating = true;
                double price = ParseNum(line.PriceBox.Text);
                if (price < 0) price = 0;
                if (price > line.OrigUnit) { price = line.OrigUnit; line.PriceBox.Text = price.ToString("F0", CultureInfo.InvariantCulture); }
                line.NewUnit = price;
                double pct = line.OrigUnit > 0.5 ? (1 - price / line.OrigUnit) * 100 : 0;
                line.PctBox.Text = pct.ToString("0.#", CultureInfo.InvariantCulture);
                line.Updating = false;
                UpdateLine(line);
            };

            card.Child = sp;
            return card;
        }

        private void UpdateLine(Line line)
        {
            line.LineTotalText.Text = $"Yangi: {line.NewLineTotal:N0} so'm";
            Recalc();
        }

        private void Recalc()
        {
            double orig = _lines.Sum(l => l.OrigLineTotal);
            double newT = _lines.Sum(l => l.NewLineTotal);
            double disc = orig - newT;
            double pct = orig > 0.5 ? disc / orig * 100 : 0;
            _txtOrig.Text = $"{orig:N0} so'm";
            _txtDisc.Text = $"-{disc:N0} so'm  ({pct:0.#}%)";
            _txtNew.Text = $"{newT:N0} so'm";
        }

        private TextBox MakeInput(string text)
        {
            return new TextBox
            {
                Text = text,
                FontSize = 14,
                Padding = new Thickness(8, 6, 8, 6),
                Background = InputBg,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = BorderBrushC,
                BorderThickness = new Thickness(1)
            };
        }

        private static double ParseNum(string? s)
        {
            var raw = (s ?? "").Replace(" ", "").Replace(",", "");
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }
    }
}