namespace YasiruMotorsPOS.Printing;

/// <summary>
/// Writes a DataTable to a PDF file (A4, auto landscape for wide tables).
/// Self-contained PDF writer - no external library needed. Uses the built-in Helvetica fonts.
/// </summary>
public static class PdfExporter
{
    public static void Export(DataTable table, string title, string subtitle, string path)
    {
        var cols = table.Columns.Cast<DataColumn>().ToList();
        bool landscape = cols.Count > 6;
        var pdf = new SimplePdf(landscape);
        const float margin = 32, fontSize = 8f, headSize = 8.2f, rowH = 15f;
        float pageW = pdf.Width - margin * 2;

        // column widths: measure header + content, cap, then scale to fit the page
        var widths = new float[cols.Count];
        for (int c = 0; c < cols.Count; c++)
        {
            float w = SimplePdf.TextWidth(cols[c].ColumnName, headSize, true) + 10;
            foreach (DataRow r in table.Rows.Cast<DataRow>().Take(400))
                w = Math.Max(w, Math.Min(230, SimplePdf.TextWidth(ExportFormat.Cell(r[c]), fontSize, false) + 10));
            widths[c] = w;
        }
        var sum = widths.Sum();
        for (int c = 0; c < widths.Length; c++) widths[c] = widths[c] * pageW / sum;

        float headerTop = 108;
        int rowsPerPage = Math.Max(1, (int)((pdf.Height - headerTop - margin - 20) / rowH));
        int totalPages = Math.Max(1, (int)Math.Ceiling(table.Rows.Count / (double)rowsPerPage));
        var printed = DateTime.Now.ToString("dd/MM/yyyy hh:mm tt", CultureInfo.InvariantCulture);
        var headFill = Color.FromArgb(30, 41, 59);
        var altFill = Color.FromArgb(241, 245, 249);

        for (int p = 0; p < totalPages; p++)
        {
            pdf.NewPage();
            float y = margin;
            pdf.Text(margin, y, AppConfig.Settings.ShopName, 9, true, Color.FromArgb(220, 38, 38));
            pdf.TextRight(pdf.Width - margin, y, $"Printed {printed}   Page {p + 1} of {totalPages}", 8, false, Color.Gray);
            y += 18;
            pdf.Text(margin, y, title, 15, true, Color.Black);
            y += 22;
            if (!string.IsNullOrEmpty(subtitle))
                foreach (var line in Wrap(subtitle, 8.5f, pageW).Take(3)) { pdf.Text(margin, y, line, 8.5f, false, Color.DimGray); y += 12; }
            y = Math.Max(y + 6, headerTop - rowH - 4);

            // header row
            pdf.Rect(margin, y, pageW, rowH + 2, headFill);
            float x = margin;
            for (int c = 0; c < cols.Count; c++)
            {
                var text = Fit(cols[c].ColumnName, headSize, true, widths[c] - 6);
                if (ExportFormat.IsNumeric(cols[c])) pdf.TextRight(x + widths[c] - 3, y + 4, text, headSize, true, Color.White);
                else pdf.Text(x + 3, y + 4, text, headSize, true, Color.White);
                x += widths[c];
            }
            y += rowH + 2;

            int start = p * rowsPerPage, end = Math.Min(table.Rows.Count, start + rowsPerPage);
            for (int r = start; r < end; r++)
            {
                if ((r - start) % 2 == 1) pdf.Rect(margin, y, pageW, rowH, altFill);
                x = margin;
                for (int c = 0; c < cols.Count; c++)
                {
                    var text = Fit(ExportFormat.Cell(table.Rows[r][c]), fontSize, false, widths[c] - 6);
                    if (ExportFormat.IsNumeric(cols[c])) pdf.TextRight(x + widths[c] - 3, y + 4, text, fontSize, false, Color.Black);
                    else pdf.Text(x + 3, y + 4, text, fontSize, false, Color.Black);
                    x += widths[c];
                }
                y += rowH;
            }
            pdf.Line(margin, y, margin + pageW, y, Color.LightGray);
            if (p == totalPages - 1)
                pdf.Text(margin, y + 8, $"Total rows: {table.Rows.Count}", 8, false, Color.DimGray);
        }
        pdf.Save(path);
    }

    private static string Fit(string s, float size, bool bold, float maxW)
    {
        if (SimplePdf.TextWidth(s, size, bold) <= maxW) return s;
        while (s.Length > 1 && SimplePdf.TextWidth(s + "...", size, bold) > maxW) s = s.Substring(0, s.Length - 1);
        return s + "...";
    }

    private static IEnumerable<string> Wrap(string text, float size, float maxW)
    {
        foreach (var para in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in para.Split(' '))
            {
                var test = line.Length == 0 ? word : line + " " + word;
                if (SimplePdf.TextWidth(test, size, false) > maxW && line.Length > 0) { yield return line; line = word; }
                else line = test;
            }
            yield return line;
        }
    }
}

