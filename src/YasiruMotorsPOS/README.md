# Yasiru Motors POS

Point of Sale and inventory management system for a motorbike spare-parts shop.

![License](https://img.shields.io/badge/license-MIT-green) ![.NET](https://img.shields.io/badge/.NET-10-512BD4) ![Platform](https://img.shields.io/badge/platform-Windows-0078D6) ![Database](https://img.shields.io/badge/database-SQL%20Server-CC2927)

## Screenshots

| Login | Dashboard |
|---|---|
| ![Login](docs/images/login.png) | ![Dashboard](docs/images/dashboard.png) |

| POS / Sales | GRN (Receive Stock) |
|---|---|
| ![POS](docs/images/pos.png) | ![GRN](docs/images/grn.png) |

## Features

- **Login**: separate Admin and Cashier logins, PBKDF2 password hashing
- **POS / Sales**: fast product search, barcode/SKU scan, retail and wholesale pricing, invoice printing (58 / 80 mm receipts)
- **Products**: SKU, part number, brand, bike model, category, rack, min stock, compatible bike models
- **GRN (Goods Received Note)**: receive stock from suppliers, update cost / selling / wholesale prices, choose the bike model for each received line
- **Suppliers and Customers**: balances, payments, history, credit limits
- **Purchase Returns and Expenses**
- **Dashboard**: sales, profit, stock alerts and charts
- **Reports**: sales, purchases, profit, best selling, slow moving. Export to PDF, Excel and Print

## Tech stack

| | |
|---|---|
| Language / UI | C#, .NET 10 Windows Forms |
| Database | Microsoft SQL Server (Express, LocalDB or full) |
| NuGet | `Microsoft.Data.SqlClient` |

## Getting started

**Requirements:** Windows 10/11, Visual Studio 2022 17.14+ or 2026 with the *.NET desktop development* workload, .NET 10 SDK, SQL Server Express or LocalDB.

1. Clone the repository
   ```bash
   git clone https://github.com/<your-username>/yasiru-motors-pos.git
   cd yasiru-motors-pos
   ```
2. Open `YasiruMotorsPOS.sln` in Visual Studio.
3. Check the connection string in `src/YasiruMotorsPOS/appsettings.json`:
   - LocalDB: `Server=(localdb)\\MSSQLLocalDB`
   - SQL Express: `Server=.\\SQLEXPRESS`
4. Press **F5**. The database, tables and default users are created automatically on first run.
5. Log in:

   | Role | Username | Password |
   |---|---|---|
   | Admin | `admin` | `admin123` |
   | Cashier | `cashier` | `cashier123` |

   > Change both passwords immediately in **User Management**.

Optional demo data: run `Database/02_SampleData.sql` in SSMS (never on a real shop database).

## Build for the shop PC

```bash
dotnet publish src/YasiruMotorsPOS/YasiruMotorsPOS.csproj -c Release -r win-x64 --self-contained true -o publish
```

Copy the `publish` folder to the shop PC and run `YasiruMotorsPOS.exe`. SQL Server must be installed there.

## Project structure

```
YasiruMotorsPOS/
├── Database/                 SQL schema and sample data
└── src/YasiruMotorsPOS/
    ├── Core/                 config, validation, session, password hashing
    ├── Data/                 database access, repository, initializer
    ├── Database/Schema.sql   embedded schema (runs on every start, never deletes data)
    ├── Forms/                screens (POS, GRN, Products, Suppliers, ...)
    ├── Printing/             invoice, PDF and Excel export
    ├── Reports/              report screens
    └── UI/                   theme, shared controls, product picker
```

## Security notes

- Change the default admin and cashier passwords before real use.
- Do not commit a real production connection string or credentials.
- If you publish the repo publicly, remove the default passwords from this README.

## License

This project is licensed under the [MIT License](LICENSE).