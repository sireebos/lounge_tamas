# Tamas Lounge — Restaurant & Bar POS Manager

Point-of-sale, inventory management, waiter tracking, and reporting suite for **Tamas Lounge**. This repository contains both the **Windows Desktop Application** (WPF / .NET 8) and the **Web POS** (React + Node.js).

---

## Project Structure

```text
.
├── Data/                     # EF Core SQLite context & menu seed data
├── Models/                   # Domain models
├── Resources/                # Branding assets & product images
├── Services/                 # Business logic, sync, printing, recovery & update services
├── Views/                    # WPF UI views & dialogs (Dashboard, Orders, Inventory, Reports, Daily Stock)
├── web_pos/                  # Web POS application
│   ├── client/               # React 19 + Vite + Tailwind CSS 4 frontend
│   └── server/               # Express + PostgreSQL / PGlite backend API
├── RestaurantManager.csproj  # .NET 8 WPF project (v2.3.2)
├── default_restaurant.db     # Default initial SQLite database
├── installer.iss             # Inno Setup installer script
└── catalog.html              # Product catalog reference
```

---

## 1. Windows Desktop App (WPF / .NET 8)

### Features
- **POS & Order Management** with payment settlement and thermal receipt printing
- **Inventory & Daily Stock** tracking, stock adjustments, and inventory reconciliation
- **Waiter & Operator Management** with role-based login (`BCrypt` password hashing)
- **Reports & Analytics** including waiter reports, date-range exports, and Report Center
- **SQLite Storage** (`Entity Framework Core`) with automatic database recovery and `Serilog` logging

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (Windows)

### Run & Build
```powershell
# Restore dependencies and run
dotnet run

# Build Release binary
dotnet build -c Release

# Publish self-contained Windows executable
dotnet publish -c Release -r win-x64 --self-contained true
```

To package the Windows installer, compile `installer.iss` with [Inno Setup](https://jrsoftware.org/isinfo.php).

---

## 2. Web POS (`web_pos/`)

### Tech Stack
- **Frontend:** React 19, Vite 6, Tailwind CSS 4, Lucide Icons
- **Backend:** Node.js, Express 4, JWT Auth, PostgreSQL (`pg`) with zero-config embedded fallback (`@electric-sql/pglite`)

### Prerequisites
- [Node.js](https://nodejs.org/) (v18+ recommended)

### Setup & Run
```powershell
cd web_pos

# Install all dependencies (root, server, and client)
npm run install:all

# Copy environment template and configure as needed
copy .env.example .env

# Run both API server (port 4000) and Vite dev client concurrently
npm run dev
```

### Environment Variables (`web_pos/.env`)
| Variable | Description | Default |
| --- | --- | --- |
| `DATABASE_URL` | PostgreSQL connection string (leave blank to use built-in embedded PGlite) | *(empty)* |
| `PORT` | Backend API port | `4000` |
| `JWT_SECRET` | Secret key for signing authentication tokens | *(set in `.env`)* |

### Production Build
```powershell
cd web_pos
npm run build
npm start
```

---

## Notes
- Compiled installers (`*.exe`), build outputs (`bin/`, `obj/`, `dist/`, `publish/`), `node_modules/`, `.env`, and runtime `restaurant.db` files are excluded via `.gitignore`.
