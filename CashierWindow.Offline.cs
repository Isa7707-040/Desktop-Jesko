using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace StoreSystem.Desktop
{
    // ===================================================================
    //  KASSIR OYNASI - OFLAYN TEZKOR SOTISH (server yo'q paytida)
    //  - Mahsulotlar keshlanadi (online paytda) -> skaner/qidiruv oflayn ham ishlaydi.
    //  - Server yo'q bo'lsa sotuv mahalliy navbatga yoziladi va chek chiqadi.
    //  - Server tiklangach navbatdagi sotuvlar avtomatik, takrorlanmasdan yuboriladi.
    // ===================================================================
    public partial class CashierWindow
    {
        private DispatcherTimer? _offlineCacheTimer;
        private bool _offlineSyncing;

        // Konstruktordan chaqiriladi.
        private void InitOffline()
        {
            ConnectionManager.Reconnected += OnServerReconnected;

            _offlineCacheTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            _offlineCacheTimer.Tick += async (_, _) => await CacheProductsIfOnlineAsync();
            _offlineCacheTimer.Start();

            Closed += (_, _) =>
            {
                ConnectionManager.Reconnected -= OnServerReconnected;
                try { _offlineCacheTimer?.Stop(); } catch { }
            };

            _ = InitialOfflineAsync();
        }

        private async Task InitialOfflineAsync()
        {
            await CacheProductsIfOnlineAsync();
            if (ConnectionManager.IsOnline) await SyncOfflineSalesAsync();
        }

        private async void OnServerReconnected()
        {
            await SyncOfflineSalesAsync();
            await CacheProductsIfOnlineAsync();
        }

        // Mahsulotlar ro'yxatini keshlaydi (oflayn skaner/sotuv uchun).
        private async Task CacheProductsIfOnlineAsync()
        {
            if (!ConnectionManager.IsOnline) return;
            var products = await ApiClient.GetAsync<List<ProductDto>>("api/Products");
            if (products != null && products.Count > 0)
                OfflineStore.SaveProducts(products);
        }

        // Skaner/qidiruv: avval serverdan, bo'lmasa oflayn keshdan topadi.
        private async Task<ProductDto?> ResolveProductAsync(string code)
        {
            var product = await ApiClient.GetAsync<ProductDto>(
                $"api/Products/barcode/{Uri.EscapeDataString(code)}");
            if (product != null) return product;

            if (!ConnectionManager.IsOnline)
                return OfflineStore.FindByBarcode(code);

            return null; // online, lekin mahsulot topilmadi
        }

        // Server yo'q paytida sotuvni mahalliy saqlaydi va chek chiqaradi.
        private async Task OfflineSellAsync()
        {
            if (_scanCart.Count == 0) return;

            double total = _scanCart.Sum(l => l.LineTotal);

            var sale = new OfflineSale
            {
                OperationId = Guid.NewGuid().ToString("N"),
                CashierId = _currentUser.Id,
                PaymentType = "Cash",
                CashAmount = total,
                CardAmount = 0,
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

            var order = BuildOfflineOrder(total);
            ShowReceipt(order, total, 0, 0, "Cash", 0);

            _scanCart.Clear();
            UpdateScanTotals();
            ShowScanStatus("\u2705  Oflayn sotuv saqlandi. Server tiklangach avtomatik yuboriladi. Keyingi mahsulotni skaner qiling.", true);
            TxtScanInput.Focus();

            await Task.CompletedTask;
        }

        // Chek chop etish uchun savatdan vaqtinchalik OrderDto quradi.
        private OrderDto BuildOfflineOrder(double total)
        {
            return new OrderDto
            {
                Id = 0,
                Cashier = _currentUser,
                TotalSum = total,
                PaidSum = total,
                Status = "Paid",
                PaymentType = "Cash",
                CashAmount = total,
                CardAmount = 0,
                CreatedAt = DateTime.Now,
                Items = _scanCart.Select(l => new OrderItemDto
                {
                    ProductId = l.Product.Id,
                    Product = l.Product,
                    Quantity = l.Quantity,
                    Price = l.UnitPrice
                }).ToList()
            };
        }

        // Navbatdagi oflayn sotuvlarni serverga yuboradi (idempotent - takrorlanmaydi).
        private async Task SyncOfflineSalesAsync()
        {
            if (_offlineSyncing) return;
            _offlineSyncing = true;
            try
            {
                var queue = OfflineStore.LoadQueue();
                if (queue.Count == 0) return;

                int done = 0;
                foreach (var sale in queue.OrderBy(s => s.CreatedAt).ToList())
                {
                    var body = new
                    {
                        CashierId = sale.CashierId,
                        PaymentType = sale.PaymentType,
                        CashAmount = sale.CashAmount,
                        CardAmount = sale.CardAmount,
                        OperationId = sale.OperationId,
                        ClientCreatedAt = sale.CreatedAt,
                        Items = sale.Items.Select(i => new
                        {
                            ProductId = i.ProductId,
                            Quantity = i.Quantity,
                            Price = i.Price
                        }).ToList()
                    };

                    var (ok, status, _) = await ApiClient.PostDetailedAsync("api/Orders/quicksell", body);
                    if (ok)
                    {
                        OfflineStore.RemoveById(sale.OperationId);
                        done++;
                    }
                    else if (status == -1)
                    {
                        break; // aloqa yana uzildi - keyingi safar davom etamiz
                    }
                    else
                    {
                        // Server rad etdi (juda kam holat) - navbat qotib qolmasligi uchun olib tashlaymiz.
                        OfflineStore.RemoveById(sale.OperationId);
                        done++;
                    }
                }

                if (done > 0)
                {
                    await CacheProductsIfOnlineAsync();
                    try
                    {
                        if (PanelScan.Visibility == Visibility.Visible)
                            ShowScanStatus($"\u2705  {done} ta oflayn sotuv serverga sinxronlandi.", true);
                    }
                    catch { }
                }
            }
            finally
            {
                _offlineSyncing = false;
            }
        }
    }
}
