using System.Drawing.Printing;

namespace YasiruMotorsPOS.Printing;

/// <summary>Prints any DataTable as a paged A4 report (with print preview).</summary>
public static class GridPrinter
{
    public static void Print(DataTable table, string title, string subtitle)
    {
        var cols = table.Columns.Cast<DataColumn>().ToList();
        int row = 0, page = 0;
        float[] widths = null;
        var doc = new PrintDocument { DocumentName = title };
        doc.DefaultPageSettings.Landscape = cols.Count > 6;
        doc.DefaultPageSettings.Margins = new Margins(40, 40, 40, 40);

        var fTitle = Theme.F(14f, FontStyle.Bold);
        var fSub = Theme.F(9f);
        var fHead = Theme.F(8.5f, FontStyle.Bold);
        var fBody = Theme.F(8.5f);

        doc.BeginPrint += (s, e) => { row = 0; page = 0; widths = null; };
        doc.PrintPage += (s, e) =>
        {
            var g = e.Graphics;
            var b = e.MarginBounds;
            float y = b.Top;
            page++;

            if (widths == null)
            {
                // measure columns from header + first rows, then scale to page width
                widths = new float[cols.Count];
                for (int c = 0; c < cols.Count; c++)
                {
                    float w = g.MeasureString(cols[c].ColumnName, fHead).Width + 10;
                    foreach (DataRow r in table.Rows.Cast<DataRow>().Take(300))
                        w = Math.Max(w, Math.Min(260, g.MeasureString(ExportFormat.Cell(r[c]), fBody).Width + 10));
                    widths[c] = w;
                }
                var total = widths.Sum();
                for (int c = 0; c < widths.Length; c++) widths[c] = widths[c] * b.Width / total;
            }

            g.DrawString(AppConfig.Settings.ShopName, fSub, Brushes.Gray, b.Left, y);
            g.DrawString("Printed " + DateTime.Now.ToString("dd/MM/yyyy hh:mm tt") + "   Page " + page, fSub, Brushes.Gray,
                new RectangleF(b.Left, y, b.Width, 20), new StringFormat { Alignment = StringAlignment.Far });
            y += 20;
            g.DrawString(title, fTitle, Brushes.Black, b.Left, y); y += 26;
            if (!string.IsNullOrEmpty(subtitle)) { g.DrawString(subtitle, fSub, Brushes.DimGray, new RectangleF(b.Left, y, b.Width, 36)); y += 34; }

            float rowH = fBody.GetHeight(g) + 6;
            // header
            using (var hb = new SolidBrush(Color.FromArgb(30, 41, 59))) g.FillRectangle(hb, b.Left, y, b.Width, rowH + 2);
            float x = b.Left;
            for (int c = 0; c < cols.Count; c++)
            {
                g.DrawString(cols[c].ColumnName, fHead, Brushes.White, new RectangleF(x + 3, y + 3, widths[c] - 6, rowH),
                    new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, Alignment = ExportFormat.IsNumeric(cols[c]) ? StringAlignment.Far : StringAlignment.Near });
                x += widths[c];
            }
            y += rowH + 2;

            using var alt = new SolidBrush(Color.FromArgb(241, 245, 249));
            while (row < table.Rows.Count)
            {
                if (y + rowH > b.Bottom) { e.HasMorePages = true; return; }
                if (row % 2 == 1) g.FillRectangle(alt, b.Left, y, b.Width, rowH);
                x = b.Left;
                for (int c = 0; c < cols.Count; c++)
                {
                    var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, Alignment = ExportFormat.IsNumeric(cols[c]) ? StringAlignment.Far : StringAlignment.Near };
                    g.DrawString(ExportFormat.Cell(table.Rows[row][c]), fBody, Brushes.Black, new RectangleF(x + 3, y + 3, widths[c] - 6, rowH), sf);
                    x += widths[c];
                }
                y += rowH;
                row++;
            }
            g.DrawString($"Total rows: {table.Rows.Count}", fSub, Brushes.DimGray, b.Left, y + 6);
            e.HasMorePages = false;
        };

        using var dlg = new PrintPreviewDialog { Document = doc, Width = 1000, Height = 760, StartPosition = FormStartPosition.CenterScreen };
        ((Form)dlg).WindowState = FormWindowState.Maximized;
        dlg.ShowDialog();
        doc.Dispose();
    }
}
