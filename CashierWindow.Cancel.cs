using System;
using System.Windows;
using System.Windows.Controls;

namespace StoreSystem.Desktop
{
    // ───────────────────────────────────────────────────────
    //  KASSIR: KUTILAYOTGAN BUYURTMANI BEKOR QILISH
    //  Bu fayl partial class — mavjud CashierWindow ga FAQAT qo'shimcha
    //  funksiya qo'shadi, hech narsani o'zgartirmaydi yoki o'chirmaydi.
    //
    //  Buyurtma kartasidagi qizil "✕" tugmasi (CashierWindow.xaml dagi
    //  LbOrders ItemTemplate) shu yerdagi BtnCancelOrder_Click ni chaqiradi.
    //  Button.Tag orqali tegishli OrderDto keladi.
    //
    //  Server tomonida DELETE api/Orders/{id} buyurtmani BAZADAN o'chirmaydi,
    //  balki Status = "Cancelled" qiladi. Stok o'zgarmaydi (Pending buyurtma
    //  stokni kamaytirmagan edi). Shuning uchun bu yerda ham stok bilan hech
    //  qanday ish qilinmaydi — ombor sonlari avtomatik to'g'ri qoladi.
    // ───────────────────────────────────────────────────────
    public partial class CashierWindow
    {
        private async void BtnCancelOrder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is not Button btn || btn.Tag is not OrderDto order)
                    return;

                var confirm = MessageBox.Show(
                    $"Buyurtma #{order.Id} bekor qilinsinmi?\n\n" +
                    $"Mijoz: {order.ClientName}\n" +
                    $"Sotuvchi: {order.SellerName}\n" +
                    $"Jami: {order.TotalSum:N0} so'm\n\n" +
                    "Bu buyurtma kutilayotganlar ro'yxatidan o'chadi va sotuvchining " +
                    "\"Mening sotuvlarim\" bo'limida \"Bekor qilingan\" bo'lib ko'rinadi.\n" +
                    "Ombor sonlariga ta'sir qilmaydi (bu buyurtma hali sotilmagan).",
                    "Buyurtmani bekor qilish",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;

                bool ok = await ApiClient.DeleteAsync($"api/Orders/{order.Id}");
                if (ok)
                {
                    // Agar bekor qilingan buyurtma tanlangan bo'lsa — tafsilotni tozalaymiz.
                    if (_selectedOrder?.Id == order.Id)
                    {
                        _selectedOrder = null;
                        ShowEmpty();
                    }
                    // Kutilayotgan buyurtmalar ro'yxatini darhol yangilaymiz.
                    LoadOrders();
                }
                else
                {
                    MessageBox.Show(
                        "Buyurtmani bekor qilib bo'lmadi. Ehtimol u allaqachon to'langan " +
                        "yoki serverga ulanishda muammo bor.",
                        "Xato", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Xatolik: {ex.Message}", "Xato",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}