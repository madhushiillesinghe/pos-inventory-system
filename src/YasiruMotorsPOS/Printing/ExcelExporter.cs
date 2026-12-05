using System.IO.Compression;
using System.Security;

namespace YasiruMotorsPOS.Printing;

/// <summary>
/// Writes a DataTable to a real .xlsx file (Office Open XML) without any external library.
/// Numbers stay numeric so totals / formulas work in Excel.
/// </summary>
public static class ExcelExporter
{
    public static void Export(DataTable table, string title, string subtitle, string path)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
            "</Types>");
        Add(zip, "_rels/.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>");
        Add(zip, "xl/workbook.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            "<sheets><sheet name=\"Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
        Add(zip, "xl/_rels/workbook.xml.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
            "</Relationships>");
        Add(zip, "xl/styles.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.00\"/></numFmts>" +
            "<fonts count=\"4\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
            "<font><b/><sz val=\"15\"/><name val=\"Calibri\"/></font><font><i/><sz val=\"10\"/><color rgb=\"FF555555\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1E293B\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"6\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +                              // 0 normal
            "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +              // 1 title
            "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +              // 2 subtitle
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" + // 3 header
            "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +    // 4 money
            "<xf numFmtId=\"1\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +      // 5 integer
            "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
        Add(zip, "xl/worksheets/sheet1.xml", BuildSheet(table, title, subtitle));
    }

    private static string BuildSheet(DataTable t, string title, string subtitle)
    {
        var cols = t.Columns.Cast<DataColumn>().ToList();
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        const int headerRow = 5;
        sb.Append($"<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"{headerRow}\" topLeftCell=\"A{headerRow + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        sb.Append("<cols>");
        for (int c = 0; c < cols.Count; c++)
        {
            int len = cols[c].ColumnName.Length;
            foreach (DataRow r in t.Rows.Cast<DataRow>().Take(500)) len = Math.Max(len, ExportFormat.Cell(r[c]).Length);
            sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{Math.Min(60, len + 3)}\" customWidth=\"1\"/>");
        }
        sb.Append("</cols><sheetData>");

        void StrCell(string reference, string value, int style) =>
            sb.Append($"<c r=\"{reference}\" t=\"inlineStr\" s=\"{style}\"><is><t xml:space=\"preserve\">{Xml(value)}</t></is></c>");

        sb.Append("<row r=\"1\">"); StrCell("A1", AppConfig.Settings.ShopName + " - " + title, 1); sb.Append("</row>");
        sb.Append("<row r=\"2\">"); StrCell("A2", subtitle ?? "", 2); sb.Append("</row>");
        sb.Append("<row r=\"3\">"); StrCell("A3", "Generated " + DateTime.Now.ToString("dd/MM/yyyy hh:mm tt", CultureInfo.InvariantCulture), 2); sb.Append("</row>");

        sb.Append($"<row r=\"{headerRow}\">");
        for (int c = 0; c < cols.Count; c++) StrCell(ColName(c) + headerRow, cols[c].ColumnName, 3);
        sb.Append("</row>");

        int rowNo = headerRow;
        foreach (DataRow r in t.Rows)
        {
            rowNo++;
            sb.Append($"<row r=\"{rowNo}\">");
            for (int c = 0; c < cols.Count; c++)
            {
                var v = r[c];
                var reference = ColName(c) + rowNo;
                if (v == null || v == DBNull.Value) continue;
                switch (v)
                {
                    case decimal d: sb.Append($"<c r=\"{reference}\" s=\"4\"><v>{d.ToString(CultureInfo.InvariantCulture)}</v></c>"); break;
                    case double d: sb.Append($"<c r=\"{reference}\" s=\"4\"><v>{d.ToString("R", CultureInfo.InvariantCulture)}</v></c>"); break;
                    case float f: sb.Append($"<c r=\"{reference}\" s=\"4\"><v>{f.ToString("R", CultureInfo.InvariantCulture)}</v></c>"); break;
                    case int _:
                    case long _:
                    case short _:
                        sb.Append($"<c r=\"{reference}\" s=\"5\"><v>{Convert.ToString(v, CultureInfo.InvariantCulture)}</v></c>"); break;
                    default: StrCell(reference, ExportFormat.Cell(v), 0); break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (cols.Count > 0 && t.Rows.Count > 0)
            sb.Append($"<autoFilter ref=\"A{headerRow}:{ColName(cols.Count - 1)}{rowNo}\"/>");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static string ColName(int index)
    {
        var s = "";
        index++;
        while (index > 0) { int m = (index - 1) % 26; s = (char)('A' + m) + s; index = (index - 1) / 26; }
        return s;
    }

    private static string Xml(string s)
    {
        var clean = new string((s ?? "").Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20).ToArray());
        return SecurityElement.Escape(clean);
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        w.Write(content);
    }
}
