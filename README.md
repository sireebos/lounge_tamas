# Tamas Lounge — Restaurant & Bar POS Manager

Windows Desktop point-of-sale, inventory management, waiter tracking, daily stock reconciliation, and reporting application for **Tamas Lounge** (WPF / .NET 8, v2.3.3).

See also: **[Release & Deployment Guide (RELEASE_GUIDE.md)](./RELEASE_GUIDE.md)**

---

## About the Application

- **Platform & UI:** Windows 10/11 (64-bit) desktop application built with **WPF (.NET 8.0)**, self-contained (`win-x64`) so client workstations do not need to install external .NET runtimes.
- **Database & Crash Prevention:** **SQLite** via **Entity Framework Core 8** stored in `%APPDATA%\TamasLounge\restaurant.db` (user-writable, preserved across upgrades):
  - **WAL Mode & Concurrency:** `SqlitePragmaInterceptor` enforces `journal_mode=WAL`, `busy_timeout=15000`, `synchronous=NORMAL`, and `foreign_keys=ON` on every connection.
  - **Thread-Safe Context Isolation:** All services (`OrderService`, `InventoryService`, `UserService`, `InventoryReconciliationService`, `SyncService`, etc.) use per-operation `IDbContextFactory<RestaurantDbContext>` instances and atomic transactions (`BeginTransactionAsync` / `CommitAsync`).
  - **Safe Deletes & Migrations:** Foreign-key references (`MenuItems`, `OrderItems`, `InventoryLogs`, `Categories`) are safely unlinked on delete, idempotent startup migrations heal legacy schemas/nulls, and online SQLite backups (`DatabaseRecoveryService`) preserve live integrity without locking.
- **Role-Based Access & Security:**
  - `BCrypt` password hashing (`BCrypt.Net-Next`).
  - **Developer (`developer`):** Full system access, including developer-only update feed configuration and Quick Login toggle (`ShowDemoLogin`).
  - **Administrator (`admin`):** POS, Dashboard, Inventory, Daily Stock, Reports, Waiters/Operators, Branding, and Software Updates (developer-only settings are hidden).
  - **Staff / Cashier (`staff` / `cashier`):** Restricted strictly to POS Orders.
- **Diagnostics & Signing:** Structured daily logs in `%APPDATA%\TamasLounge\Logs\` (`Serilog`), Inno Setup 6 Windows installer (`dist\TamasLounge_Setup_v2.3.3.exe`), and SHA-256 Authenticode code signing (`imax Digital Fusion`) with automatic workstation certificate trust registration.

---

## Features
- **POS & Order Management** with multi-tab waiter isolation, payment settlement, and 80mm thermal receipt printing
- **Inventory & Daily Stock** tracking, intake/wastage logging, CSV import/export, and end-of-day stock reconciliation
- **Waiter & Operator Management** with role-based permissions
- **Reports & Analytics** including Waiter Reports, Date-Range Exports, and End-of-Day Report Center
- **GitHub Auto-Updates** with startup check, **File → Software Updates** / **Settings → Software Updates**, automatic pre-upgrade backup, and 1-click installer launch

---

## Project Structure

```text
.
├── Data/                     # EF Core SQLite context, pragma interceptor & menu seed data
├── Models/                   # Domain models
├── Resources/                # Branding assets & product images
├── Services/                 # Business logic, sync, printing, recovery & GitHub update services
├── Views/                    # WPF UI views & dialogs
├── certs/                    # Public Authenticode code-signing certificate (.cer)
├── scripts/                  # Release signing & workstation certificate trust scripts
├── RestaurantManager.csproj  # .NET 8 WPF project (v2.3.3)
├── BuildInstaller.ps1        # Version sync, Release build, --verify suite, publish, sign & Inno packaging
├── BuildInstaller.bat        # One-click wrapper for BuildInstaller.ps1
├── default_restaurant.db     # Default initial SQLite database
├── installer.iss             # Inno Setup 6 installer script
├── version.json              # Fallback update manifest for GitHub Releases
└── RELEASE_GUIDE.md          # Step-by-step release & GitHub deployment guide
```

---

## Prerequisites
- **Windows 10 / 11** (64-bit)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) *(required to build the setup installer `.exe`)*

---

## Running & Testing in Development

```powershell
dotnet restore
dotnet run
dotnet run -- --verify
dotnet run -- --stress-test
```

- `--verify` runs the 17-point headless verification suite (`[TEST 1]`–`[TEST 17]`).
- `--stress-test` runs an isolated high-volume load test (300 inventory items, 300 menu items, 400+ orders, 24-worker concurrent storm, referenced deletes, reconciliation, and verified online backup) against a temporary database in `%TEMP%`.

---

## Building the Signed Installer

```bat
BuildInstaller.bat
```

Output installers:
- `dist\TamasLounge_Setup_v2.3.3.exe`
- `dist\TamasLounge_Setup.exe`

For complete step-by-step instructions to cut and publish a new GitHub release, see **[RELEASE_GUIDE.md](./RELEASE_GUIDE.md)**.

---

## Notes
- Compiled `.exe` files, build outputs (`bin/`, `obj/`, `dist/`, `publish/`), private keys (`*.pfx`, `*.p12`), and local runtime database files (`restaurant.db`) are excluded via `.gitignore`.
