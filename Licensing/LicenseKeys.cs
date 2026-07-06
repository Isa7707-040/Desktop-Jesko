namespace StoreSystem.Desktop
{
    /// <summary>
    /// Litsenziya OCHIQ kaliti (faqat imzoni TEKSHIRISH uchun).
    /// ════════════════════════════════════════════════════════════════════
    ///  BIR MARTALIK SOZLASH:
    ///   1) "LicenseGenerator" ilovasini birinchi marta oching.
    ///   2) Yuqoridagi "OCHIQ KALIT" matnini to'liq nusxalang.
    ///   3) Pastdagi PublicKeyB64 ichiga (tirnoq orasiga) qo'ying.
    ///   4) Desktop ilovani qayta yig'ing (1-SETUP-YASASH.bat).
    ///  Bu kalitda hech qanday sir yo'q — uni Desktopga qo'yish xavfsiz.
    /// ════════════════════════════════════════════════════════════════════
    /// </summary>
    internal static class LicenseKeys
    {
        public const string PublicKeyB64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEe5ysh4Un2iEejY66juZ3v1NoYL0FXRYvNOhD2jqY5vsnjOvPvuCKLWF5Y+XGvCWGldaXfFfhE/DnzgfW6Cw8tA==";

        public static bool IsConfigured =>
            PublicKeyB64.Length > 50 && !PublicKeyB64.StartsWith("PASTE");
    }
}
