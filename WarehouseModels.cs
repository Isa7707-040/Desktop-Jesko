using System;
using System.Collections.Generic;
using System.Globalization;

namespace StoreSystem.Desktop
{
    // ════════════════════════════════════════════════════════════
    //  OMBOR (Warehouse) bo'limi uchun DTO modellari.
    //  Bular Server-Jesko'dagi WarehouseController javoblariga MOS keladi:
    //    GET api/Warehouse/overview
    //    GET api/Warehouse/product/{id}/income-history
    //    GET api/Warehouse/monthly-stats
    //  Newtonsoft.Json standart holatda PascalCase nomlarni to'g'ri o'qiydi.
    // ════════════════════════════════════════════════════════════

    // ── Ombor umumiy ro'yxati (bitta qator = bitta mahsulot) ──
    public class WarehouseRowDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int QuantityInBlock { get; set; }
        public int Remaining { get; set; }              // qoldiq (dona)
        public double BuyPriceBlock { get; set; }
        public double SellPriceBlock { get; set; }
        public double SellPricePiece { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastIncomeDate { get; set; }   // oxirgi kirim sanasi (null = kirim yo'q)
        public int TotalReceived { get; set; }          // jami kirim qilingan dona
        public int IncomeCount { get; set; }            // kirimlar soni
        public string? LastSupplier { get; set; }       // oxirgi firma
        public bool IsOutOfStock { get; set; }
        public bool IsLow { get; set; }
        public string Status { get; set; } = "ok";      // "out" | "low" | "ok"

        // ── Ko'rsatish uchun hisoblangan xossalar ──
        public string RemainingDisplay
        {
            get
            {
                if (Remaining < 0) return $"\u26A0\uFE0F {Remaining} (kamomad!)";
                if (Remaining == 0) return "Tugagan";
                if (QuantityInBlock > 1)
                {
                    int blocks = Remaining / QuantityInBlock;
                    int rem = Remaining % QuantityInBlock;
                    if (blocks > 0 && rem > 0) return $"{blocks} blok + {rem} dona  ({Remaining})";
                    if (blocks > 0) return $"{blocks} blok  ({Remaining})";
                }
                string unit = string.IsNullOrWhiteSpace(Unit) ? "dona" : Unit;
                return $"{Remaining} {unit}";
            }
        }

        public string StatusBadge => Status switch
        {
            "out" => "\U0001F534 Tugagan",
            "low" => "\U0001F7E1 Kam qolgan",
            _ => "\U0001F7E2 Yetarli"
        };

        public string LastIncomeDisplay =>
            LastIncomeDate.HasValue ? LastIncomeDate.Value.ToLocalTime().ToString("dd.MM.yyyy") : "\u2014 kirim yo'q";

        public string LastSupplierDisplay =>
            string.IsNullOrWhiteSpace(LastSupplier) ? "\u2014" : LastSupplier!;

        public string CreatedDisplay => CreatedAt.ToLocalTime().ToString("dd.MM.yyyy");

        public string BuyPriceDisplay => BuyPriceBlock.ToString("#,##0", CultureInfo.InvariantCulture);
        public string SellPriceDisplay => SellPriceBlock.ToString("#,##0", CultureInfo.InvariantCulture);
    }

    public class WarehouseOverviewDto
    {
        public List<WarehouseRowDto> Products { get; set; } = new();
        public int TotalProducts { get; set; }
        public int OutOfStock { get; set; }
        public int LowStock { get; set; }
        public int InStock { get; set; }
    }

    // ── Bitta mahsulot kirim tarixi ──
    public class IncomeHistoryEntryDto
    {
        public DateTime Date { get; set; }
        public string? Supplier { get; set; }
        public int? Blocks { get; set; }
        public int? PiecesPerBlock { get; set; }
        public int Pieces { get; set; }
        public double UnitCost { get; set; }
        public double? Sum { get; set; }
        public string Source { get; set; } = string.Empty;   // "Kirim" | "Qo'lda"
        public int? PurchaseId { get; set; }
        public string? PurchaseStatus { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Note { get; set; }

        public string DateDisplay => Date.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public string SupplierDisplay =>
            !string.IsNullOrWhiteSpace(Supplier) ? Supplier!
            : (Source == "Qo'lda" ? "Qo'lda kiritilgan" : "\u2014");
        public string BlocksDisplay => Blocks.HasValue ? Blocks.Value.ToString() : "\u2014";
        public string PiecesDisplay => Pieces.ToString();
        public string UnitCostDisplay =>
            UnitCost > 0 ? UnitCost.ToString("#,##0", CultureInfo.InvariantCulture) : "\u2014";
        public string SumDisplay =>
            Sum.HasValue ? Sum.Value.ToString("#,##0", CultureInfo.InvariantCulture) : "\u2014";
    }

    public class IncomeHistoryDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Remaining { get; set; }
        public List<IncomeHistoryEntryDto> Entries { get; set; } = new();
    }

    // ── Oylik statistika ──
    public class MonthlyStatItemDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Pieces { get; set; }
        public int IncomeCount { get; set; }

        public string PiecesDisplay => Pieces.ToString("#,##0", CultureInfo.InvariantCulture);
    }

    public class PriceChangeDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public double OldPrice { get; set; }
        public double NewPrice { get; set; }
        public double Diff { get; set; }
        public double Percent { get; set; }

        public string OldPriceDisplay => OldPrice.ToString("#,##0", CultureInfo.InvariantCulture);
        public string NewPriceDisplay => NewPrice.ToString("#,##0", CultureInfo.InvariantCulture);
        public string DiffDisplay =>
            (Diff > 0 ? "+" : "") + Diff.ToString("#,##0", CultureInfo.InvariantCulture);
        public string PercentDisplay =>
            (Percent > 0 ? "+" : "") + Percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }

    public class MonthlyStatsDto
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public List<MonthlyStatItemDto> TopReceived { get; set; } = new();
        public List<MonthlyStatItemDto> LeastReceived { get; set; } = new();
        public List<PriceChangeDto> PriceIncreases { get; set; } = new();
        public List<PriceChangeDto> PriceDecreases { get; set; } = new();
        public int TotalIncomePieces { get; set; }
        public int ProductsReceived { get; set; }
    }
}
