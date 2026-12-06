using System.Drawing.Printing;

namespace YasiruMotorsPOS.Printing;

/// <summary>Prints a sales invoice on a 58 mm / 80 mm thermal receipt printer (or any printer).</summary>
public static class InvoicePrinter
{
    private sealed class Line
    {
        public string Left, Right;
        public Font Font;
        public bool Center, Separator;
    }

    /// <param name="preview">true = open print preview; false = print straight away.</param>
    /// <param name="choosePrinter">true = show the Windows Print dialog first so the user can pick the printer.</param>
    public static void Print(string invoiceNo, bool preview, bool choosePrinter = false)
    {
        if (PrinterSettings.InstalledPrinters.Count == 0)
            throw new BusinessException("No printer is installed on this PC.\n\nAdd a printer in Windows: Settings > Bluetooth & devices > Printers & scanners, then try again.");

        using var doc = BuildDocument(invoiceNo);
        EnsureValidPrinter(doc);
        ApplyPrinterPaper(doc);

        if (choosePrinter)
        {
            using var pd = new PrintDialog { Document = doc, UseEXDialog = true, AllowSomePages = false, AllowSelection = false };
            if (pd.ShowDialog() != DialogResult.OK) return;   // user cancelled
        }

        if (preview)
        {
            using var dlg = new PrintPreviewDialog { Document = doc, Width = 520, Height = 760, StartPosition = FormStartPosition.CenterScreen };
            dlg.ShowDialog();
        }
        else
        {
            try { doc.Print(); }
            catch (InvalidPrinterException)
            {
                throw new BusinessException("The selected printer is not available.\n\nCheck that it is turned on and connected, or choose another printer in Shop Settings.");
            }
            catch (Exception ex) when (ex is not BusinessException)
            {
                // "A StartDocPrinter call was not issued" etc. - usually the driver rejected the custom receipt paper size.
                // Retry once with the printer's own default paper (the receipt is drawn at the left, so it still prints).
                try
                {
                    doc.DefaultPageSettings.PaperSize = doc.PrinterSettings.DefaultPageSettings.PaperSize;
                    doc.Print();
                }
                catch (Exception)
                {
                    throw new BusinessException(
                        "Windows could not start the print job on \"" + doc.PrinterSettings.PrinterName + "\".\n\n" +
                        "Please check:\n" +
                        "1. The printer is turned on, connected and not offline / paused.\n" +
                        "2. It is not a virtual printer (OneNote, XPS, PDF) set as the default.\n" +
                        "3. Clear the print queue and restart the \"Print Spooler\" service.\n\n" +
                        "Details: " + ex.Message);
                }
            }
        }
    }

    /// <summary>Uses a paper size defined by the printer driver when its width matches the receipt roll (58/80 mm) - drivers often reject custom sizes.</summary>
    private static void ApplyPrinterPaper(PrintDocument doc)
    {
        try
        {
            var cur = doc.DefaultPageSettings.PaperSize;
            foreach (PaperSize ps in doc.PrinterSettings.PaperSizes)
            {
                if (Math.Abs(ps.Width - cur.Width) <= 15) { doc.DefaultPageSettings.PaperSize = ps; return; }
            }
        }
        catch { /* keep the custom size */ }
    }

    /// <summary>If the printer saved in Shop Settings was removed/renamed, fall back to the Windows default printer.</summary>
    private static void EnsureValidPrinter(PrintDocument doc)
    {
        if (doc.PrinterSettings.IsValid) return;
        var def = new PrinterSettings();                       // Windows default printer
        if (def.IsValid) { doc.PrinterSettings.PrinterName = def.PrinterName; return; }
        doc.PrinterSettings.PrinterName = PrinterSettings.InstalledPrinters[0];
    }

