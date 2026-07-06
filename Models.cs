namespace StoreSystem.Desktop
{
    public class ProductDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Unit { get; set; } = "dona";
        public int QuantityInBlock { get; set; } = 1;
        public double BuyPriceBlock { get; set; }
        public double SellPriceBlock { get; set; }
        public double SellPricePiece { get; set; }
        public int TotalPieces { get; set; }
        public DateTime CreatedAt { get; set; }

        public List<BarcodeDto> Barcodes { get; set; } = new();

        public string StockDisplay
        {
            get
            {
                if (!string.IsNullOrEmpty(Unit) &&
                    Unit.Equals("kg", StringComparison.OrdinalIgnoreCase))
                    return TotalPieces == 0 ? "Tugagan"
                        : TotalPieces < 0 ? $"\u26A0\uFE0F {TotalPieces} kg (kamomad)"
                        : $"{TotalPieces} kg";

                int qib = QuantityInBlock > 0 ? QuantityInBlock : 1;

                if (qib <= 1)
                    return TotalPieces == 0 ? "Tugagan"
                        : TotalPieces < 0 ? $"\u26A0\uFE0F {TotalPieces} dona (kamomad)"
                        : $"{TotalPieces} dona";

                if (TotalPieces == 0) return "Tugagan";
                if (TotalPieces < 0) return $"\u26A0\uFE0F {TotalPieces} dona (kamomad)";

                int blocks = TotalPieces / qib;
                int loose = TotalPieces % qib;
                if (blocks > 0 && loose > 0) return $"{blocks} blok {loose} dona  ({TotalPieces} dona)";
                if (blocks > 0) return $"{blocks} blok  ({TotalPieces} dona)";
                return $"{loose} dona";
            }
        }

        public string CreatedDisplay => CreatedAt == default
            ? "\u2014"
            : CreatedAt.ToString("dd.MM.yyyy  HH:mm:ss");

        public string BarcodeDisplay => Barcodes == null || Barcodes.Count == 0
            ? "\u2014"
            : Barcodes.Count == 1
                ? Barcodes[0].Code
                : $"{Barcodes[0].Code}  (+{Barcodes.Count - 1})";
    }

    public class BarcodeDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string Code { get; set; } = "";
    }

    public class StockEntryDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int QuantityAdded { get; set; }
        public double BuyPrice { get; set; }
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }

        public string CreatedDisplay => CreatedAt.ToString("dd.MM.yyyy  HH:mm:ss");
    }

    public class ClientDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Phone { get; set; }
        public double DebtBalance { get; set; }

        public DateTime? DebtDueDate { get; set; }
        public bool DebtReminderDone { get; set; }

        public bool HasDebt => DebtBalance > 0.5;
        public string DebtDisplay => $"{DebtBalance:N0} so'm";
        public string DueDisplay => DebtDueDate.HasValue ? DebtDueDate.Value.ToString("dd.MM.yyyy") : "\u2014";
        public bool HasDueReminder => DebtDueDate.HasValue && HasDebt && !DebtReminderDone;
    }

    public class DebtPaymentDto
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        public double Amount { get; set; }
        public double RemainingAfter { get; set; }
        public DateTime PaidAt { get; set; }
        public string? Note { get; set; }

        public string AmountDisplay => $"{Amount:N0} so'm";
        public string RemainingDisplay => $"{RemainingAfter:N0} so'm";
        public string DateDisplay => PaidAt == default ? "\u2014" : PaidAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public bool HasNote => !string.IsNullOrWhiteSpace(Note);
        public string NoteDisplay => Note ?? "";
    }

    public class UserDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Username { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public string Password { get; set; } = "";

        public string RoleDisplay => Role switch
        {
            "Admin" => "\uD83D\uDD11 Admin",
            "Accountant" => "\uD83D\uDCCA Buxgalter",
            "Seller" => "\uD83D\uDECD Sotuvchi",
            "Cashier" => "\uD83D\uDCB3 Kassir",
            _ => Role
        };
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public ClientDto? Client { get; set; }
        public UserDto? User { get; set; }
        public UserDto? Cashier { get; set; }
        public double TotalSum { get; set; }
        public double PaidSum { get; set; }
        public string Status { get; set; } = "";
        public string PaymentType { get; set; } = "";
        public double CashAmount { get; set; }
        public double CardAmount { get; set; }
        public double RefundedSum { get; set; }

        private DateTime _createdAt;
        public DateTime CreatedAt
        {
            get => _createdAt;
            set => _createdAt = value == default ? value : value.ToLocalTime();
        }

        public List<OrderItemDto> Items { get; set; } = new();

        public string StatusDisplay => Status switch
        {
            "Paid" => "\u2705 To'langan",
            "Debt" => "\u26A0\uFE0F Qarz",
            "Pending" => "\u23F3 Kutilmoqda",
            "Cancelled" => "\u274C Bekor qilingan",
            _ => Status
        };
        public string ClientName => Client?.Name ?? "Naqd xaridor";
        public string SellerName => User?.FullName ?? "\u2014";
        public string CashierName => Cashier?.FullName ?? "\u2014";
        public double Debt => TotalSum - PaidSum;

        public bool HasReturn => RefundedSum > 0.5;
        public bool FullyReturned => Items != null && Items.Count > 0 && Items.All(i => i.ReturnedQuantity >= i.Quantity);
        public double NetTotal => System.Math.Max(0, System.Math.Round(TotalSum - RefundedSum));
        public string ReturnBadge => !HasReturn ? "" : (FullyReturned ? "\u21A9 To'liq qaytarilgan" : "\u21A9 Qisman qaytarilgan");
    }

    public class OrderItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public ProductDto? Product { get; set; }
        public int Quantity { get; set; }
        public double Price { get; set; }
        // Skidka qilinishidan OLDINGI asl narx (lokal, faqat RAM da saqlanadi)
        public double OriginalPrice { get; set; }
        public int ReturnedQuantity { get; set; }
        public double Total => Quantity * Price;
        public int RemainingQuantity => Quantity - ReturnedQuantity;
        // Skidka qilinganmi? OriginalPrice set bo'lgan va Price dan katta bo'lsa
        public bool HasDiscount => OriginalPrice > 0.5 && OriginalPrice - Price > 0.5;
    }

    public class StatsDto
    {
        public double TotalRevenue { get; set; }
        public double TotalCost { get; set; }
        public double Profit { get; set; }
        public double CashTotal { get; set; }
        public double CardTotal { get; set; }
        public int OrderCount { get; set; }
        public double DebtTotal { get; set; }
        public double ReturnTotal { get; set; }
        public int ReturnCount { get; set; }
    }

    public class CartItem
    {
        public OrderDto Order { get; set; } = null!;
        public bool IsSelected { get; set; }
    }

    public class ScanCartLine : System.ComponentModel.INotifyPropertyChanged
    {
        public ProductDto Product { get; set; } = null!;

        private int _quantity = 1;
        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
                OnChanged(nameof(Quantity));
                OnChanged(nameof(LineTotal));
            }
        }

        public string Name => Product.Name;
        public double UnitPrice => Product.SellPricePiece;
        public double LineTotal => Quantity * UnitPrice;
        public int MaxStock => Product.TotalPieces;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        private void OnChanged(string name) =>
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }

    public class ReturnItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public ProductDto? Product { get; set; }
        public int OrderItemId { get; set; }
        public int Quantity { get; set; }
        public double Price { get; set; }
        public double Total => Quantity * Price;
        public string ProductName => Product?.Name ?? $"#{ProductId}";
    }

    public class ReturnDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int? CashierId { get; set; }
        public UserDto? Cashier { get; set; }
        public double TotalSum { get; set; }
        public double CashAmount { get; set; }
        public double CardAmount { get; set; }
        public double DebtReduced { get; set; }
        public string PaymentType { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<ReturnItemDto> Items { get; set; } = new();

        public string DateDisplay => CreatedAt == default ? "\u2014" : CreatedAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public string TotalDisplay => $"{TotalSum:N0} so'm";
    }

    public class SupplierDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Phone { get; set; }
        public string? Note { get; set; }
        public double DebtBalance { get; set; }

        public DateTime? DebtDueDate { get; set; }
        public bool DebtReminderDone { get; set; }

        public bool HasDebt => DebtBalance > 0.5;
        public string DebtDisplay => $"{DebtBalance:N0} so'm";
        public string PhoneDisplay => string.IsNullOrWhiteSpace(Phone) ? "\u2014" : Phone!;
        public string NoteDisplay => string.IsNullOrWhiteSpace(Note) ? "\u2014" : Note!;
        public string DueDisplay => DebtDueDate.HasValue ? DebtDueDate.Value.ToString("dd.MM.yyyy") : "\u2014";
        public bool HasDueReminder => DebtDueDate.HasValue && HasDebt && !DebtReminderDone;
    }

    public class SettingDto
    {
        public string Key { get; set; } = "";
        public string Value { get; set; } = "";
    }

    public class NextCodeDto
    {
        public string Code { get; set; } = "";
    }

    public class PurchaseItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public ProductDto? Product { get; set; }
        public int Quantity { get; set; }
        public int PiecesPerBlock { get; set; } = 1;
        public double UnitCost { get; set; }

        public string ProductName => Product?.Name ?? $"#{ProductId}";
        public int PiecesAdded => Quantity * (PiecesPerBlock <= 0 ? 1 : PiecesPerBlock);
        public double LineTotal => Quantity * UnitCost;
        public string UnitCostDisplay => $"{UnitCost:N0}";
        public string LineTotalDisplay => $"{LineTotal:N0} so'm";
        public string QtyDisplay => PiecesPerBlock > 1
            ? $"{Quantity} blok ({PiecesAdded} dona)"
            : $"{Quantity} dona";
    }

    public class PurchaseDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public SupplierDto? Supplier { get; set; }
        public double TotalSum { get; set; }
        public double PaidSum { get; set; }
        public string Status { get; set; } = "";
        public DateTime? DueDate { get; set; }
        public bool ReminderDone { get; set; }
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PurchaseItemDto> Items { get; set; } = new();

        public double Debt => TotalSum - PaidSum;
        public bool HasDebt => Debt > 0.5;
        public string SupplierName => Supplier?.Name ?? "\u2014";
        public string TotalDisplay => $"{TotalSum:N0} so'm";
        public string PaidDisplay => $"{PaidSum:N0} so'm";
        public string DebtDisplay => $"{Debt:N0} so'm";
        public int ItemCount => Items?.Count ?? 0;

        public string ItemCountDisplay => $"{ItemCount} xil";

        public string ProductNamesDisplay
        {
            get
            {
                if (Items == null || Items.Count == 0)
                    return "\u2014";

                const int maxShow = 3;
                var names = Items.Select(i => i.ProductName).ToList();

                if (names.Count <= maxShow)
                    return string.Join(", ", names);

                var shown = string.Join(", ", names.Take(maxShow));
                return $"{shown} (+{names.Count - maxShow} ta)";
            }
        }

        public string NoteDisplay => string.IsNullOrWhiteSpace(Note) ? "\u2014" : Note!;

        public string StatusDisplay => Status switch
        {
            "Paid" => "\u2705 To'langan",
            "Partial" => "\u26A0\uFE0F Qisman",
            "Debt" => "\uD83D\uDD34 Qarz",
            _ => Status
        };
        public string CreatedDisplay => CreatedAt == default
            ? "\u2014" : CreatedAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public string DueDisplay => DueDate.HasValue
            ? DueDate.Value.ToString("dd.MM.yyyy") : "\u2014";
    }

    public class SupplierPaymentDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public double Amount { get; set; }
        public double RemainingAfter { get; set; }
        public DateTime PaidAt { get; set; }
        public string? Note { get; set; }

        public string AmountDisplay => $"{Amount:N0} so'm";
        public string RemainingDisplay => $"{RemainingAfter:N0} so'm";
        public string DateDisplay => PaidAt == default
            ? "\u2014" : PaidAt.ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        public bool HasNote => !string.IsNullOrWhiteSpace(Note);
        public string NoteDisplay => Note ?? "";
    }
}
