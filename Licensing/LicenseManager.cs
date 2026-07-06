// ════════════════════════════════════════════════════════════════════════════════
//  LicenseManager.cs — JESKO DUKON | Desktop tomon (faqat TEKSHIRISH)
//
//  XAVFSIZLIK: ASIMMETRIK imzo (ECDSA P-256).
//   • Bu ilovada faqat OCHIQ kalit bor (LicenseKeys.cs). Soxta kod yasab bo'lmaydi.
//   • Oddiy kod faqat o'sha bitta kompyuter uchun ishlaydi (qurilma barmoq izi).
//   • Vaqtni orqaga surish aniqlanadi (registry + 2 ta yashirin fayl).
//
//  UMRBOD (UNIVERSAL) LITSENZIYA — to'liq sotib olgan mijoz uchun:
//   • Generatorda "Umrbod kalit" bosilganda qurilma ID i butunlay NOL bo'lgan,
//     muddati ~cheksiz kod chiqadi.
//   • Bunday kod ISTALGAN kompyuterda ishlaydi va cheksiz muddatga amal qiladi.
//   • Mijoz PC yoki kassa monoblokini almashtirsa — shu bitta kodni qayta kiritadi,
//     sotuvchiga qayta murojaat qilishi SHART EMAS.
//   • Imzo baribir ECDSA bilan tekshiriladi — soxtalashtirib bo'lmaydi.
// ════════════════════════════════════════════════════════════════════════════════

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace StoreSystem.Desktop
{
    public enum LicenseStatus
    {
        Active,
        Expired,
        NotActivated,
        Tampered,
        WrongMachine,
        Invalid
    }

    public class LicenseInfo
    {
        public LicenseStatus Status { get; set; }
        public DateTime? Expiry { get; set; }
        public DateTime? Issued { get; set; }
        public int DaysLeft { get; set; }
        public string MachineId { get; set; } = "";
    }

    public static class LicenseManager
    {
        private static readonly DateTime Epoch =
            new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private const int PayloadLen = 21;
        private const int SigLen = 64;

        // Oxirgi saqlash xatosi (faollashtirish saqlanmasa, sababni ko'rsatish uchun).
        public static string? LastStoreError { get; private set; }

        // Mahalliy faylni shifrlash uchun (sir EMAS — litsenziyaning o'zi ECDSA bilan imzolangan)
        private static readonly byte[] _store =
            { 0x4A, 0x53, 0x4B, 0x44, 0x2D, 0x53, 0x54, 0x4F,
              0x52, 0x45, 0x31, 0x39, 0x9C, 0x55, 0x07, 0xE2 };

        // Heartbeat (vaqt orqaga surilganini aniqlash) fayllari
        private static string HbFile1 => Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "JSKD", "hb.dat");
        private static string HbFile2 => Path.Combine(Path.GetTempPath(), ".jskd_run");
        private const string RegBase = @"SOFTWARE\Microsoft\Windows\Shell\AdvancedProps";
        private const string RegVal = "LastSystemCheckin";

        // Litsenziya kodi saqlanadigan joy(lar). Bir nechta joyga yozamiz — biri
        // ishlamasa, ikkinchisi ishlaydi (ishonchlilik uchun).
        private static IEnumerable<string> StoreFiles()
        {
            var list = new List<string>();
            void Add(Environment.SpecialFolder f)
            {
                try
                {
                    string b = Environment.GetFolderPath(f);
                    if (!string.IsNullOrWhiteSpace(b))
                        list.Add(Path.Combine(b, "JSKD", "app.cfg"));
                }
                catch { }
            }
            Add(Environment.SpecialFolder.ApplicationData);       // Roaming AppData
            Add(Environment.SpecialFolder.LocalApplicationData);  // Local AppData (zaxira)
            if (list.Count == 0)
                list.Add(Path.Combine(Path.GetTempPath(), "JSKD", "app.cfg")); // oxirgi zaxira
            return list;
        }

        // ── Ommaviy API ─────────────────────────────
        public static string GetMachineId()
        {
            string h = MachineHash();
            return $"{h[..8].ToUpper()}-{h[8..16].ToUpper()}";
        }

        public static LicenseInfo GetStatus()
        {
            var info = new LicenseInfo { MachineId = GetMachineId() };

            // Avval saqlangan kodni o'qiymiz. Agar UMRBOD (universal) kalit bo'lsa —
            // vaqt/qurilma/tampering cheklovlarisiz DARHOL faol deb qaytaramiz.
            string? code = ReadStoredCode();
            if (!string.IsNullOrEmpty(code))
            {
                var pre = Verify(code!);
                if (pre.ok && pre.universal)
                {
                    info.Expiry = pre.expiry;
                    info.Issued = pre.issued;
                    info.DaysLeft = 36500;
                    info.Status = LicenseStatus.Active;
                    return info;
                }
            }

            if (!TimeIsIntact())
            {
                info.Status = LicenseStatus.Tampered;
                return info;
            }

            WriteHeartbeat();

            if (string.IsNullOrEmpty(code))
            {
                info.Status = LicenseStatus.NotActivated;
                return info;
            }

            var res = Verify(code!);
            info.Expiry = res.expiry;
            info.Issued = res.issued;
            if (!res.ok)
            {
                info.Status = res.status;
                return info;
            }

            info.DaysLeft = (int)Math.Ceiling((res.expiry!.Value - DateTime.UtcNow).TotalDays);
            info.Status = LicenseStatus.Active;
            return info;
        }

        public static (bool ok, string msg, DateTime? expiry) Activate(string rawCode)
        {
            var res = Verify(rawCode);

            // ── UMRBOD (universal) kalit — vaqt tekshiruvisiz saqlaymiz ──
            // Istalgan kompyuterda ishlaydi (mijoz PC/monoblokni almashtirsa ham).
            if (res.ok && res.universal)
            {
                bool storedU = StoreCode(rawCode.Trim());
                if (!storedU)
                {
                    return (false,
                        "Kod TO'G'RI, lekin uni kompyuterga SAQLAB BO'LMADI.\n\n" +
                        "Sabab: " + (LastStoreError ?? "noma'lum") + "\n\n" +
                        "Yechim: ilovani \"Administrator nomidan ishga tushirish\" bilan oching va qayta urinib ko'ring.",
                        res.expiry);
                }
                string? backU = ReadStoredCode();
                if (string.IsNullOrEmpty(backU) || !Verify(backU!).ok)
                {
                    return (false,
                        "Kod saqlandi, lekin qayta o'qishda tasdiqlanmadi.\n\n" +
                        "Yechim: ilovani \"Administrator nomidan ishga tushirish\" bilan oching.",
                        res.expiry);
                }
                WriteHeartbeat();
                return (true,
                    "\u267E\uFE0F Umrbod litsenziya faollashtirildi!\n\n" +
                    "Bu kod CHEKSIZ muddatga va ISTALGAN kompyuterda ishlaydi.\n" +
                    "PC yoki monoblok almashsa ham shu kodni qayta kiritish yetarli.",
                    res.expiry);
            }

            if (!TimeIsIntact())
                return (false, "Tizim soati o'zgartirilgani aniqlandi.\nKompyuter sanasini to'g'rilab, qayta urinib ko'ring.", null);

            if (!res.ok)
            {
                string m = res.status switch
                {
                    LicenseStatus.WrongMachine => "Bu kod boshqa qurilma uchun yaratilgan.\nQurilma ID ingizni administratorga yuboring.",
                    LicenseStatus.Expired => "Bu kodning muddati o'tib bo'lgan.\nYangi kod uchun administrator bilan bog'laning.",
                    _ => "Kod yaroqsiz yoki soxta.\nAdministratordan to'g'ri kod so'rang."
                };
                return (false, m, res.expiry);
            }

            // 1) Kodni diskka yozamiz.
            bool stored = StoreCode(rawCode.Trim());
            if (!stored)
            {
                return (false,
                    "Kod TO'G'RI, lekin uni kompyuterga SAQLAB BO'LMADI.\n\n" +
                    "Sabab: " + (LastStoreError ?? "noma'lum") + "\n\n" +
                    "Yechim: ilova belgisini o'ng tugma bilan bosib, \"Administrator nomidan ishga tushirish\" " +
                    "orqali oching va qayta urinib ko'ring.",
                    res.expiry);
            }

            // 2) Saqlangach, DARHOL qayta o'qib tekshiramiz (round-trip).
            string? back = ReadStoredCode();
            if (string.IsNullOrEmpty(back) || !Verify(back!).ok)
            {
                return (false,
                    "Kod saqlandi, lekin qayta o'qishda tasdiqlanmadi.\n\n" +
                    "Sabab: " + (LastStoreError ?? "saqlangan fayl o'qilmadi") + "\n\n" +
                    "Yechim: ilovani \"Administrator nomidan ishga tushirish\" bilan oching va qayta urinib ko'ring.",
                    res.expiry);
            }

            WriteHeartbeat();
            int daysLeft = (int)Math.Ceiling((res.expiry!.Value - DateTime.UtcNow).TotalDays);
            return (true,
                $"\u2705 Faollashtirish muvaffaqiyatli!\n\nMuddat: {res.expiry:dd.MM.yyyy}\nQoldi: {daysLeft} kun",
                res.expiry);
        }

        // Saqlangan kodning "izi" (fingerprint) — kodning o'zini ko'rsatmasdan,
        // qaysi kalit faol ekanini bilish uchun (SHA-256, qisqartirilgan).
        public static string? GetKeyFingerprint()
        {
            string? code = ReadStoredCode();
            if (string.IsNullOrWhiteSpace(code)) return null;
            using var sha = SHA256.Create();
            byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(code!.Trim()));
            string hex = BytesToHex(h).Substring(0, 16);
            return string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
        }

        // ── Kodni tekshirish (ECDSA) ────────────────────────
        private static (bool ok, LicenseStatus status, DateTime? expiry, DateTime? issued, bool universal) Verify(string rawCode)
        {
            byte[] blob;
            try { blob = FromB64Url(Clean(rawCode)); }
            catch { return (false, LicenseStatus.Invalid, null, null, false); }

            if (blob.Length < PayloadLen + SigLen)
                return (false, LicenseStatus.Invalid, null, null, false);

            byte[] payload = blob[..PayloadLen];
            byte[] sig = blob[PayloadLen..(PayloadLen + SigLen)];

            if (payload[0] != 1) return (false, LicenseStatus.Invalid, null, null, false);
            if (!LicenseKeys.IsConfigured) return (false, LicenseStatus.Invalid, null, null, false);

            bool sigOk;
            try
            {
                using var ec = ECDsa.Create();
                ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(LicenseKeys.PublicKeyB64), out _);
                sigOk = ec.VerifyData(payload, sig, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            }
            catch { return (false, LicenseStatus.Invalid, null, null, false); }
            if (!sigOk) return (false, LicenseStatus.Invalid, null, null, false);

            byte[] mid = payload[1..9];
            byte[] local = HexToBytes(MachineHash());

            uint expDays = ReadU32(payload, 9);
            uint issDays = ReadU32(payload, 13);
            DateTime expiry = Epoch.AddDays(expDays);
            DateTime issued = Epoch.AddDays(issDays);

            // ── UMRBOD (universal) litsenziya ────────────────────
            // Qurilma ID i butunlay NOL bo'lsa — bu "istalgan qurilma" uchun umrbodlik
            // kalit. Qurilma, muddat va vaqt-tampering cheklovlari QO'LLANMAYDI.
            // Imzo (ECDSA) baribir tekshirildi — demak soxta emas.
            bool universal = mid.All(b => b == 0);
            if (universal)
                return (true, LicenseStatus.Active, expiry, issued, true);

            if (!mid.SequenceEqual(local)) return (false, LicenseStatus.WrongMachine, expiry, issued, false);
            if (expiry <= DateTime.UtcNow) return (false, LicenseStatus.Expired, expiry, issued, false);

            return (true, LicenseStatus.Active, expiry, issued, false);
        }

        // ── Mahalliy saqlash (AES, qurilmaga bog'langan kalit) ───────────────
        private static byte[] StorageKey()
        {
            byte[] combined = _store.Concat(Encoding.UTF8.GetBytes(MachineHash())).ToArray();
            using var sha = SHA256.Create();
            return sha.ComputeHash(combined);
        }

        private static string? ReadStoredCode()
        {
            foreach (var file in StoreFiles())
            {
                try
                {
                    if (!File.Exists(file)) continue;
                    byte[] dec = AesDecrypt(File.ReadAllBytes(file), StorageKey());
                    string txt = Encoding.UTF8.GetString(dec).Trim();
                    if (!string.IsNullOrWhiteSpace(txt)) return txt;
                }
                catch { /* keyingi joyni sinab ko'ramiz */ }
            }
            return null;
        }

        // Kodni saqlaydi. Hech bo'lmaganda BITTA joyga yozilsa true qaytadi.
        // Xatolarni yashirmaydi — sababni LastStoreError ga yozadi.
        private static bool StoreCode(string code)
        {
            LastStoreError = null;

            byte[] enc;
            try { enc = AesEncrypt(Encoding.UTF8.GetBytes(code), StorageKey()); }
            catch (Exception ex) { LastStoreError = "shifrlash xatosi: " + ex.Message; return false; }

            bool any = false;
            foreach (var file in StoreFiles())
            {
                try
                {
                    string dir = Path.GetDirectoryName(file)!;
                    Directory.CreateDirectory(dir);

                    // MUHIM: mavjud fayl Hidden bo'lsa, WriteAllBytes "Access Denied" beradi.
                    // Shuning uchun avval atributlarni tozalaymiz.
                    if (File.Exists(file))
                    {
                        try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                    }

                    File.WriteAllBytes(file, enc);
                    try { File.SetAttributes(file, FileAttributes.Hidden); } catch { }
                    any = true;
                }
                catch (Exception ex)
                {
                    LastStoreError = file + " -> " + ex.Message;
                }
            }
            return any;
        }

        // ── Qurilma barmoq izi (BARQAROR — MAC ga bog'liq emas) ───────────────
        private static string? _cachedHash;
        private static string MachineHash()
        {
            if (_cachedHash != null) return _cachedHash;

            string? guid = null;
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                guid = k?.GetValue("MachineGuid")?.ToString();
            }
            catch { }

            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(guid))
            {
                parts.Add(guid!);
                TryAdd(parts, () =>
                {
                    using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                    return k?.GetValue("InstallDate")?.ToString();
                });
            }
            else
            {
                TryAdd(parts, () =>
                {
                    return NetworkInterface.GetAllNetworkInterfaces()
                        .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                                    n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                        .Select(n => n.GetPhysicalAddress().ToString())
                        .FirstOrDefault(m => !string.IsNullOrEmpty(m) && m!.Length >= 12);
                });
            }

            parts.Add(Environment.MachineName);
            parts.Add(Environment.UserDomainName);

            string raw = string.Join("|", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
            using var sha = SHA256.Create();
            byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            _cachedHash = BytesToHex(h[..8]);
            return _cachedHash;
        }

        // ── Vaqt orqaga surilganini aniqlash ──────────────────────
        private static bool TimeIsIntact()
        {
            DateTime now = DateTime.UtcNow;
            DateTime maxSeen = ReadMaxHeartbeat();
            return maxSeen == DateTime.MinValue || now >= maxSeen.AddDays(-2);
        }

        private static DateTime ReadMaxHeartbeat()
        {
            var dates = new List<DateTime>();
            AddDate(dates, ReadHbFile(HbFile1));
            AddDate(dates, ReadHbFile(HbFile2));
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RegBase);
                if (k?.GetValue(RegVal) is string v && !string.IsNullOrEmpty(v))
                {
                    byte[] d = XorCrypt(Convert.FromBase64String(v));
                    if (d.Length >= 8)
                        AddDate(dates, new DateTime(BitConverter.ToInt64(d, 0), DateTimeKind.Utc));
                }
            }
            catch { }
            try
            {
                foreach (var f in StoreFiles())
                    if (File.Exists(f))
                        AddDate(dates, new FileInfo(f).LastWriteTimeUtc);
            }
            catch { }
            return dates.Count > 0 ? dates.Max() : DateTime.MinValue;
        }

        private static DateTime? ReadHbFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] d = XorCrypt(File.ReadAllBytes(path));
                if (d.Length < 8) return null;
                return new DateTime(BitConverter.ToInt64(d, 0), DateTimeKind.Utc);
            }
            catch { return null; }
        }

        private static void WriteHeartbeat()
        {
            DateTime now = DateTime.UtcNow;
            DateTime maxSeen = ReadMaxHeartbeat();
            if (maxSeen != DateTime.MinValue && now <= maxSeen) return;

            byte[] enc = XorCrypt(BitConverter.GetBytes(now.Ticks));
            TryRun(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(HbFile1)!);
                File.WriteAllBytes(HbFile1, enc);
                File.SetAttributes(HbFile1, FileAttributes.Hidden | FileAttributes.System);
            });
            TryRun(() =>
            {
                File.WriteAllBytes(HbFile2, enc);
                File.SetAttributes(HbFile2, FileAttributes.Hidden);
            });
            TryRun(() =>
            {
                using var k = Registry.CurrentUser.CreateSubKey(RegBase);
                k?.SetValue(RegVal, Convert.ToBase64String(enc));
            });
        }

        // ── Kriptografiya yordamchilari ────────────────────────
        private static byte[] AesEncrypt(byte[] data, byte[] key)
        {
            using var aes = Aes.Create();
            aes.Key = key; aes.GenerateIV();
            using var enc = aes.CreateEncryptor();
            return aes.IV.Concat(enc.TransformFinalBlock(data, 0, data.Length)).ToArray();
        }

        private static byte[] AesDecrypt(byte[] data, byte[] key)
        {
            using var aes = Aes.Create();
            aes.Key = key; aes.IV = data[..16];
            using var dec = aes.CreateDecryptor();
            return dec.TransformFinalBlock(data, 16, data.Length - 16);
        }

        private static readonly byte[] _xk = { 0x5E, 0x29, 0x87, 0xF1, 0x3C, 0x6A, 0xB4, 0xD0 };
        private static byte[] XorCrypt(byte[] d)
        {
            var r = new byte[d.Length];
            for (int i = 0; i < d.Length; i++) r[i] = (byte)(d[i] ^ _xk[i % _xk.Length]);
            return r;
        }

        private static uint ReadU32(byte[] b, int o) =>
            ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

        private static string Clean(string s) =>
            new string((s ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());

        private static byte[] FromB64Url(string s)
        {
            string t = s.Replace('-', '+').Replace('_', '/');
            switch (t.Length % 4)
            {
                case 2: t += "=="; break;
                case 3: t += "="; break;
            }
            return Convert.FromBase64String(t);
        }

        private static string BytesToHex(byte[] b) =>
            string.Concat(b.Select(x => x.ToString("X2")));

        private static byte[] HexToBytes(string hex)
        {
            var b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
                b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return b;
        }

        private static void TryAdd(List<string> list, Func<string?> fn)
        {
            try { var v = fn(); if (!string.IsNullOrWhiteSpace(v)) list.Add(v!); }
            catch { }
        }

        private static void TryRun(Action a) { try { a(); } catch { } }

        private static void AddDate(List<DateTime> list, DateTime? dt)
        {
            if (dt.HasValue && dt.Value > DateTime.MinValue && dt.Value < DateTime.MaxValue)
                list.Add(dt.Value);
        }
    }
}
