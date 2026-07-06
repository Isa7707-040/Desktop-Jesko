using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace StoreSystem.Desktop
{
    // ═════════════════════════════════════════════════════
    //  ExcelExport — hech qanday NuGet kutubxonasisiz haqiqiy .xlsx fayl yaratadi.
    //  .xlsx aslida ZIP ichidagi XML fayllar to'plami. Biz uni qo'lda yasaymiz:
    //   • sarlavha qatori QALIN va rangli (chiroyli)
    //   • raqamlar haqiqiy son bo'lib yoziladi (Excel'da yig'indi olish mumkin)
    //   • ustun kengligi matnga qarab avtomatik
    // ═════════════════════════════════════════════════════
    public static class ExcelExport
    {
        // Foydalanuvchidan joy so'rab, faylni saqlaydi va ochishni taklif qiladi.
        public static void Export(Window? owner, string baseName, string sheetName,
                                  IList<string> headers, IEnumerable<IList<object?>> rows)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Excel faylga saqlash",
                Filter = "Excel fayl (*.xlsx)|*.xlsx",
                FileName = $"{Safe(baseName)}_{DateTime.Now:yyyy-MM-dd_HH-mm}.xlsx",
                DefaultExt = ".xlsx",
                AddExtension = true
            };

            bool? ok = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
            if (ok != true) return;

            Save(dlg.FileName, sheetName, headers, rows);

            var open = MessageBox.Show("Excel fayl saqlandi ✅\n\nHoziroq ochilsinmi?",
                "Tayyor", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (open == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); }
                catch (Exception ex)
                {
                    MessageBox.Show("Faylni ochib bo'lmadi: " + ex.Message, "Diqqat",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        // .xlsx faylni diskka yozadi.
        public static void Save(string path, string sheetName,
                                IList<string> headers, IEnumerable<IList<object?>> rows)
        {
            var data = rows.Select(r => r ?? new List<object?>()).ToList();
            string sheet = SanitizeSheet(sheetName);
            var enc = new UTF8Encoding(false);

            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

            void Write(string entry, string content)
            {
                var e = zip.CreateEntry(entry, CompressionLevel.Optimal);
                using var w = new StreamWriter(e.Open(), enc);
                w.Write(content);
            }

            Write("[Content_Types].xml", ContentTypes);
            Write("_rels/.rels", RootRels);
            Write("xl/workbook.xml", Workbook(sheet));
            Write("xl/_rels/workbook.xml.rels", WorkbookRels);
            Write("xl/styles.xml", StylesXml);
            Write("xl/worksheets/sheet1.xml", Sheet(headers, data));
        }

        // ── Varaq (sheet) XML ───────────────────────────────────────
        private static string Sheet(IList<string> headers, List<IList<object?>> data)
        {
            int cols = headers.Count;
            var widths = new int[cols];
            for (int c = 0; c < cols; c++) widths[c] = (headers[c] ?? "").Length;
            foreach (var row in data)
                for (int c = 0; c < cols && c < row.Count; c++)
                {
                    int len = (row[c]?.ToString() ?? "").Length;
                    if (len > widths[c]) widths[c] = len;
                }

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

            sb.Append("<cols>");
            for (int c = 0; c < cols; c++)
            {
                double w = Math.Min(60, Math.Max(10, widths[c] + 3));
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{w.ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols>");

            sb.Append("<sheetData>");

            // Sarlavha qatori (qalin, rangli) — style s=\"1\"
            sb.Append("<row r=\"1\">");
            for (int c = 0; c < cols; c++)
                sb.Append($"<c r=\"{Col(c)}1\" t=\"inlineStr\" s=\"1\"><is><t xml:space=\"preserve\">{Esc(headers[c] ?? "")}</t></is></c>");
            sb.Append("</row>");

            int r = 2;
            foreach (var row in data)
            {
                sb.Append($"<row r=\"{r}\">");
                for (int c = 0; c < cols; c++)
                    sb.Append(Cell(Col(c) + r.ToString(CultureInfo.InvariantCulture), c < row.Count ? row[c] : null));
                sb.Append("</row>");
                r++;
            }

            sb.Append("</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string Cell(string reference, object? v)
        {
            if (v == null) return $"<c r=\"{reference}\"/>";
            switch (v)
            {
                case bool b:
                    return Inline(reference, b ? "Ha" : "Yo'q");
                case DateTime dt:
                    return Inline(reference, dt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture));
                case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                    double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    return $"<c r=\"{reference}\"><v>{d.ToString(CultureInfo.InvariantCulture)}</v></c>";
                default:
                    return Inline(reference, v.ToString() ?? "");
            }
        }

        private static string Inline(string reference, string text) =>
            $"<c r=\"{reference}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(text)}</t></is></c>";

        // ── Sobit (constant) qismlar ──────────────────────────────────
        private const string ContentTypes =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
            "</Types>";

        private const string RootRels =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>";

        private const string WorkbookRels =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
            "</Relationships>";

        private const string StylesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<fonts count=\"2\">" +
            "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
            "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
            "</fonts>" +
            "<fills count=\"3\">" +
            "<fill><patternFill patternType=\"none\"/></fill>" +
            "<fill><patternFill patternType=\"gray125\"/></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1F2A44\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
            "</fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"2\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
            "</cellXfs>" +
            "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
            "</styleSheet>";

        private static string Workbook(string sheetName) =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
            "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            "<sheets><sheet name=\"" + Esc(sheetName) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
            "</workbook>";

        // ── Yordamchilar ──────────────────────────────────────────
        private static string Col(int index) // 0-asosli -> A, B, ... AA, AB
        {
            index++;
            string s = "";
            while (index > 0)
            {
                int m = (index - 1) % 26;
                s = (char)('A' + m) + s;
                index = (index - 1) / 26;
            }
            return s;
        }

        private static string Esc(string s) => (s ?? "")
            .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
            .Replace("\"", "&quot;");

        private static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return string.IsNullOrWhiteSpace(s) ? "Hisobot" : s;
        }

        private static string SanitizeSheet(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) s = "Sheet1";
            foreach (char c in new[] { ':', '\\', '/', '?', '*', '[', ']' })
                s = s.Replace(c, ' ');
            return s.Length > 31 ? s.Substring(0, 31) : s;
        }
    }
}
