namespace YasiruMotorsPOS.Reports;

public sealed class ReportArgs
{
    public DateTime From;          // inclusive (date)
    public DateTime To;            // inclusive (date)
    public string Option;          // extra option chosen by the user (sort by / threshold)
    public DateTime ToExclusive => To.Date.AddDays(1);
}

public sealed class ReportResult
{
    public DataTable Table;
    public string Summary;
}

public enum DatePreset { Today, ThisWeek, ThisMonth, ThisYear, Last30Days, Last90Days, Last12Months, Last5Years }

public sealed class ReportDef
{
    public string Module;
    public string Name;
    public DatePreset Preset = DatePreset.ThisMonth;
    public bool UsesDates = true;
    public string OptionLabel;
    public string[] Options;
    public Func<ReportArgs, ReportResult> Run;
    public override string ToString() => Name;
}

/// <summary>All reports in one place. Each report form shows the reports of one module.</summary>
public static class ReportCatalog
{
    public const string Sales = "Sales Reports";
    public const string Purchases = "Purchase Reports";
    public const string Profit = "Profit Reports";
    public const string BestSelling = "Best Selling Products";
    public const string SlowMoving = "Slow Moving Products";

    public static readonly string[] Modules = { Sales, Purchases, Profit, BestSelling, SlowMoving };

    private static List<ReportDef> _all;
    public static List<ReportDef> All => _all ??= Build();
    public static List<ReportDef> For(string module) => All.Where(r => r.Module == module).ToList();

    // ---------- period expressions (fixed SQL fragments, never user input) ----------
    private static string Day(string col) => $"CONVERT(varchar(10), {col}, 23)";
    private static string Week(string col) => $"CONVERT(varchar(10), DATEADD(DAY, -((DATEPART(WEEKDAY, {col}) + @@DATEFIRST - 2) % 7), CAST({col} AS DATE)), 23)";
    private static string Month(string col) => $"CONVERT(varchar(7), {col}, 120)";
    private static string Year(string col) => $"CAST(YEAR({col}) AS varchar(4))";

    private static (string, object)[] Range(ReportArgs a) => new (string, object)[] { ("@from", a.From.Date), ("@to", a.ToExclusive) };

    private static decimal Sum(DataTable t, string col) => t.Rows.Cast<DataRow>().Sum(r => Conv.Dec(r[col]));
    private static string M(decimal d) => "Rs. " + Ui.Money(d);

    private static void AddMargin(DataTable t, string profitCol, string revenueCol, string name = "Margin %")
    {
        t.Columns.Add(name, typeof(decimal));
        foreach (DataRow r in t.Rows)
        {
            var rev = Conv.Dec(r[revenueCol]);
            r[name] = rev == 0 ? 0 : Math.Round(Conv.Dec(r[profitCol]) * 100 / rev, 1);
        }
    }

