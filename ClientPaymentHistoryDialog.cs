using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StoreSystem.Desktop
{
    // ═══════════════════════════════════════════════════════════
    //  CLIENT PAYMENT HISTORY DIALOG  —  Mijozning BARCHA to'lovlari tarixi
    //  Faqat KO'RISH (read-only). Firma tarixi (SupplierHistoryDialog) kabi,
    //  endi mijoz uchun ham: qarz tugagan (0) bo'lsa ham butun tarix ko'rinadi.
    //  Server: GET api/Clients/{id}/payments  ->  List<DebtPaymentDto>
    // ═══════════════════════════════════════════════════════════
    public class ClientPaymentHistoryDialog : Window
    {
        private readonly ClientDto _client;
        private readonly StackPanel _historyPanel;
        private readonly TextBlock _totalPaid;

        public ClientPaymentHistoryDialog(ClientDto client)
        {
            _client = client;
            var body = DialogKit.BuildShell(this, "\uD83D\uDCDC", $"To'lovlar tarixi — {client.Name}", 520);

            // ── Mijoz haqida qisqa ma'lumot (telefon + joriy qarz) ──
            var infoRow = new Grid { Margin = new Thickness(0, 2, 0, 6) };
            infoRow.ColumnDefinitions.Add(new ColumnDefinition());
            infoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            infoRow.ColumnDefinitions.Add(new ColumnDefinition());

            var phoneCard = DialogKit.InfoCard("\uD83D\uDCDE", "TELEFON",
                string.IsNullOrWhiteSpace(client.Phone) ? "—" : client.Phone!, DialogKit.TextPrimary);
            Grid.SetColumn(phoneCard, 0); infoRow.Children.Add(phoneCard);

            var debtCard = DialogKit.InfoCard("\u26A0\uFE0F", "JORIY QARZ",
                $"{client.DebtBalance:N0} so'm",
                client.HasDebt ? DialogKit.Red : DialogKit.GreenHover);
            Grid.SetColumn(debtCard, 2); infoRow.Children.Add(debtCard);
            body.Children.Add(infoRow);

            // ── Jami to'langan summa ──
            var totalCard = new Border
            {
                Background = DialogKit.InfoBg,
                BorderBrush = DialogKit.Border2,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 12, 18, 12),
                Margin = new Thickness(0, 6, 0, 6)
            };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.Children.Add(new TextBlock
            {
                Text = "Jami to'langan (qabul qilingan)",
                FontSize = 13,
                Foreground = DialogKit.TextSecond,
                VerticalAlignment = VerticalAlignment.Center
            });
            _totalPaid = new TextBlock
            {
                Text = "—",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = DialogKit.GreenHover,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_totalPaid, 1);
            tg.Children.Add(_totalPaid);
            totalCard.Child = tg;
            body.Children.Add(totalCard);

            // ── To'lovlar tarixi ro'yxati ──
            body.Children.Add(DialogKit.Label("TO'LOVLAR TARIXI (barcha to'langan pullar)"));
            _historyPanel = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 360,
                Content = _historyPanel
            };
            _historyPanel.Children.Add(new TextBlock
            {
                Text = "Yuklanmoqda...",
                FontSize = 12,
                Foreground = DialogKit.TextMuted,
                Margin = new Thickness(2, 4, 0, 0)
            });
            body.Children.Add(scroll);

            // ── Yopish ──
            var close = DialogKit.GoldButton("Yopish", 130, 44);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 16, 0, 0);
            close.Click += (_, _) => { DialogResult = true; Close(); };
            body.Children.Add(close);

            Loaded += async (_, _) => await LoadHistoryAsync();
        }

        private async Task LoadHistoryAsync()
        {
            var list = await ApiClient.GetAsync<List<DebtPaymentDto>>(
                $"api/Clients/{_client.Id}/payments") ?? new();

            _historyPanel.Children.Clear();
            _totalPaid.Text = $"{list.Sum(p => p.Amount):N0} so'm";

            if (list.Count == 0)
            {
                _historyPanel.Children.Add(new TextBlock
                {
                    Text = "Hozircha to'lovlar yo'q.",
                    FontSize = 12,
                    Foreground = DialogKit.TextMuted,
                    Margin = new Thickness(2, 4, 0, 0)
                });
                return;
            }

            foreach (var p in list)
            {
                var rowBd = new Border
                {
                    Background = DialogKit.Dark0F,
                    BorderBrush = DialogKit.Border2,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock
                {
                    Text = $"+ {p.AmountDisplay}",
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = DialogKit.GreenHover
                });
                left.Children.Add(new TextBlock
                {
                    Text = p.DateDisplay,
                    FontSize = 11,
                    Foreground = DialogKit.TextMuted
                });
                if (p.HasNote)
                {
                    left.Children.Add(new TextBlock
                    {
                        Text = "\uD83D\uDCDD " + p.NoteDisplay,
                        FontSize = 11,
                        Foreground = DialogKit.TextSecond,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 8, 0)
                    });
                }
                Grid.SetColumn(left, 0);
                g.Children.Add(left);

                var right = new TextBlock
                {
                    Text = $"Qoldiq: {p.RemainingDisplay}",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.RemainingAfter > 0.01 ? DialogKit.Red : DialogKit.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(right, 1);
                g.Children.Add(right);

                rowBd.Child = g;
                _historyPanel.Children.Add(rowBd);
            }
        }
    }
}
