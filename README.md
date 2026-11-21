# Tamas Lounge — Restaurant & Bar POS Manager

Windows Desktop point-of-sale, inventory management, waiter tracking, and reporting application for **Tamas Lounge** (WPF / .NET 8, v2.3.2).

---

## Features
- **POS & Order Management** with payment settlement and thermal receipt printing
- **Inventory & Daily Stock** tracking, stock adjustments, and inventory reconciliation
- **Waiter & Operator Management** with role-based login (`BCrypt` password hashing)
- **Reports & Analytics** including waiter reports, date-range exports, and Report Center
- **SQLite Storage** (`Entity Framework Core`) with automatic database recovery and `Serilog` logging

---

## Project Structure

```text
.
├── Data/                     # EF Core SQLite context & menu seed data
├── Models/                   # Domain models
├── Resources/                # Branding assets & product images
├── Services/                 # Business logic, sync, printing, recovery & update services
├── Views/                    # WPF UI views & dialogs (Dashboard, Orders, Inventory, Reports, Daily Stock)
├── RestaurantManager.csproj  # .NET 8 WPF project (v2.3.2)
├── default_restaurant.db     # Default initial SQLite database
├── installer.iss             # Inno Setup 6 installer script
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
```

---

## Building the `.exe`

### 1. Build the Application Executable (`publish\TamasLounge.exe`)

Publish a self-contained 64-bit Windows build into the `publish/` folder (required by `installer.iss`):

```powershell
dotnet publish RestaurantManager.csproj -c Release -r win-x64 --self-contained true -o publish
```

After this completes, the runnable application is located at:
- `publish\TamasLounge.exe`

*(Optional: for a single-file executable without an installer, add `-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`.)*

### 2. Build the Windows Setup Installer (`dist\TamasLounge_Setup_v2.3.2.exe`)

Once `publish/` has been generated in Step 1, compile `installer.iss` with **Inno Setup 6**:

- **Option A — Command Line:**
  ```powershell
  & "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer.iss
  ```
- **Option B — Inno Setup GUI:**
  1. Open `installer.iss` in **Inno Setup Compiler**.
  2. Click **Build → Compile** (or press `Ctrl + F9`).

The compiled installer will be created at:
- `dist\TamasLounge_Setup_v2.3.2.exe`

> **Updating the Version:** Update `<Version>`, `<AssemblyVersion>`, and `<FileVersion>` in `RestaurantManager.csproj`, and update `AppVersion` / `OutputBaseFilename` in `installer.iss` before rebuilding.

---

## Notes
- Compiled `.exe` files, build outputs (`bin/`, `obj/`, `dist/`, `publish/`), and local runtime database files (`restaurant.db`) are excluded via `.gitignore`.
