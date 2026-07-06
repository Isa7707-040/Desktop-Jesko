using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StoreSystem.Desktop
{
    public enum PrintResult { Printed, SkippedVirtual, Failed }

    // ===================================================================
    //  CHEK CHOP ETISH YORDAMCHISI
    //  - Standart (ulangan) printerga to'g'ridan-to'g'ri chop etadi (printer
    //    tanlash oynasisiz).
    //  - Chekni BITTA UZLUKSIZ sahifada chiqaradi (uzun chek bo'linib ketmaydi).
    //  - auto=true bo'lganda standart printer PDF/XPS (virtual) bo'lsa - chop
    //    etmaydi (bezovta "qayerga saqlaysiz" oynasi chiqmasligi uchun).
    // ===================================================================
    public static class ReceiptPrinter
    {
        public static PrintResult Print(Func<FrameworkElement> build, string? description, bool auto)
        {
            try
            {
                var dlg = new PrintDialog();
                System.Printing.PrintQueue? queue = null;
                try
                {
                    queue = System.Printing.LocalPrintServer.GetDefaultPrintQueue();
                    if (queue != null) dlg.PrintQueue = queue;
                }
                catch { }

                if (auto && queue != null && IsVirtual(queue))
                    return PrintResult.SkippedVirtual;

                var receipt = build();
                double width = dlg.PrintableAreaWidth;
                width = width > 50 ? Math.Min(300, width) : 300;
                receipt.Width = width;
                receipt.Measure(new Size(width, double.PositiveInfinity));
                receipt.Arrange(new Rect(0, 0, width, receipt.DesiredSize.Height));
                receipt.UpdateLayout();

                var pageSize = new Size(width, Math.Max(1, receipt.DesiredSize.Height));
                dlg.PrintDocument(new SinglePagePaginator(receipt, pageSize),
                    string.IsNullOrEmpty(description) ? "Chek" : description);
                return PrintResult.Printed;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Chekni chop etishda xatolik: {ex.Message}\n\n" +
                    "Printer ulanganini va standart printer tanlanganini tekshiring.",
                    "Chek chop etish", MessageBoxButton.OK, MessageBoxImage.Warning);
                return PrintResult.Failed;
            }
        }

        // Standart printer virtual (PDF/XPS/OneNote/Fax) ekanini aniqlaydi.
        private static bool IsVirtual(System.Printing.PrintQueue q)
        {
            try
            {
                string n = (q.Name ?? "").ToLowerInvariant();
                string d = "";
                try { d = (q.QueueDriver?.Name ?? "").ToLowerInvariant(); } catch { }
                string s = n + " " + d;
                return s.Contains("pdf") || s.Contains("xps") || s.Contains("onenote") ||
                       s.Contains("fax") || s.Contains("to file") || s.Contains("faylga");
            }
            catch { return false; }
        }

        // QR kod rasmini yaratadi (PNG, System.Drawing'siz - sof QRCoder).
        public static Image? MakeQr(string text, double size)
        {
            try
            {
                using var gen = new QRCoder.QRCodeGenerator();
                var data = gen.CreateQrCode(text ?? "", QRCoder.QRCodeGenerator.ECCLevel.L);
                var png = new QRCoder.PngByteQRCode(data);
                byte[] bytes = png.GetGraphic(10);

                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(bytes))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                }
                bmp.Freeze();

                return new Image
                {
                    Source = bmp,
                    Width = size,
                    Height = size,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 8, 0, 2)
                };
            }
            catch { return null; }
        }
    }

    // Chekni bitta uzluksiz sahifada chop etadi (uzun chek bo'linib ketmaydi).
    public class SinglePagePaginator : DocumentPaginator
    {
        private readonly Visual _visual;
        private Size _size;
        public SinglePagePaginator(Visual visual, Size size) { _visual = visual; _size = size; }
        public override bool IsPageCountValid => true;
        public override int PageCount => 1;
        public override Size PageSize { get => _size; set => _size = value; }
        public override IDocumentPaginatorSource? Source => null;
        public override DocumentPage GetPage(int pageNumber)
            => new DocumentPage(_visual, _size, new Rect(_size), new Rect(_size));
    }
}
