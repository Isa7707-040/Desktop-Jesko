using System;
using System.IO;
using System.Windows;
using Newtonsoft.Json;

namespace StoreSystem.Desktop
{
    // ═══════════════════════════════════════════════════
    //  DisplaySettings — foydalanuvchi tanlagan ekran o'lchamini saqlaydi va
    //  uni BARCHA asosiy oynalarga (Login, Desktop/Admin, Kassir) qo'llaydi.
    //  Sozlama: %AppData%\\StoreSystem\\display.json
    //  Apply() faqat asosiy oynalarga ta'sir qiladi — dialoglar tegilmaydi.
    // ═══════════════════════════════════════════════════
    public class DisplaySettings
    {
        // "Auto" = to'liq ekran (maksimal), "Fixed" = aniq o'lcham
        public string Mode { get; set; } = "Auto";
        public int Width { get; set; }
        public int Height { get; set; }

        private static string Dir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StoreSystem");
        private static string FilePath => Path.Combine(Dir, "display.json");

        private static DisplaySettings? _cache;

        public static DisplaySettings Load()
        {
            if (_cache != null) return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var d = JsonConvert.DeserializeObject<DisplaySettings>(File.ReadAllText(FilePath));
                    if (d != null) { _cache = d; return d; }
                }
            }
            catch { }
            _cache = new DisplaySettings();
            return _cache;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch { }
            _cache = this;
        }

        public static void Invalidate() => _cache = null;

        public bool IsFixed =>
            string.Equals(Mode, "Fixed", StringComparison.OrdinalIgnoreCase) && Width >= 300 && Height >= 300;

        // Faqat asosiy oynalarga qo'llaymiz (dialoglar/popuplarga emas!).
        public static void Apply(Window w)
        {
            try
            {
                if (w is not (LoginWindow or MainWindow or CashierWindow)) return;

                var s = Load();
                if (!s.IsFixed) return; // Auto rejimda hech narsa o'zgartirmaymiz

                var wa = SystemParameters.WorkArea;
                double width = Math.Min(s.Width, wa.Width);
                double height = Math.Min(s.Height, wa.Height);

                w.WindowState = WindowState.Normal;
                w.Width = width;
                w.Height = height;
                w.Left = wa.Left + Math.Max(0, (wa.Width - width) / 2);
                w.Top = wa.Top + Math.Max(0, (wa.Height - height) / 2);
            }
            catch { }
        }
    }
}
