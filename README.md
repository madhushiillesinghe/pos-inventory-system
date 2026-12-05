# Yasiru Motors POS System

Point of Sale and inventory system for a motorbike spare-parts shop.

* **Language / UI:** C# – .NET 10 Windows Forms
* **Database:** Microsoft SQL Server (Express, LocalDB or full)
* **NuGet package:** `Microsoft.Data.SqlClient` only. Charts, PDF and Excel export are built in, so there are no paid libraries and no licence keys.

---

## 1. What you need

| Item | Notes |
|---|---|
| Windows 10 / 11 | |
| **Visual Studio 2026** (or VS 2022 17.14+ with the .NET 10 SDK) | Workload: *.NET desktop development* |
| **.NET 10 SDK** | Installed with Visual Studio, or from dotnet.microsoft.com |
| **SQL Server 2016 or newer** | Free **SQL Server Express** is fine. **LocalDB** also works. |
| SQL Server Management Studio (optional) | Only needed if you want to look at the tables yourself |

---

## 2. First run (step by step)

1. Unzip the project and open **`YasiruMotorsPOS.sln`** in Visual Studio.
2. Visual Studio restores the NuGet package automatically. If it does not, right-click the solution and choose **Restore NuGet Packages**.
3. Open `src/YasiruMotorsPOS/appsettings.json` and check the connection string:
   ```json
   "ConnectionString": "Server=.\\SQLEXPRESS;Database=YasiruMotorsPOS;Trusted_Connection=True;TrustServerCertificate=True;"
   ```
   * SQL Server Express (default instance name): `Server=.\\SQLEXPRESS`
   * LocalDB: `Server=(localdb)\\MSSQLLocalDB`
   * Full SQL Server on the same PC: `Server=localhost`
4. Press **F5**.
   * The app **creates the database, all tables, views and default data automatically** on the first start.
   * If it cannot connect, it opens **Database Settings**. Enter the server name, click **Test** and then **Save**.
5. Log in with one of these accounts:

| Login tab | Username | Password |
|---|---|---|
| **Admin Login** | `admin` | `admin123` |
| **Cashier Login** | `cashier` | `cashier123` |

> ⚠️ Change both passwords straight away in **User Management**.

6. *(Optional)* To try the system with demo products, suppliers and customers, run `Database/02_SampleData.sql` in SSMS. Don't run it on your real shop database.

### Manual database setup (optional)
To create the database yourself, run `Database/01_Schema.sql` in SSMS on a database named `YasiruMotorsPOS`. The app runs the same script every time it starts. The script only creates objects that are missing, so it never deletes data.

---

## 3. Make an installable copy for the shop PC

```bash
dotnet publish src/YasiruMotorsPOS/YasiruMotorsPOS.csproj -c Release -r win-x64 --self-contained true -o publish
```
Copy the `publish` folder to the shop PC and run `YasiruMotorsPOS.exe`. The .NET runtime doesn't need to be installed, but SQL Server still does. Edit `appsettings.json` in that folder (or use **Database Settings** on the login screen) to point to your SQL Server.

---

## 4. Requirement → screen mapping

| # | Requirement | Screen / file | Notes |
|---|---|---|---|
| 01 | **LoginForm** | `Forms/LoginForm.cs` | Separate **Admin Login** and **Cashier Login** tabs; the account's role must match the tab. Passwords use PBKDF2 hashing. The app closes after 5 wrong attempts. |
| 02 | **UserManagementForm** | `Forms/UserManagementForm.cs` | Auto User ID (U0001…), Full Name, Username, Password, Role, Phone. Add / Save / Update / Delete / Clear / Search. You can't delete yourself or the last Admin. |
| 03 | **DashboardForm** | `Forms/DashboardForm.cs` | 8 cards: Today Sales, Today Profit, Total Products, Low Stock, Out of Stock, Today Purchases, Total Customers, Supplier Payables. 6 charts: Daily Sales, Monthly Sales, Top Selling Parts, Category-wise, Purchase vs Sales, Profit Analysis. Quick actions: Stock Search, View Reports, New Sale. Click a card to open the related screen. |
| 04 | **ProductManagementForm** | `Forms/ProductManagementForm.cs` | Auto Product ID, unique SKU (with an **Auto** button), Part No, Name, Brand / Model / Category, each with a **+** button to add new ones. Cost / Selling / Wholesale prices, Min Stock, Rack No and Current Stock. New / Save / Update / Delete / Clear / Search (name, part no, SKU) / **View Details**. You can also pick other bike models the part fits. |
| 05 | **SupplierManagementForm** | `Forms/SupplierManagementForm.cs` | All requested fields, plus a payable balance, **Pay Supplier** and supplier history. |
| 06 | **GRNForm** | `Forms/GRNForm.cs` | Auto GRN No, supplier, product search (name / SKU / part no). Current stock fills automatically, then you enter qty, cost, selling and wholesale prices. Picking a product shows all its other details. Saving adds the stock and updates the prices. |
| 07 | **SalesForm (POS)** | `Forms/SalesForm.cs` | See section 5. |
| 08 | **Customer Management** | `Forms/CustomerManagementForm.cs` | Customer ID, Name, Phone, WhatsApp, Address, Credit Limit, Outstanding balance, **Receive Payment** and history. |
| 09 | **Reports & Analytics** | `Reports/` | SalesReportForm, PurchaseReportForm, ProfitReportForm, BestSellingProductsForm, SlowMovingProductsForm and ReportExportForm. Each one has Date Filter, Search, Preview, PDF, Excel and Print. |