    /// <summary>Builds the receipt as a PrintDocument (used for printing and preview).</summary>
    public static PrintDocument BuildDocument(string invoiceNo)
    {
        var sale = Db.Row(@"SELECT s.*, c.CustomerName, c.PhoneNumber, c.OutstandingBalance, u.FullName AS Cashier
                            FROM Sales s JOIN Customers c ON c.CustomerId = s.CustomerId JOIN Users u ON u.UserId = s.UserId
                            WHERE s.InvoiceNumber = @i", ("@i", invoiceNo))
                   ?? throw new BusinessException($"Invoice {invoiceNo} was not found.");
        var items = Db.Query(@"SELECT p.ProductName, p.PartNumber, si.Quantity, si.UnitPrice, si.DiscountAmount, si.LineTotal
                               FROM SaleItems si JOIN Products p ON p.ProductId = si.ProductId
                               WHERE si.InvoiceNumber = @i ORDER BY si.Id", ("@i", invoiceNo));
        var payments = Db.Query("SELECT Method, Amount, Reference FROM SalePayments WHERE InvoiceNumber = @i ORDER BY Id", ("@i", invoiceNo));

        var st = AppConfig.Settings;
        var narrow = st.ReceiptPaperWidthMm <= 58;
        var fTitle = Theme.F(narrow ? 11f : 13f, FontStyle.Bold);
        var fBold = Theme.F(narrow ? 7.5f : 8.5f, FontStyle.Bold);
        var fBody = Theme.F(narrow ? 7f : 8f);
        var fBig = Theme.F(narrow ? 9f : 10.5f, FontStyle.Bold);

        var lines = new List<Line>();
        void C(string t, Font f) => lines.Add(new Line { Left = t, Font = f, Center = true });
        void LR(string l, string r, Font f = null) => lines.Add(new Line { Left = l, Right = r, Font = f ?? fBody });
        void Sep() => lines.Add(new Line { Separator = true, Font = fBody });

        C(st.ShopName, fTitle);
        if (!string.IsNullOrWhiteSpace(st.ShopAddress))
            foreach (var addr in st.ShopAddress.Split(new[] { '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                C(addr, fBody);
        if (!string.IsNullOrWhiteSpace(st.ShopPhone)) C("Tel: " + st.ShopPhone, fBody);
        C(Conv.Str(sale["Status"]) == "Completed" ? "SALES INVOICE" : "INVOICE - " + Conv.Str(sale["Status"]).ToUpper(), fBold);
        Sep();
        LR("Invoice: " + invoiceNo, Convert.ToDateTime(sale["SaleDate"]).ToString("dd/MM/yyyy hh:mm tt"));
        LR("Cashier: " + Conv.Str(sale["Cashier"]), Conv.Str(sale["PriceType"]));
        if (Conv.Str(sale["CustomerId"]) != Constants.WalkInCustomerId)
            LR("Customer: " + Conv.Str(sale["CustomerName"]), Conv.Str(sale["PhoneNumber"]));
        if (Conv.Str(sale["BikeNumber"]).Length > 0) LR("Bike No: " + Conv.Str(sale["BikeNumber"]), "");
        Sep();
        LR("Item", "Amount", fBold);
        Sep();
        int count = 0, qtyTotal = 0;
        foreach (DataRow r in items.Rows)
        {
            count++;
            var qty = Conv.Int(r["Quantity"]);
            qtyTotal += qty;
            lines.Add(new Line { Left = $"{count}. {r["ProductName"]}", Font = fBold });
            LR($"   {qty} x {Ui.Money(Conv.Dec(r["UnitPrice"]))}", Ui.Money(Conv.Dec(r["LineTotal"])));
            var disc = Conv.Dec(r["DiscountAmount"]);
            if (disc > 0) LR("   Discount", "-" + Ui.Money(disc));
        }
        Sep();
        LR($"Items: {count}   Qty: {qtyTotal}", "");
        LR("Sub Total", Ui.Money(Conv.Dec(sale["SubTotal"])));
        if (Conv.Dec(sale["ItemDiscount"]) > 0) LR("Item Discount", "-" + Ui.Money(Conv.Dec(sale["ItemDiscount"])));
        if (Conv.Dec(sale["BillDiscount"]) > 0) LR("Bill Discount", "-" + Ui.Money(Conv.Dec(sale["BillDiscount"])));
        LR("NET TOTAL", "Rs. " + Ui.Money(Conv.Dec(sale["NetTotal"])), fBig);
        Sep();
        foreach (DataRow p in payments.Rows)
        {
            var refText = Conv.Str(p["Reference"]);
            LR(Conv.Str(p["Method"]) + (refText.Length > 0 && refText != "Advance" ? $" ({refText})" : ""), Ui.Money(Conv.Dec(p["Amount"])));
        }
        LR("Tendered", Ui.Money(Conv.Dec(sale["TenderedAmount"])));
        if (Conv.Dec(sale["ChangeAmount"]) > 0) LR("Change", Ui.Money(Conv.Dec(sale["ChangeAmount"])), fBold);
        if (Conv.Dec(sale["CreditAmount"]) > 0)
        {
            LR("Credit (this bill)", Ui.Money(Conv.Dec(sale["CreditAmount"])), fBold);
            LR("Total outstanding", Ui.Money(Conv.Dec(sale["OutstandingBalance"])));
        }
        var savings = Conv.Dec(sale["ItemDiscount"]) + Conv.Dec(sale["BillDiscount"]);
        if (savings > 0) { Sep(); C($"You saved Rs. {Ui.Money(savings)}", fBold); }
        Sep();
        if (!string.IsNullOrWhiteSpace(st.ReceiptFooter)) C(st.ReceiptFooter, fBody);
        C("Goods once sold are exchangeable within 7 days with the bill.", fBody);
        C(" ", fBody);

        // paper size in 1/100 inch
        var widthIn = (int)Math.Round(st.ReceiptPaperWidthMm / 25.4 * 100);
        const int margin = 8;
        var doc = new PrintDocument { DocumentName = "Invoice " + invoiceNo };
        if (!string.IsNullOrWhiteSpace(st.ReceiptPrinterName)) doc.PrinterSettings.PrinterName = st.ReceiptPrinterName;
        var heightIn = 40 + lines.Sum(l => (int)(l.Font.GetHeight(100) + 2) * (l.Center ? 2 : 1)) + 60;
        doc.DefaultPageSettings.PaperSize = new PaperSize("Receipt", widthIn, Math.Max(heightIn, 300));
        doc.DefaultPageSettings.Margins = new Margins(margin, margin, margin, margin);
        doc.OriginAtMargins = false;

        doc.PrintPage += (s, e) =>
        {
            var g = e.Graphics;
            // Receipt printers only print inside their "printing width" (e.g. 72 mm on an 80 mm roll), so anything drawn
            // outside it is cut off. Use the width the driver reports; ReceiptPrintWidthMm in appsettings.json can override it.
            float avail = e.PageSettings.PrintableArea.Width > 0 ? e.PageSettings.PrintableArea.Width : widthIn;
            float usable = st.ReceiptPrintWidthMm > 0
                ? (float)(st.ReceiptPrintWidthMm / 25.4 * 100)
                : Math.Min(avail, widthIn * 0.88f);
            float x = margin + (float)(st.ReceiptLeftOffsetMm / 25.4 * 100), w = usable - margin * 2, y = margin;
            using var pen = new Pen(Color.Black) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
            var sfRight = new StringFormat { Alignment = StringAlignment.Far };
            foreach (var l in lines)
            {
                var h = l.Font.GetHeight(g) + 2;
                if (l.Separator) { g.DrawLine(pen, x, y + h / 2, x + w, y + h / 2); y += h; continue; }
                if (l.Center)
                {
                    var size = g.MeasureString(l.Left, l.Font, (int)w, sfCenter);
                    g.DrawString(l.Left, l.Font, Brushes.Black, new RectangleF(x, y, w, size.Height), sfCenter);
                    y += Math.Max(h, size.Height);
                    continue;
                }
                var rightW = string.IsNullOrEmpty(l.Right) ? 0 : g.MeasureString(l.Right, l.Font).Width + 4;
                g.DrawString(l.Left ?? "", l.Font, Brushes.Black, new RectangleF(x, y, w - rightW, h),
                    new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                if (!string.IsNullOrEmpty(l.Right))
                    g.DrawString(l.Right, l.Font, Brushes.Black, new RectangleF(x, y, w, h), sfRight);
                y += h;
            }
            e.HasMorePages = false;
        };

        return doc;
    }
}