/// <summary>Minimal PDF 1.4 writer: text (Helvetica / Helvetica-Bold), filled rectangles and lines.</summary>
public sealed class SimplePdf
{
    public float Width { get; }
    public float Height { get; }
    private readonly List<StringBuilder> _pages = new List<StringBuilder>();
    private StringBuilder _cur;

    // Helvetica glyph widths (1/1000 em) for ASCII 32..126 - from the standard AFM metrics
    private static readonly int[] Helv =
    {
        278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,556,556,556,556,556,556,556,556,556,556,
        278,278,584,584,584,556,1015,667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,667,778,722,667,
        611,722,667,944,667,667,611,278,278,278,469,556,333,556,556,500,556,556,278,556,556,222,222,500,222,833,
        556,556,556,556,333,500,278,556,500,722,500,500,500,334,260,334,584
    };
    private static readonly int[] HelvBold =
    {
        278,333,474,556,556,889,722,238,333,333,389,584,278,333,278,278,556,556,556,556,556,556,556,556,556,556,
        333,333,584,584,584,611,975,722,722,722,722,667,611,778,722,278,556,722,611,833,722,778,667,778,722,667,
        611,722,667,944,667,667,611,333,278,333,584,556,333,556,611,556,611,556,333,611,611,278,278,556,278,889,
        611,611,611,611,389,556,333,611,556,778,556,556,500,389,280,389,584
    };

    public SimplePdf(bool landscape)
    {
        Width = landscape ? 842 : 595;
        Height = landscape ? 595 : 842;
    }

    public static float TextWidth(string s, float size, bool bold)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        var table = bold ? HelvBold : Helv;
        int total = 0;
        foreach (var ch in s) total += ch >= 32 && ch <= 126 ? table[ch - 32] : 556;
        return total * size / 1000f;
    }

    public void NewPage()
    {
        _cur = new StringBuilder();
        _pages.Add(_cur);
    }

    private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Rgb(Color c) => $"{N(c.R / 255f)} {N(c.G / 255f)} {N(c.B / 255f)}";

    private static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s ?? "")
        {
            if (ch == '\\' || ch == '(' || ch == ')') sb.Append('\\').Append(ch);
            else if (ch < 32) sb.Append(' ');
            else if (ch > 255) sb.Append('?');
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    /// <summary>Draws text; y is the top of the text measured from the top of the page.</summary>
    public void Text(float x, float y, string s, float size, bool bold, Color color)
    {
        float baseline = Height - y - size * 0.8f;
        _cur.Append($"BT /{(bold ? "F2" : "F1")} {N(size)} Tf {Rgb(color)} rg {N(x)} {N(baseline)} Td ({Escape(s)}) Tj ET\n");
    }

    public void TextRight(float right, float y, string s, float size, bool bold, Color color) =>
        Text(right - TextWidth(s, size, bold), y, s, size, bold, color);

    public void Rect(float x, float y, float w, float h, Color fill) =>
        _cur.Append($"{Rgb(fill)} rg {N(x)} {N(Height - y - h)} {N(w)} {N(h)} re f\n");

    public void Line(float x1, float y1, float x2, float y2, Color color) =>
        _cur.Append($"{Rgb(color)} RG 0.5 w {N(x1)} {N(Height - y1)} m {N(x2)} {N(Height - y2)} l S\n");

    public void Save(string path)
    {
        if (_pages.Count == 0) NewPage();
        var objects = new List<byte[]>();
        int pageCount = _pages.Count;
        // object numbers: 1 catalog, 2 pages, 3 font F1, 4 font F2, then (page, content) pairs
        var kids = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{5 + i * 2} 0 R"));
        objects.Add(Latin("<< /Type /Catalog /Pages 2 0 R >>"));
        objects.Add(Latin($"<< /Type /Pages /Kids [{kids}] /Count {pageCount} >>"));
        objects.Add(Latin("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        objects.Add(Latin("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
        for (int i = 0; i < pageCount; i++)
        {
            int contentObj = 6 + i * 2;
            objects.Add(Latin($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(Width)} {N(Height)}] " +
                              $"/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObj} 0 R >>"));
            var content = Latin(_pages[i].ToString());
            var stream = new List<byte>();
            stream.AddRange(Latin($"<< /Length {content.Length} >>\nstream\n"));
            stream.AddRange(content);
            stream.AddRange(Latin("\nendstream"));
            objects.Add(stream.ToArray());
        }

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        var offsets = new List<long>();
        void W(byte[] b) => fs.Write(b, 0, b.Length);
        W(Latin("%PDF-1.4\n%âãÏÓ\n"));
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(fs.Position);
            W(Latin($"{i + 1} 0 obj\n"));
            W(objects[i]);
            W(Latin("\nendobj\n"));
        }
        long xref = fs.Position;
        var sb = new StringBuilder();
        sb.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
        sb.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        W(Latin(sb.ToString()));
    }

    /// <summary>Latin-1 bytes (characters above 255 become '?').</summary>
    private static byte[] Latin(string s)
    {
        var b = new byte[s.Length];
        for (int i = 0; i < s.Length; i++) b[i] = s[i] <= 255 ? (byte)s[i] : (byte)'?';
        return b;
    }
}
