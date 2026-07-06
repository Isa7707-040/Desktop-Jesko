using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  OFLAYN SAQLASH (server yo'q paytida tezkor sotish uchun)
    //   1) Mahsulotlar keshi - skaner/qidiruv server yo'qida ham ishlaydi.
    //   2) Oflayn sotuvlar navbati - server tiklangach avtomatik yuboriladi.
    //  Ma'lumotlar %AppData%\\StoreSystem papkasida JSON sifatida saqlanadi.
    // ===================================================================
    public class OfflineSaleItem
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = "";
        public int Quantity { get; set; }
        public double Price { get; set; }
    }

    public class OfflineSale
    {
        public string OperationId { get; set; } = Guid.NewGuid().ToString("N");
        public int CashierId { get; set; }
        public string PaymentType { get; set; } = "Cash";
        public double CashAmount { get; set; }
        public double CardAmount { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public List<OfflineSaleItem> Items { get; set; } = new();
    }

    public static class OfflineStore
    {
        private static readonly object _lock = new();

        private static string Dir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StoreSystem");
        private static string ProductsPath => Path.Combine(Dir, "offline-products.json");
        private static string SalesPath => Path.Combine(Dir, "offline-sales.json");

        private static void EnsureDir() { try { Directory.CreateDirectory(Dir); } catch { } }

        // ── Mahsulotlar keshi ──────────────────────────────────────
        public static void SaveProducts(List<ProductDto> products)
        {
            try
            {
                lock (_lock)
                {
                    EnsureDir();
                    File.WriteAllText(ProductsPath, JsonConvert.SerializeObject(products));
                }
            }
            catch { }
        }

        public static List<ProductDto> LoadProducts()
        {
            try
            {
                lock (_lock)
                {
                    if (!File.Exists(ProductsPath)) return new List<ProductDto>();
                    var list = JsonConvert.DeserializeObject<List<ProductDto>>(File.ReadAllText(ProductsPath));
                    return list ?? new List<ProductDto>();
                }
            }
            catch { return new List<ProductDto>(); }
        }

        public static ProductDto? FindByBarcode(string code)
        {
            code = (code ?? "").Trim();
            if (code.Length == 0) return null;
            var products = LoadProducts();
            foreach (var p in products)
            {
                if (p.Barcodes != null &&
                    p.Barcodes.Any(b => string.Equals((b.Code ?? "").Trim(), code, StringComparison.OrdinalIgnoreCase)))
                    return p;
            }
            return null;
        }

        // Oflayn sotuvdan keyin keshdagi qoldiqni kamaytiramiz (keyingi skanerlar to'g'ri ko'rsin).
        public static void AdjustCachedStock(int productId, int delta)
        {
            try
            {
                lock (_lock)
                {
                    if (!File.Exists(ProductsPath)) return;
                    var list = JsonConvert.DeserializeObject<List<ProductDto>>(File.ReadAllText(ProductsPath))
                               ?? new List<ProductDto>();
                    var p = list.FirstOrDefault(x => x.Id == productId);
                    if (p != null)
                    {
                        p.TotalPieces += delta;
                        File.WriteAllText(ProductsPath, JsonConvert.SerializeObject(list));
                    }
                }
            }
            catch { }
        }

        // ── Oflayn sotuvlar navbati ────────────────────────────────
        public static List<OfflineSale> LoadQueue()
        {
            try
            {
                lock (_lock)
                {
                    if (!File.Exists(SalesPath)) return new List<OfflineSale>();
                    var list = JsonConvert.DeserializeObject<List<OfflineSale>>(File.ReadAllText(SalesPath));
                    return list ?? new List<OfflineSale>();
                }
            }
            catch { return new List<OfflineSale>(); }
        }

        private static void SaveQueue(List<OfflineSale> list)
        {
            try
            {
                lock (_lock)
                {
                    EnsureDir();
                    File.WriteAllText(SalesPath, JsonConvert.SerializeObject(list));
                }
            }
            catch { }
        }

        public static void EnqueueSale(OfflineSale sale)
        {
            var list = LoadQueue();
            list.Add(sale);
            SaveQueue(list);
        }

        public static void RemoveById(string operationId)
        {
            var list = LoadQueue();
            list.RemoveAll(s => s.OperationId == operationId);
            SaveQueue(list);
        }

        public static int QueueCount => LoadQueue().Count;
    }
}
