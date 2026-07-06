using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace StoreSystem.Desktop
{
    // ════════════════════════════════════════════════════════════
    //  REVIZIYA (INVENTARIZATSIYA) DTO va VM modellari.
    //  Server: RevisionsController javoblariga mos (PascalCase).
    // ════════════════════════════════════════════════════════════

    // ── Reviziya tarixi qatori (ro'yxat) ──
    public class RevisionSummaryDto
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string CreatedByName { get; set; } = "";
        public string Status { get; set; } = "Draft";
        public string? Note { get; set; }
        public int TotalItems { get; set; }
        public int CountedItems { get; set; }
        public int ShortageCount { get; set; }
        public int SurplusCount { get; set; }
        public double ShortageValue { get; set; }
        public double SurplusValue { get; set; }
        public double NetValue { get; set; }

        public string DateDisplay => CreatedAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public string StatusBadge => Status == "Completed" ? "\u2705 Yakunlangan" : "\u270F\uFE0F Ochiq (draft)";
        public string CountedDisplay => $"{CountedItems} / {TotalItems}";
        public string CreatedByDisplay => string.IsNullOrWhiteSpace(CreatedByName) ? "\u2014" : CreatedByName;
        public string ShortageDisplay => ShortageValue > 0.5 ? $"-{ShortageValue:N0} so'm" : "\u2014";
        public string SurplusDisplay => SurplusValue > 0.5 ? $"+{SurplusValue:N0} so'm" : "\u2014";
    }

    // ── Reviziya bitta qatori (detal) ──
    public class RevisionItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "dona";
        public int QuantityInBlock { get; set; } = 1;
        public int SystemQty { get; set; }
        public int CountedQty { get; set; }
        public bool IsCounted { get; set; }
        public double BuyPriceBlock { get; set; }
        public int Difference { get; set; }
        public double DiffValue { get; set; }
    }

    public class RevisionDetailDto
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string CreatedByName { get; set; } = "";
        public int? CreatedByUserId { get; set; }
        public string Status { get; set; } = "Draft";
        public string? Note { get; set; }
        public List<RevisionItemDto> Items { get; set; } = new();
        public int TotalItems { get; set; }
        public int CountedItems { get; set; }

        public string DateDisplay => CreatedAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public string CompletedDisplay => CompletedAt.HasValue ? CompletedAt.Value.ToLocalTime().ToString("dd.MM.yyyy  HH:mm") : "\u2014";
    }

    public class RevisionStatsDto
    {
        public int TotalRevisions { get; set; }
        public int Completed { get; set; }
        public int Drafts { get; set; }
        public DateTime? LastDate { get; set; }
        public double TotalShortageValue { get; set; }
        public double TotalSurplusValue { get; set; }
    }

    // ── Grid ichida tahrirlanadigan VM (sanoq kiritish uchun) ──
    public class RevisionItemVM : INotifyPropertyChanged
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "dona";
        public int QuantityInBlock { get; set; } = 1;
        public int SystemQty { get; set; }
        public double BuyPriceBlock { get; set; }

        private int _countedQty;
        public int CountedQty
        {
            get => _countedQty;
            set
            {
                if (_countedQty == value) return;
                _countedQty = value;
                IsCounted = true;
                Raise(nameof(CountedQty));
                Raise(nameof(Difference));
                Raise(nameof(DiffDisplay));
                Raise(nameof(DiffValueDisplay));
                Raise(nameof(StatusBadge));
            }
        }

        public bool IsCounted { get; set; }

        public int Difference => CountedQty - SystemQty;
        private double PiecePrice => QuantityInBlock > 0 ? BuyPriceBlock / QuantityInBlock : BuyPriceBlock;
        public double DiffValueRaw => Difference * PiecePrice;

        public string SystemDisplay => SystemQty.ToString();
        public string DiffDisplay
        {
            get
            {
                int d = Difference;
                return d == 0 ? "0" : (d > 0 ? "+" : "") + d.ToString();
            }
        }
        public string DiffValueDisplay
        {
            get
            {
                double v = DiffValueRaw;
                if (Math.Abs(v) < 0.5) return "\u2014";
                return (v > 0 ? "+" : "") + v.ToString("#,##0", CultureInfo.InvariantCulture) + " so'm";
            }
        }
        public string StatusBadge
        {
            get
            {
                if (!IsCounted) return "\u2014 sanalmagan";
                int d = Difference;
                if (d == 0) return "\u2705 To'g'ri";
                if (d < 0) return "\U0001F534 Kamomad";
                return "\U0001F7E2 Ortiqcha";
            }
        }

        // Har qanday tahrirdan keyin "sanaldi" deb belgilaydi (bir xil son kiritilsa ham).
        public void MarkCounted()
        {
            IsCounted = true;
            Raise(nameof(StatusBadge));
            Raise(nameof(DiffDisplay));
            Raise(nameof(DiffValueDisplay));
            Raise(nameof(Difference));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Raise(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}
