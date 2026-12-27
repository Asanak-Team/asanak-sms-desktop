using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace AsanakSmsPanel.Services
{
    public class ExcelTableData
    {
        public List<string> Headers { get; set; }
        public List<List<string>> Rows { get; set; }
        public bool HasHeaderRow { get; set; }

        public ExcelTableData()
        {
            Headers = new List<string>();
            Rows = new List<List<string>>();
        }
    }

    public static class ExcelImportExportService
    {
        public static ExcelTableData ReadTable(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("فایل انتخاب‌شده یافت نشد.", filePath);
            }

            string ext = Path.GetExtension(filePath);
            if (ext != null) ext = ext.ToLowerInvariant();

            List<List<string>> rawRows;
            if (ext == ".xlsx")
            {
                rawRows = ReadXlsxRows(filePath);
            }
            else if (ext == ".csv" || ext == ".txt")
            {
                rawRows = ReadCsvRows(filePath);
            }
            else if (ext == ".xls")
            {
                rawRows = ReadXlsViaOleDb(filePath);
            }
            else
            {
                throw new NotSupportedException("فرمت فایل پشتیبانی نمی‌شود. لطفاً از فایل با پسوند .xlsx یا .csv استفاده کنید.");
            }

            return NormalizeTable(rawRows);
        }

        private static ExcelTableData NormalizeTable(List<List<string>> rawRows)
        {
            ExcelTableData table = new ExcelTableData();
            if (rawRows == null || rawRows.Count == 0)
            {
                return table;
            }

            int maxCols = 0;
            for (int i = 0; i < rawRows.Count; i++)
            {
                if (rawRows[i].Count > maxCols)
                {
                    maxCols = rawRows[i].Count;
                }
            }
            if (maxCols == 0)
            {
                return table;
            }

            // Remove completely empty rows
            List<List<string>> nonEmpty = new List<List<string>>();
            for (int i = 0; i < rawRows.Count; i++)
            {
                List<string> row = rawRows[i];
                bool hasValue = false;
                for (int c = 0; c < row.Count; c++)
                {
                    if (!string.IsNullOrWhiteSpace(row[c]))
                    {
                        hasValue = true;
                        break;
                    }
                }
                if (hasValue)
                {
                    while (row.Count < maxCols) row.Add(string.Empty);
                    nonEmpty.Add(row);
                }
            }

            if (nonEmpty.Count == 0)
            {
                return table;
            }

            // Detect if first row looks like header (contains non-numeric descriptive text)
            List<string> firstRow = nonEmpty[0];
            bool looksLikeHeader = false;
            if (nonEmpty.Count > 1)
            {
                for (int c = 0; c < firstRow.Count; c++)
                {
                    string cell = (firstRow[c] ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(cell)) continue;
                    string digitsOnly = PersianUtils.CleanPhoneNumber(cell);
                    if (digitsOnly.Length < cell.Length && cell.Length <= 40)
                    {
                        looksLikeHeader = true;
                        break;
                    }
                }
            }

            table.HasHeaderRow = looksLikeHeader;
            if (looksLikeHeader)
            {
                for (int c = 0; c < maxCols; c++)
                {
                    string h = (firstRow[c] ?? string.Empty).Trim();
                    table.Headers.Add(string.IsNullOrEmpty(h) ? string.Format("ستون {0}", c + 1) : h);
                }
                for (int r = 1; r < nonEmpty.Count; r++)
                {
                    table.Rows.Add(nonEmpty[r]);
                }
            }
            else
            {
                for (int c = 0; c < maxCols; c++)
                {
                    table.Headers.Add(string.Format("ستون {0}", c + 1));
                }
                table.Rows.AddRange(nonEmpty);
            }

            return table;
        }

        private static List<List<string>> ReadXlsxRows(string filePath)
        {
            List<List<string>> rows = new List<List<string>>();
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                List<string> sharedStrings = ReadSharedStrings(archive);
                string sheetEntryPath = ResolveFirstWorksheetPath(archive);
                ZipArchiveEntry sheetEntry = archive.GetEntry(sheetEntryPath);
                if (sheetEntry == null)
                {
                    throw new InvalidDataException("شیت اکسل در فایل یافت نشد.");
                }

                using (Stream sheetStream = sheetEntry.Open())
                {
                    XDocument doc = XDocument.Load(sheetStream);
                    XNamespace ns = doc.Root != null ? doc.Root.Name.Namespace : XNamespace.None;

                    foreach (XElement rowElem in doc.Descendants(ns + "row"))
                    {
                        List<string> rowValues = new List<string>();
                        int fallbackColIndex = 0;

                        foreach (XElement cellElem in rowElem.Elements(ns + "c"))
                        {
                            XAttribute refAttr = cellElem.Attribute("r");
                            int colIndex = refAttr != null
                                ? GetColumnIndexFromCellRef(refAttr.Value)
                                : fallbackColIndex;

                            while (rowValues.Count <= colIndex)
                            {
                                rowValues.Add(string.Empty);
                            }

                            rowValues[colIndex] = ReadCellValue(cellElem, ns, sharedStrings);
                            fallbackColIndex = colIndex + 1;
                        }

                        rows.Add(rowValues);
                    }
                }
            }
            return rows;
        }

        private static List<string> ReadSharedStrings(ZipArchive archive)
        {
            List<string> list = new List<string>();
            ZipArchiveEntry sstEntry = archive.GetEntry("xl/sharedStrings.xml");
            if (sstEntry == null)
            {
                return list;
            }
            using (Stream s = sstEntry.Open())
            {
                XDocument doc = XDocument.Load(s);
                XNamespace ns = doc.Root != null ? doc.Root.Name.Namespace : XNamespace.None;
                foreach (XElement si in doc.Descendants(ns + "si"))
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (XElement t in si.Descendants(ns + "t"))
                    {
                        sb.Append(t.Value);
                    }
                    list.Add(sb.ToString());
                }
            }
            return list;
        }

        private static string ResolveFirstWorksheetPath(ZipArchive archive)
        {
            try
            {
                ZipArchiveEntry wbEntry = archive.GetEntry("xl/workbook.xml");
                ZipArchiveEntry relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels");
                if (wbEntry != null && relsEntry != null)
                {
                    string firstRid = null;
                    using (Stream wbStream = wbEntry.Open())
                    {
                        XDocument wbDoc = XDocument.Load(wbStream);
                        XNamespace ns = wbDoc.Root != null ? wbDoc.Root.Name.Namespace : XNamespace.None;
                        foreach (XElement sheet in wbDoc.Descendants(ns + "sheet"))
                        {
                            foreach (XAttribute attr in sheet.Attributes())
                            {
                                if (attr.Name.LocalName == "id")
                                {
                                    firstRid = attr.Value;
                                    break;
                                }
                            }
                            if (!string.IsNullOrEmpty(firstRid)) break;
                        }
                    }

                    if (!string.IsNullOrEmpty(firstRid))
                    {
                        using (Stream relStream = relsEntry.Open())
                        {
                            XDocument relDoc = XDocument.Load(relStream);
                            foreach (XElement rel in relDoc.Root.Elements())
                            {
                                XAttribute idAttr = rel.Attribute("Id");
                                XAttribute targetAttr = rel.Attribute("Target");
                                if (idAttr != null && targetAttr != null && idAttr.Value == firstRid)
                                {
                                    string target = targetAttr.Value.Replace('\\', '/').TrimStart('/');
                                    if (!target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
                                    {
                                        target = "xl/" + target;
                                    }
                                    if (archive.GetEntry(target) != null)
                                    {
                                        return target;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            if (archive.GetEntry("xl/worksheets/sheet1.xml") != null)
            {
                return "xl/worksheets/sheet1.xml";
            }

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) &&
                    entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    return entry.FullName;
                }
            }

            return "xl/worksheets/sheet1.xml";
        }

        private static string ReadCellValue(XElement cellElem, XNamespace ns, List<string> sharedStrings)
        {
            XAttribute typeAttr = cellElem.Attribute("t");
            string cellType = typeAttr != null ? typeAttr.Value : string.Empty;

            if (cellType == "inlineStr")
            {
                StringBuilder sb = new StringBuilder();
                foreach (XElement t in cellElem.Descendants(ns + "t"))
                {
                    sb.Append(t.Value);
                }
                return sb.ToString();
            }

            XElement vElem = cellElem.Element(ns + "v");
            if (vElem == null)
            {
                return string.Empty;
            }
            string raw = vElem.Value;

            if (cellType == "s")
            {
                int idx;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) &&
                    idx >= 0 && idx < sharedStrings.Count)
                {
                    return sharedStrings[idx];
                }
                return raw;
            }

            // Handle Excel scientific notation for phone numbers if stored as float (e.g. 9.123456789E9)
            if (string.IsNullOrEmpty(cellType) && (raw.Contains("E") || raw.Contains("e")))
            {
                double d;
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                {
                    if (Math.Abs(d - Math.Truncate(d)) < 0.000001)
                    {
                        return Math.Truncate(d).ToString("0", CultureInfo.InvariantCulture);
                    }
                }
            }

            return raw;
        }

        private static int GetColumnIndexFromCellRef(string cellRef)
        {
            if (string.IsNullOrEmpty(cellRef)) return 0;
            int col = 0;
            for (int i = 0; i < cellRef.Length; i++)
            {
                char ch = char.ToUpperInvariant(cellRef[i]);
                if (ch >= 'A' && ch <= 'Z')
                {
                    col = col * 26 + (ch - 'A' + 1);
                }
                else
                {
                    break;
                }
            }
            return col > 0 ? col - 1 : 0;
        }

        private static List<List<string>> ReadCsvRows(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            string text = DecodeCsvBytes(bytes);

            char delimiter = DetectCsvDelimiter(text);
            List<List<string>> rows = new List<List<string>>();
            List<string> currentRow = new List<string>();
            StringBuilder currentField = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            currentField.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == delimiter)
                    {
                        currentRow.Add(currentField.ToString());
                        currentField.Length = 0;
                    }
                    else if (c == '\r')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                        currentRow.Add(currentField.ToString());
                        currentField.Length = 0;
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else if (c == '\n')
                    {
                        currentRow.Add(currentField.ToString());
                        currentField.Length = 0;
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
            }

            if (currentField.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(currentField.ToString());
                rows.Add(currentRow);
            }

            return rows;
        }

        private static string DecodeCsvBytes(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }
            try
            {
                UTF8Encoding strictUtf8 = new UTF8Encoding(false, true);
                return strictUtf8.GetString(bytes);
            }
            catch
            {
                try
                {
                    return Encoding.GetEncoding(1256).GetString(bytes);
                }
                catch
                {
                    return Encoding.Default.GetString(bytes);
                }
            }
        }

        private static char DetectCsvDelimiter(string text)
        {
            string firstLine = text;
            int nl = text.IndexOf('\n');
            if (nl >= 0) firstLine = text.Substring(0, nl);

            int commas = CountChar(firstLine, ',');
            int semis = CountChar(firstLine, ';');
            int tabs = CountChar(firstLine, '\t');

            if (tabs >= commas && tabs >= semis && tabs > 0) return '\t';
            if (semis > commas) return ';';
            return ',';
        }

        private static int CountChar(string s, char target)
        {
            int count = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == target) count++;
            }
            return count;
        }

        private static List<List<string>> ReadXlsViaOleDb(string filePath)
        {
            string[] connStrings = new string[]
            {
                string.Format("Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\"{0}\";Extended Properties=\"Excel 12.0;HDR=NO;IMEX=1\";", filePath),
                string.Format("Provider=Microsoft.Jet.OLEDB.4.0;Data Source=\"{0}\";Extended Properties=\"Excel 8.0;HDR=NO;IMEX=1\";", filePath)
            };

            Exception lastEx = null;
            for (int i = 0; i < connStrings.Length; i++)
            {
                try
                {
                    using (OleDbConnection conn = new OleDbConnection(connStrings[i]))
                    {
                        conn.Open();
                        DataTable schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, null);
                        if (schema == null || schema.Rows.Count == 0)
                        {
                            throw new InvalidDataException("هیچ شیتی در فایل اکسل یافت نشد.");
                        }
                        string sheetName = Convert.ToString(schema.Rows[0]["TABLE_NAME"], CultureInfo.InvariantCulture);
                        using (OleDbDataAdapter adapter = new OleDbDataAdapter(string.Format("SELECT * FROM [{0}]", sheetName), conn))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);
                            List<List<string>> rows = new List<List<string>>();
                            foreach (DataRow dr in dt.Rows)
                            {
                                List<string> r = new List<string>();
                                for (int c = 0; c < dt.Columns.Count; c++)
                                {
                                    r.Add(dr[c] == DBNull.Value ? string.Empty : Convert.ToString(dr[c], CultureInfo.InvariantCulture));
                                }
                                rows.Add(r);
                            }
                            return rows;
                        }
                    }
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                }
            }

            throw new NotSupportedException(
                "برای خواندن فرمت قدیمی .xls درایور Access/Excel روی ویندوز نصب نیست. لطفاً فایل را در اکسل با فرمت .xlsx یا .csv ذخیره کنید.",
                lastEx);
        }

        public static void WriteSampleXlsx(string filePath, List<List<string>> rows)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteZipEntry(archive, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "</Types>");

                WriteZipEntry(archive, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");

                WriteZipEntry(archive, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                    "<sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                    "</workbook>");

                WriteZipEntry(archive, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                    "</Relationships>");

                StringBuilder sheet = new StringBuilder();
                sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                sheet.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");

                for (int r = 0; r < rows.Count; r++)
                {
                    int rowNum = r + 1;
                    sheet.AppendFormat("<row r=\"{0}\">", rowNum);
                    List<string> row = rows[r];
                    for (int c = 0; c < row.Count; c++)
                    {
                        string cellRef = GetColumnName(c) + rowNum.ToString(CultureInfo.InvariantCulture);
                        string val = SecurityElement.Escape(row[c] ?? string.Empty);
                        sheet.AppendFormat("<c r=\"{0}\" t=\"inlineStr\"><is><t>{1}</t></is></c>", cellRef, val);
                    }
                    sheet.Append("</row>");
                }

                sheet.Append("</sheetData></worksheet>");
                WriteZipEntry(archive, "xl/worksheets/sheet1.xml", sheet.ToString());
            }
        }

        private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using (Stream s = entry.Open())
            using (StreamWriter writer = new StreamWriter(s, new UTF8Encoding(false)))
            {
                writer.Write(content);
            }
        }

        private static string GetColumnName(int index)
        {
            int dividend = index + 1;
            string colName = string.Empty;
            while (dividend > 0)
            {
                int modulo = (dividend - 1) % 26;
                colName = Convert.ToChar(65 + modulo) + colName;
                dividend = (dividend - modulo) / 26;
            }
            return colName;
        }
    }
}