### Extra screens added (needed for the requested reports)
* **Purchase Returns**: provides data for the *Purchase Returns* report and reduces stock and the supplier payable.
* **Expenses**: needed for the *Net Profit* report (Net Profit = Gross Profit − Expenses).
* **Stock Search**: the dashboard's quick action. Filters by bike model, category, low stock and out of stock.
* **Shop Settings**: shop name, address and phone for the invoice, receipt printer, 58 / 80 mm paper, auto-print, and credit approval rule.

---

## 5. POS / Sales screen

**Top:** Invoice No (auto), Date & Time, Cashier, Customer (with **+** for a new customer), Bike Number (optional), Price Type (Retail / Wholesale).

**Product search:** by **Name**, **Part No**, **SKU** or **All**, plus a **Bike Model** filter. When you pick a model, only compatible parts are listed, along with "Universal" parts. You can type or scan an SKU / part number and press **Enter** to add it to the bill.

**Bottom:** Subtotal, Item Discount, Bill Discount, Net Total, Paid Amount, Balance / Change.

**Payment methods:** Cash, Card, Bank Transfer, Credit, Split Payment (Cash + Card + Bank + Credit).

| Button | Key |
|---|---|
| New Sale | F1 |
| Hold Bill | F2 |
| Recall Bill | F3 |
| Quantity Change | F4 (or double-click an item) |
| Apply Discount (item or bill, Rs. or %) | F5 |
| Go to search box | F6 |
| Cash Payment | F7 |
| Card Payment | F8 |
| Print Invoice / reprint | F9 |
| **Complete Sale** | **F12** (or Enter in Paid Amount) |
| Remove Item | Del (with the bill list selected) |
| Cancel Sale | Esc |

**Business rules built in**
* **You can't sell more than the stock.** The app checks when you add an item, when you change a quantity, and again inside the database transaction when you complete the sale. So two counters can't oversell the same item.
* Discount per item, and discount for the whole bill.
* **Credit sales need permission:** they only work with a registered customer (not Walk-in). If the customer's credit limit would be exceeded, an **Admin username and password** is required to approve. The approver is saved on the invoice. In Shop Settings you can make *every* cashier credit sale need Admin approval.
* **Stock is reduced automatically** when the sale is completed, and every movement is saved in `StockMovements`.
* The cost price is saved with each sold item, so profit reports stay correct after prices change.

---

## 6. Reports

| Screen | Reports |
|---|---|
| Sales Reports | Daily, Weekly, Monthly, Yearly, Date Range (invoice list), Payment Method-wise, Cashier-wise, Customer Credit Outstanding |
| Purchase Reports | Daily, Monthly, Supplier-wise, Product-wise, Purchase Returns, GRN Details, Supplier Payables |
| Profit Reports | Daily, Monthly, Product-wise, Category-wise, Gross Profit statement, Net Profit statement |
| Best Selling Products | Top 10 / Top 20 / Top 50, sorted by Quantity Sold, Revenue or Gross Profit |
| Slow Moving Products | Slow moving (sold ≤ X in period), Never sold, Low stock / reorder list |
| Report Export Center | Any of the reports above in one place |

Every report screen has: date presets (Today, This Week, This Month, Last Month…), custom From / To dates, a **search box** (filters every column), **Preview**, **PDF** export, **Excel (.xlsx)** export and **Print** (with print preview).

**How profit is calculated**
* Gross Profit = Net Sales (after all discounts) − cost of the items sold (cost saved at the time of sale)
* For product and category reports, the bill discount is shared across the lines, so totals match the invoices.
* Net Profit = Gross Profit − Expenses

---

## 7. Project structure

```
YasiruMotorsPOS.sln
Database/
  01_Schema.sql            tables, views, default data (same script the app runs)
  02_SampleData.sql        optional demo data
src/YasiruMotorsPOS/
  Program.cs               start-up: DB check → Login → Main window
  appsettings.json         connection string + shop settings
  Core/                    settings, session, password hashing, ID generator, validation
  Data/                    Db helper (parameterised SQL), DB initializer, shared queries
  Database/Schema.sql      embedded schema
  UI/                      theme, helpers, chart control, product picker, base CRUD form, dialogs
  Forms/                   all screens (Login, Main, Dashboard, POS, Products, GRN …)
  Reports/                 report catalog (all SQL), report screens, export helper
  Printing/                invoice printer, grid printer, PDF writer, Excel writer
```

* All SQL uses parameters, so it is safe from SQL injection.
* Every save that changes stock or money runs inside one **database transaction**.
* Records that have history (products, suppliers, customers, users) are **deactivated** instead of deleted, so old invoices and reports stay correct.
* Forms are built in code (no `.Designer.cs` files), so the whole UI is easy to read and change in the `.cs` files.

---

## 8. Common problems

| Problem | Fix |
|---|---|
| "Could not connect to SQL Server" | Check that the SQL Server service is running (SQL Server Configuration Manager). Check the server name in Database Settings. For Express it is usually `.\SQLEXPRESS`. |
| "Login failed for user" | Use Windows Authentication, or create a SQL login and pick SQL Server Authentication in Database Settings. |
| Invoice prints too wide or too small | Shop Settings → choose 58 mm or 80 mm and select the receipt printer. |
| Can't save appsettings.json | Don't install the app inside `C:\Program Files`. Use a folder like `C:\YasiruPOS`. |
