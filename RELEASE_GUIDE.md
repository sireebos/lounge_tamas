# Tamas Lounge POS — Release & GitHub Auto-Update Guide

Follow these steps whenever you are ready to ship a new version of **Tamas Lounge POS** and deliver it automatically to client PCs via GitHub Releases.

---

## Step 1: Bump the Application Version
Open `RestaurantManager.csproj` and update all three version tags to your new semantic version (for example, `2.3.4`):

```xml
<Version>2.3.4</Version>
<AssemblyVersion>2.3.4.0</AssemblyVersion>
<FileVersion>2.3.4.0</FileVersion>
```

> **Note:** You do **not** need to manually edit `installer.iss` or `version.json` for version numbers — `BuildInstaller.ps1` syncs both files automatically from `RestaurantManager.csproj`.

---

## Step 2: Update Release Notes (Optional)
Open `version.json` and update `"release_notes"` with a short summary of what changed in this release:

```json
{
  "version": "2.3.4",
  "release_date": "2026-12-03",
  "download_url": "https://github.com/sireebos/lounge_tamas/releases/download/v2.3.4/TamasLounge_Setup_v2.3.4.exe",
  "is_mandatory": false,
  "release_notes": "v2.3.4: Summary of improvements and fixes."
}
```

---

## Step 3: Run the Stress Test (Recommended for Major Changes)
Verify high-volume load, concurrent transactions, and backup integrity on an isolated temporary database:

```powershell
dotnet run -- --stress-test
```

Confirm it prints `STRESS TEST PASSED WITH ZERO ERRORS`.

---

## Step 4: Build, Verify, Package & Sign the Installer
Run the automated release pipeline from the repository root:

```bat
BuildInstaller.bat
```

This automatically runs:
1. `[0/8]` Syncs version numbers into `installer.iss` and `version.json`.
2. `[1/8]` Builds `Release` configuration.
3. `[2/8]` Executes the 17-point `--verify` suite (`ALL 17 VERIFICATION CHECKS PASSED PERFECTLY!`).
4. `[3/8]` Regenerates a clean `default_restaurant.db`.
5. `[4/8]` Publishes self-contained `win-x64` binaries into `publish\`.
6. `[5/8]` Authenticode-signs `publish\TamasLounge.exe` (`imax Digital Fusion`).
7. `[6/8]` Compiles `installer.iss` with Inno Setup 6 into `dist\TamasLounge_Setup_v<Version>.exe`.
8. `[7/8]` Signs `dist\TamasLounge_Setup_v<Version>.exe` (`Status=Valid`) and exports the public certificate `certs\imaxDigitalFusion_CodeSigning.cer`.
9. `[8/8]` Copies the signed installer to `dist\TamasLounge_Setup.exe` and root `TamasLounge_Setup.exe`.

---

## Step 5: Commit & Push Code to GitHub
Never commit `dist/`, `publish/`, `bin/`, `obj/`, or private keys (`.gitignore` excludes them automatically).

```powershell
git status
git add -A
git commit -m "Release v2.3.4"
git push origin main
```

---

## Step 6: Publish the GitHub Release (Required for Client Auto-Updates)
1. Open `https://github.com/sireebos/lounge_tamas` in your browser.
2. Confirm repository visibility is **Public** under **Settings → General → Danger Zone** (unauthenticated client workstations receive `HTTP 404` from GitHub API if the repository is Private).
3. Go to **Releases → Draft a new release**.
4. **Choose a tag:** Type `v2.3.4` (matching `<Version>` with a `v` prefix, e.g., `v2.3.3` or `v2.3.4`) and select **Create new tag on publish**.
5. **Target branch:** `main`.
6. **Release title & notes:** Enter `Tamas Lounge POS v2.3.4` and paste your release notes.
7. **Attach binaries:** Drag and drop `dist\TamasLounge_Setup_v2.3.4.exe` into the assets box.
   - **Important:** Keep the `.exe` filename intact (`TamasLounge_Setup_v<Version>.exe`) so `UpdateService` selects it automatically as the direct Windows setup asset.
8. Click **Publish release**.

---

## Step 7: How Client PCs Receive the Update
- On startup (and manually under **File → Software Updates** or **Settings → Software Updates**), the app queries:
  1. `https://api.github.com/repos/sireebos/lounge_tamas/releases/latest`
  2. Fallback: `https://raw.githubusercontent.com/sireebos/lounge_tamas/main/version.json`
- When a newer version is detected, administrators/developers see the update banner (**⬇ Update Now**) and the **Software Updates** panel (**⬇ Download & Install Update**).
- Clicking install downloads and verifies the signed `.exe`, creates an automatic pre-update SQLite backup in `%APPDATA%\TamasLounge\Backups\`, closes the app cleanly, and launches the upgrade installer without overwriting `%APPDATA%\TamasLounge\restaurant.db`.
