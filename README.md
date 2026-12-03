# Tamas Lounge — Restaurant & Bar POS Manager

Windows Desktop point-of-sale, inventory management, waiter tracking, and reporting application for **Tamas Lounge** (WPF / .NET 8, v2.3.3).

---

## Features
- **POS & Order Management** with payment settlement and thermal receipt printing
- **Inventory & Daily Stock** tracking, stock adjustments, and inventory reconciliation
- **Waiter & Operator Management** with role-based login (`BCrypt` password hashing)
- **Reports & Analytics** including waiter reports, date-range exports, and Report Center
- **SQLite Storage** (`Entity Framework Core`) with WAL concurrency, 15s busy timeout, pooled `IDbContextFactory` isolation, automatic database recovery, and `Serilog` logging
- **Signed Installer & GitHub Auto-Updates** via Inno Setup 6 + SHA-256 Authenticode code signing and in-app GitHub Releases updater

---

## Project Structure

```text
.
├── Data/                     # EF Core SQLite context & menu seed data
├── Models/                   # Domain models
├── Resources/                # Branding assets & product images
├── Services/                 # Business logic, sync, printing, recovery & GitHub update services
├── Views/                    # WPF UI views & dialogs (Dashboard, Orders, Inventory, Reports, Daily Stock)
├── certs/                    # Public Authenticode code-signing certificate (.cer)
├── scripts/                  # Release signing & workstation certificate trust scripts
├── RestaurantManager.csproj  # .NET 8 WPF project (v2.3.3)
├── BuildInstaller.ps1        # Automated version sync, build, --verify suite, publish, sign & Inno packaging
├── BuildInstaller.bat        # One-click wrapper for BuildInstaller.ps1
├── default_restaurant.db     # Default initial SQLite database
├── installer.iss             # Inno Setup 6 installer script
├── version.json              # Fallback update manifest for GitHub Releases
└── catalog.html              # Product catalog reference
```

---

## Prerequisites
- **Windows 10 / 11** (64-bit)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) *(only required to build the setup installer `.exe`)*

---

## Running in Development

```powershell
dotnet restore
dotnet run
dotnet run -- --verify
```

---

## Building the Signed Installer (`dist\TamasLounge_Setup_v2.3.3.exe`)

Run the full automated pipeline (syncs version metadata, builds Release, runs the 15-point `--verify` suite, publishes self-contained `win-x64`, compiles the Inno Setup installer, and applies SHA-256 Authenticode signing with timestamping):

```bat
BuildInstaller.bat
```

Output installers:
- `dist\TamasLounge_Setup_v2.3.3.exe`
- `dist\TamasLounge_Setup.exe`

> **Updating the Version:** Update `<Version>`, `<AssemblyVersion>`, and `<FileVersion>` in `RestaurantManager.csproj`. `BuildInstaller.ps1` automatically syncs `installer.iss` and `version.json` before compiling.

---

## GitHub Releases & In-App Software Updates

Tamas Lounge POS checks `https://api.github.com/repos/sireebos/lounge_tamas/releases/latest` (and falls back to `raw.githubusercontent.com/sireebos/lounge_tamas/main/version.json`) on startup and manually via **File → Software Updates** or **Settings → Software Updates**.

1. Bump `<Version>` in `RestaurantManager.csproj` and run `BuildInstaller.bat`.
2. Commit and push changes to GitHub (`main`), ensuring `sireebos/lounge_tamas` is **Public** (or clients won't be able to fetch updates without authentication).
3. On GitHub, create a **Release** matching tag `v<Version>` (e.g., `v2.3.3`) and upload `dist\TamasLounge_Setup_v<Version>.exe` as a release asset.
4. Client workstations click **Update Now** / **Download & Install Update** in the app; a backup of `%APPDATA%\TamasLounge\restaurant.db` is saved automatically before launching the installer cleanly.

---

## Notes
- Compiled `.exe` files, build outputs (`bin/`, `obj/`, `dist/`, `publish/`), private keys (`*.pfx`, `*.p12`), and local runtime database files (`restaurant.db`) are excluded via `.gitignore`.