    private static List<ReportDef> Build()
    {
        var list = new List<ReportDef>();

        // ======================= SALES =======================
        ReportResult SalesBy(ReportArgs a, string period, string label)
        {
            var dt = Db.Query($@"SELECT {period} AS [{label}], COUNT(*) AS [Invoices], SUM(SubTotal) AS [Gross Sales],
                                        SUM(ItemDiscount + BillDiscount) AS [Discounts], SUM(NetTotal) AS [Net Sales],
                                        SUM(CreditAmount) AS [Credit Sales], CAST(AVG(NetTotal) AS DECIMAL(18,2)) AS [Avg Bill]
                                 FROM vw_SalesWithCost WHERE SaleDate >= @from AND SaleDate < @to
                                 GROUP BY {period} ORDER BY [{label}]", Range(a));
            return new ReportResult
            {
                Table = dt,
                Summary = $"Invoices: {dt.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["Invoices"]))}   •   Net Sales: {M(Sum(dt, "Net Sales"))}   •   " +
                          $"Discounts: {M(Sum(dt, "Discounts"))}   •   Credit Sales: {M(Sum(dt, "Credit Sales"))}"
            };
        }
        list.Add(new ReportDef { Module = Sales, Name = "Daily Sales", Preset = DatePreset.ThisMonth, Run = a => SalesBy(a, Day("SaleDate"), "Date") });
        list.Add(new ReportDef { Module = Sales, Name = "Weekly Sales", Preset = DatePreset.Last90Days, Run = a => SalesBy(a, Week("SaleDate"), "Week Starting") });
        list.Add(new ReportDef { Module = Sales, Name = "Monthly Sales", Preset = DatePreset.ThisYear, Run = a => SalesBy(a, Month("SaleDate"), "Month") });
        list.Add(new ReportDef { Module = Sales, Name = "Yearly Sales", Preset = DatePreset.Last5Years, Run = a => SalesBy(a, Year("SaleDate"), "Year") });
        list.Add(new ReportDef
        {
            Module = Sales, Name = "Date Range Sales (Invoice List)", Preset = DatePreset.Today,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT s.InvoiceNumber AS [Invoice], s.SaleDate AS [Date], c.CustomerName AS Customer, s.BikeNumber AS [Bike No],
                                           u.FullName AS Cashier, (SELECT SUM(Quantity) FROM SaleItems WHERE InvoiceNumber = s.InvoiceNumber) AS [Qty],
                                           s.SubTotal AS [Sub Total], s.ItemDiscount + s.BillDiscount AS [Discount], s.NetTotal AS [Net Total],
                                           s.PaymentMethod AS [Payment], s.CreditAmount AS [Credit]
                                    FROM Sales s JOIN Customers c ON c.CustomerId = s.CustomerId JOIN Users u ON u.UserId = s.UserId
                                    WHERE s.Status = 'Completed' AND s.SaleDate >= @from AND s.SaleDate < @to ORDER BY s.SaleDate", Range(a));
                return new ReportResult { Table = dt, Summary = $"Invoices: {dt.Rows.Count}   •   Net Total: {M(Sum(dt, "Net Total"))}   •   Discounts: {M(Sum(dt, "Discount"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Sales, Name = "Payment Method-wise Sales", Preset = DatePreset.ThisMonth,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT p.Method AS [Payment Method], COUNT(DISTINCT p.InvoiceNumber) AS [Invoices], SUM(p.Amount) AS [Amount]
                                    FROM SalePayments p JOIN Sales s ON s.InvoiceNumber = p.InvoiceNumber
                                    WHERE s.Status = 'Completed' AND s.SaleDate >= @from AND s.SaleDate < @to
                                    GROUP BY p.Method ORDER BY [Amount] DESC", Range(a));
                var total = Sum(dt, "Amount");
                dt.Columns.Add("Share %", typeof(decimal));
                foreach (DataRow r in dt.Rows) r["Share %"] = total == 0 ? 0 : Math.Round(Conv.Dec(r["Amount"]) * 100 / total, 1);
                return new ReportResult { Table = dt, Summary = $"Total collected (incl. credit): {M(total)}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Sales, Name = "Cashier-wise Sales", Preset = DatePreset.ThisMonth,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT u.FullName AS Cashier, COUNT(*) AS [Invoices], SUM(v.NetTotal) AS [Net Sales],
                                           SUM(v.ItemDiscount + v.BillDiscount) AS [Discounts Given]
                                    FROM vw_SalesWithCost v JOIN Users u ON u.UserId = v.UserId
                                    WHERE v.SaleDate >= @from AND v.SaleDate < @to GROUP BY u.FullName ORDER BY [Net Sales] DESC", Range(a));
                return new ReportResult { Table = dt, Summary = $"Net Sales: {M(Sum(dt, "Net Sales"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Sales, Name = "Customer Credit Outstanding", UsesDates = false,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT CustomerId AS [Customer ID], CustomerName AS Customer, PhoneNumber AS Phone,
                                           CreditLimit AS [Credit Limit], OutstandingBalance AS [Outstanding]
                                    FROM Customers WHERE OutstandingBalance <> 0 ORDER BY OutstandingBalance DESC");
                return new ReportResult { Table = dt, Summary = $"Customers: {dt.Rows.Count}   •   Total outstanding: {M(Sum(dt, "Outstanding"))}" };
            }
        });

        // ======================= PURCHASES =======================
        ReportResult PurchasesBy(ReportArgs a, string period, string label)
        {
            var dt = Db.Query($@"SELECT {period} AS [{label}], COUNT(*) AS [GRNs],
                                        SUM(ISNULL(q.Units, 0)) AS [Units],
                                        SUM(g.TotalAmount) AS [Purchase Amount], SUM(g.PaidAmount) AS [Paid on GRN],
                                        SUM(g.TotalAmount - g.PaidAmount) AS [Unpaid on GRN]
                                 FROM GRN g
                                 OUTER APPLY (SELECT SUM(gi.Quantity) AS Units FROM GRNItems gi WHERE gi.GRNNumber = g.GRNNumber) q
                                 WHERE g.GRNDate >= @from AND g.GRNDate < @to
                                 GROUP BY {period} ORDER BY [{label}]", Range(a));
            return new ReportResult { Table = dt, Summary = $"GRNs: {dt.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["GRNs"]))}   •   Purchases: {M(Sum(dt, "Purchase Amount"))}" };
        }
        list.Add(new ReportDef { Module = Purchases, Name = "Daily Purchases", Preset = DatePreset.ThisMonth, Run = a => PurchasesBy(a, Day("g.GRNDate"), "Date") });
        list.Add(new ReportDef { Module = Purchases, Name = "Monthly Purchases", Preset = DatePreset.ThisYear, Run = a => PurchasesBy(a, Month("g.GRNDate"), "Month") });
        list.Add(new ReportDef
        {
            Module = Purchases, Name = "Supplier-wise Purchases", Preset = DatePreset.ThisYear,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT s.SupplierId AS [Supplier ID], s.SupplierName AS Supplier,
                                           ISNULL(g.Cnt, 0) AS [GRNs], ISNULL(g.Amount, 0) AS [Purchases], ISNULL(r.Amount, 0) AS [Returns],
                                           ISNULL(g.Amount, 0) - ISNULL(r.Amount, 0) AS [Net Purchases], b.Payable AS [Current Payable]
                                    FROM Suppliers s
                                    JOIN vw_SupplierBalance b ON b.SupplierId = s.SupplierId
                                    OUTER APPLY (SELECT COUNT(*) Cnt, SUM(TotalAmount) Amount FROM GRN WHERE SupplierId = s.SupplierId AND GRNDate >= @from AND GRNDate < @to) g
                                    OUTER APPLY (SELECT SUM(TotalAmount) Amount FROM PurchaseReturns WHERE SupplierId = s.SupplierId AND ReturnDate >= @from AND ReturnDate < @to) r
                                    WHERE ISNULL(g.Cnt, 0) > 0 OR ISNULL(r.Amount, 0) > 0 OR b.Payable <> 0
                                    ORDER BY [Purchases] DESC", Range(a));
                return new ReportResult { Table = dt, Summary = $"Purchases: {M(Sum(dt, "Purchases"))}   •   Returns: {M(Sum(dt, "Returns"))}   •   Total payable now: {M(Sum(dt, "Current Payable"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Purchases, Name = "Product-wise Purchases", Preset = DatePreset.ThisYear,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT p.SKU, p.PartNumber AS [Part No], p.ProductName AS Product, c.CategoryName AS Category,
                                           SUM(gi.Quantity) AS [Qty Purchased], CAST(SUM(gi.LineTotal) / NULLIF(SUM(gi.Quantity), 0) AS DECIMAL(18,2)) AS [Avg Cost],
                                           SUM(gi.LineTotal) AS [Total Cost], COUNT(DISTINCT gi.GRNNumber) AS [GRNs]
                                    FROM GRNItems gi JOIN GRN g ON g.GRNNumber = gi.GRNNumber JOIN Products p ON p.ProductId = gi.ProductId
                                    JOIN Categories c ON c.CategoryId = p.CategoryId
                                    WHERE g.GRNDate >= @from AND g.GRNDate < @to
                                    GROUP BY p.SKU, p.PartNumber, p.ProductName, c.CategoryName ORDER BY [Total Cost] DESC", Range(a));
                return new ReportResult { Table = dt, Summary = $"Products: {dt.Rows.Count}   •   Total cost: {M(Sum(dt, "Total Cost"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Purchases, Name = "Purchase Returns", Preset = DatePreset.ThisYear,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT r.ReturnNumber AS [Return No], r.ReturnDate AS [Date], s.SupplierName AS Supplier, r.GRNNumber AS [GRN Ref],
                                           p.SKU, p.ProductName AS Product, i.Quantity AS Qty, i.CostPrice AS [Cost], i.LineTotal AS [Amount], r.Reason
                                    FROM PurchaseReturns r JOIN Suppliers s ON s.SupplierId = r.SupplierId
                                    JOIN PurchaseReturnItems i ON i.ReturnNumber = r.ReturnNumber JOIN Products p ON p.ProductId = i.ProductId
                                    WHERE r.ReturnDate >= @from AND r.ReturnDate < @to ORDER BY r.ReturnDate DESC", Range(a));
                return new ReportResult { Table = dt, Summary = $"Return lines: {dt.Rows.Count}   •   Total returned: {M(Sum(dt, "Amount"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Purchases, Name = "GRN Details", Preset = DatePreset.ThisMonth,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT g.GRNNumber AS [GRN No], g.GRNDate AS [Date], s.SupplierName AS Supplier, g.SupplierInvoiceNo AS [Supplier Inv],
                                           p.SKU, p.ProductName AS Product, gi.Quantity AS Qty, gi.CostPrice AS Cost, gi.SellingPrice AS [Selling],
                                           gi.LineTotal AS [Line Total]
                                    FROM GRN g JOIN Suppliers s ON s.SupplierId = g.SupplierId JOIN GRNItems gi ON gi.GRNNumber = g.GRNNumber
                                    JOIN Products p ON p.ProductId = gi.ProductId
                                    WHERE g.GRNDate >= @from AND g.GRNDate < @to ORDER BY g.GRNDate DESC, g.GRNNumber", Range(a));
                return new ReportResult { Table = dt, Summary = $"Lines: {dt.Rows.Count}   •   Total: {M(Sum(dt, "Line Total"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Purchases, Name = "Supplier Payables", UsesDates = false,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT SupplierId AS [Supplier ID], SupplierName AS Supplier, TotalPurchases AS [Total Purchases],
                                           TotalPaid AS [Total Paid], TotalReturns AS [Returns], Payable
                                    FROM vw_SupplierBalance WHERE TotalPurchases <> 0 OR Payable <> 0 ORDER BY Payable DESC");
                return new ReportResult { Table = dt, Summary = $"Total payable: {M(Sum(dt, "Payable"))}" };
            }
        });

        // ======================= PROFIT =======================
        ReportResult ProfitBy(ReportArgs a, string salesPeriod, string expensePeriod, string label)
        {
            var sales = Db.Query($@"SELECT {salesPeriod} AS P, SUM(NetTotal) AS Sales, SUM(Cogs) AS Cost, SUM(GrossProfit) AS GP
                                    FROM vw_SalesWithCost WHERE SaleDate >= @from AND SaleDate < @to GROUP BY {salesPeriod}", Range(a));
            var exp = Db.Query($@"SELECT {expensePeriod} AS P, SUM(Amount) AS E FROM Expenses
                                  WHERE ExpenseDate >= @from AND ExpenseDate < @to GROUP BY {expensePeriod}", Range(a));
            var dt = new DataTable();
            dt.Columns.Add(label, typeof(string));
            dt.Columns.Add("Net Sales", typeof(decimal));
            dt.Columns.Add("Cost of Goods", typeof(decimal));
            dt.Columns.Add("Gross Profit", typeof(decimal));
            dt.Columns.Add("Expenses", typeof(decimal));
            dt.Columns.Add("Net Profit", typeof(decimal));
            var keys = sales.Rows.Cast<DataRow>().Select(r => Conv.Str(r["P"]))
                .Union(exp.Rows.Cast<DataRow>().Select(r => Conv.Str(r["P"]))).OrderBy(k => k).ToList();
            foreach (var k in keys)
            {
                var s = sales.Rows.Cast<DataRow>().FirstOrDefault(r => Conv.Str(r["P"]) == k);
                var e = exp.Rows.Cast<DataRow>().FirstOrDefault(r => Conv.Str(r["P"]) == k);
                var gp = s == null ? 0 : Conv.Dec(s["GP"]);
                var ex = e == null ? 0 : Conv.Dec(e["E"]);
                dt.Rows.Add(k, s == null ? 0 : Conv.Dec(s["Sales"]), s == null ? 0 : Conv.Dec(s["Cost"]), gp, ex, gp - ex);
            }
            AddMargin(dt, "Gross Profit", "Net Sales", "GP Margin %");
            return new ReportResult
            {
                Table = dt,
                Summary = $"Net Sales: {M(Sum(dt, "Net Sales"))}   •   Gross Profit: {M(Sum(dt, "Gross Profit"))}   •   Expenses: {M(Sum(dt, "Expenses"))}   •   Net Profit: {M(Sum(dt, "Net Profit"))}"
            };
        }
        list.Add(new ReportDef { Module = Profit, Name = "Daily Profit", Preset = DatePreset.ThisMonth, Run = a => ProfitBy(a, Day("SaleDate"), Day("ExpenseDate"), "Date") });
        list.Add(new ReportDef { Module = Profit, Name = "Monthly Profit", Preset = DatePreset.ThisYear, Run = a => ProfitBy(a, Month("SaleDate"), Month("ExpenseDate"), "Month") });

        ReportResult ProfitGroup(ReportArgs a, string groupCols, string selectCols)
        {
            var dt = Db.Query($@"SELECT {selectCols}, SUM(l.Quantity) AS [Qty Sold], SUM(l.NetRevenue) AS [Revenue], SUM(l.LineCost) AS [Cost],
                                        SUM(l.NetRevenue - l.LineCost) AS [Gross Profit]
                                 FROM vw_SaleLines l JOIN Products p ON p.ProductId = l.ProductId JOIN Categories c ON c.CategoryId = p.CategoryId
                                 WHERE l.SaleDate >= @from AND l.SaleDate < @to
                                 GROUP BY {groupCols} ORDER BY [Gross Profit] DESC", Range(a));
            AddMargin(dt, "Gross Profit", "Revenue");
            return new ReportResult { Table = dt, Summary = $"Revenue: {M(Sum(dt, "Revenue"))}   •   Cost: {M(Sum(dt, "Cost"))}   •   Gross Profit: {M(Sum(dt, "Gross Profit"))}" };
        }
        list.Add(new ReportDef
        {
            Module = Profit, Name = "Product-wise Profit", Preset = DatePreset.ThisMonth,
            Run = a => ProfitGroup(a, "p.SKU, p.ProductName, c.CategoryName", "p.SKU, p.ProductName AS Product, c.CategoryName AS Category")
        });
        list.Add(new ReportDef
        {
            Module = Profit, Name = "Category-wise Profit", Preset = DatePreset.ThisMonth,
            Run = a => ProfitGroup(a, "c.CategoryName", "c.CategoryName AS Category")
        });

        DataTable Statement() { var t = new DataTable(); t.Columns.Add("Description", typeof(string)); t.Columns.Add("Amount (Rs.)", typeof(decimal)); return t; }
        list.Add(new ReportDef
        {
            Module = Profit, Name = "Gross Profit", Preset = DatePreset.ThisMonth,
            Run = a =>
            {
                var r = Db.Row(@"SELECT COUNT(*) AS Bills, ISNULL(SUM(SubTotal), 0) AS Gross, ISNULL(SUM(ItemDiscount), 0) AS ItemD, ISNULL(SUM(BillDiscount), 0) AS BillD,
                                        ISNULL(SUM(NetTotal), 0) AS Net, ISNULL(SUM(Cogs), 0) AS Cogs, ISNULL(SUM(GrossProfit), 0) AS GP
                                 FROM vw_SalesWithCost WHERE SaleDate >= @from AND SaleDate < @to", Range(a));
                var t = Statement();
                t.Rows.Add("Gross sales (before discounts)", Conv.Dec(r["Gross"]));
                t.Rows.Add("Less: item discounts", -Conv.Dec(r["ItemD"]));
                t.Rows.Add("Less: bill discounts", -Conv.Dec(r["BillD"]));
                t.Rows.Add("NET SALES", Conv.Dec(r["Net"]));
                t.Rows.Add("Less: cost of goods sold", -Conv.Dec(r["Cogs"]));
                t.Rows.Add("GROSS PROFIT", Conv.Dec(r["GP"]));
                var net = Conv.Dec(r["Net"]);
                return new ReportResult { Table = t, Summary = $"Invoices: {Conv.Int(r["Bills"])}   •   Gross margin: {(net == 0 ? 0 : Conv.Dec(r["GP"]) * 100 / net):0.0}%" };
            }
        });
        list.Add(new ReportDef
        {
            Module = Profit, Name = "Net Profit", Preset = DatePreset.ThisMonth,
            Run = a =>
            {
                var r = Db.Row(@"SELECT ISNULL(SUM(NetTotal), 0) AS Net, ISNULL(SUM(Cogs), 0) AS Cogs, ISNULL(SUM(GrossProfit), 0) AS GP
                                 FROM vw_SalesWithCost WHERE SaleDate >= @from AND SaleDate < @to", Range(a));
                var exp = Db.Query(@"SELECT Category, SUM(Amount) AS Amount FROM Expenses WHERE ExpenseDate >= @from AND ExpenseDate < @to
                                     GROUP BY Category ORDER BY Amount DESC", Range(a));
                var t = Statement();
                t.Rows.Add("NET SALES", Conv.Dec(r["Net"]));
                t.Rows.Add("Less: cost of goods sold", -Conv.Dec(r["Cogs"]));
                t.Rows.Add("GROSS PROFIT", Conv.Dec(r["GP"]));
                decimal totalExp = 0;
                foreach (DataRow e in exp.Rows)
                {
                    t.Rows.Add("Less expense: " + Conv.Str(e["Category"]), -Conv.Dec(e["Amount"]));
                    totalExp += Conv.Dec(e["Amount"]);
                }
                t.Rows.Add("TOTAL EXPENSES", -totalExp);
                t.Rows.Add("NET PROFIT", Conv.Dec(r["GP"]) - totalExp);
                return new ReportResult { Table = t, Summary = $"Net Profit: {M(Conv.Dec(r["GP"]) - totalExp)}   (Gross Profit {M(Conv.Dec(r["GP"]))} - Expenses {M(totalExp)})" };
            }
        });

        // ======================= BEST SELLING =======================
        ReportResult Top(ReportArgs a, int n)
        {
            var order = a.Option switch { "Revenue" => "[Revenue]", "Gross Profit" => "[Gross Profit]", _ => "[Quantity Sold]" };
            var dt = Db.Query($@"SELECT TOP ({n}) p.SKU, p.PartNumber AS [Part No], p.ProductName AS Product, c.CategoryName AS Category,
                                        SUM(l.Quantity) AS [Quantity Sold], SUM(l.NetRevenue) AS [Revenue], SUM(l.NetRevenue - l.LineCost) AS [Gross Profit],
                                        p.CurrentStock AS [Stock Now]
                                 FROM vw_SaleLines l JOIN Products p ON p.ProductId = l.ProductId JOIN Categories c ON c.CategoryId = p.CategoryId
                                 WHERE l.SaleDate >= @from AND l.SaleDate < @to
                                 GROUP BY p.SKU, p.PartNumber, p.ProductName, c.CategoryName, p.CurrentStock
                                 ORDER BY {order} DESC", Range(a));
            dt.Columns.Add("Rank", typeof(int)).SetOrdinal(0);
            for (int i = 0; i < dt.Rows.Count; i++) dt.Rows[i]["Rank"] = i + 1;
            return new ReportResult { Table = dt, Summary = $"Qty: {dt.Rows.Cast<DataRow>().Sum(r => Conv.Int(r["Quantity Sold"])):N0}   •   Revenue: {M(Sum(dt, "Revenue"))}   •   Gross Profit: {M(Sum(dt, "Gross Profit"))}" };
        }
        var sortOptions = new[] { "Quantity Sold", "Revenue", "Gross Profit" };
        list.Add(new ReportDef { Module = BestSelling, Name = "Top 10 Products", Preset = DatePreset.ThisMonth, OptionLabel = "Sort by", Options = sortOptions, Run = a => Top(a, 10) });
        list.Add(new ReportDef { Module = BestSelling, Name = "Top 20 Products", Preset = DatePreset.ThisMonth, OptionLabel = "Sort by", Options = sortOptions, Run = a => Top(a, 20) });
        list.Add(new ReportDef { Module = BestSelling, Name = "Top 50 Products", Preset = DatePreset.ThisYear, OptionLabel = "Sort by", Options = sortOptions, Run = a => Top(a, 50) });

        // ======================= SLOW MOVING =======================
        list.Add(new ReportDef
        {
            Module = SlowMoving, Name = "Slow Moving Products", Preset = DatePreset.Last90Days,
            OptionLabel = "Max qty sold in period", Options = new[] { "0", "1", "2", "5", "10" },
            Run = a =>
            {
                int max = int.TryParse(a.Option, out var m) ? m : 0;
                var dt = Db.Query(@"SELECT p.SKU, p.PartNumber AS [Part No], p.ProductName AS Product, c.CategoryName AS Category, p.RackNumber AS Rack,
                                           p.CurrentStock AS [Stock], CAST(p.CurrentStock * p.CostPrice AS DECIMAL(18,2)) AS [Stock Value],
                                           ISNULL(x.Qty, 0) AS [Sold in Period], ls.LastSold AS [Last Sold],
                                           DATEDIFF(DAY, ISNULL(ls.LastSold, p.CreatedAt), GETDATE()) AS [Days Without Sale]
                                    FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId
                                    OUTER APPLY (SELECT SUM(Quantity) AS Qty FROM vw_SaleLines WHERE ProductId = p.ProductId AND SaleDate >= @from AND SaleDate < @to) x
                                    OUTER APPLY (SELECT MAX(SaleDate) AS LastSold FROM vw_SaleLines WHERE ProductId = p.ProductId) ls
                                    WHERE p.IsActive = 1 AND p.CurrentStock > 0 AND ISNULL(x.Qty, 0) <= @max
                                    ORDER BY [Stock Value] DESC", ("@from", a.From.Date), ("@to", a.ToExclusive), ("@max", max));
                return new ReportResult { Table = dt, Summary = $"Products: {dt.Rows.Count}   •   Money locked in slow stock (cost): {M(Sum(dt, "Stock Value"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = SlowMoving, Name = "Never Sold Products", UsesDates = false,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT p.SKU, p.PartNumber AS [Part No], p.ProductName AS Product, c.CategoryName AS Category, p.RackNumber AS Rack,
                                           p.CurrentStock AS [Stock], CAST(p.CurrentStock * p.CostPrice AS DECIMAL(18,2)) AS [Stock Value], p.CreatedAt AS [Added On]
                                    FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId
                                    WHERE p.IsActive = 1 AND p.CurrentStock > 0 AND NOT EXISTS (SELECT 1 FROM vw_SaleLines l WHERE l.ProductId = p.ProductId)
                                    ORDER BY [Stock Value] DESC");
                return new ReportResult { Table = dt, Summary = $"Products: {dt.Rows.Count}   •   Stock value: {M(Sum(dt, "Stock Value"))}" };
            }
        });
        list.Add(new ReportDef
        {
            Module = SlowMoving, Name = "Low Stock / Reorder List", UsesDates = false,
            Run = a =>
            {
                var dt = Db.Query(@"SELECT p.SKU, p.PartNumber AS [Part No], p.ProductName AS Product, b.BrandName AS Brand, c.CategoryName AS Category,
                                           p.RackNumber AS Rack, p.CurrentStock AS [Stock], p.MinimumStock AS [Minimum],
                                           CASE WHEN p.MinimumStock * 2 - p.CurrentStock > 0 THEN p.MinimumStock * 2 - p.CurrentStock ELSE 0 END AS [Suggested Order],
                                           p.CostPrice AS [Cost Price]
                                    FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId JOIN Brands b ON b.BrandId = p.BrandId
                                    WHERE p.IsActive = 1 AND p.CurrentStock <= p.MinimumStock ORDER BY p.CurrentStock, p.ProductName");
                return new ReportResult { Table = dt, Summary = $"Items to reorder: {dt.Rows.Count}" };
            }
        });

        return list;
    }

    public static (DateTime From, DateTime To) RangeFor(DatePreset p)
    {
        var t = DateTime.Today;
        return p switch
        {
            DatePreset.Today => (t, t),
            DatePreset.ThisWeek => (t.AddDays(-(((int)t.DayOfWeek + 6) % 7)), t),
            DatePreset.ThisMonth => (new DateTime(t.Year, t.Month, 1), t),
            DatePreset.ThisYear => (new DateTime(t.Year, 1, 1), t),
            DatePreset.Last30Days => (t.AddDays(-29), t),
            DatePreset.Last90Days => (t.AddDays(-89), t),
            DatePreset.Last12Months => (new DateTime(t.Year, t.Month, 1).AddMonths(-11), t),
            DatePreset.Last5Years => (new DateTime(t.Year - 4, 1, 1), t),
            _ => (t, t)
        };
    }
}
