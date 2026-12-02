# ScadaHmiWaterTank

**Simple Tank Level Monitoring & Control System** — a Windows 10/11 (`net10.0-windows`) WPF SCADA/HMI desktop client built with MVVM (`CommunityToolkit.Mvvm`), Dependency Injection, SQLite (`Microsoft.Data.Sqlite`), and Modbus TCP (`NModbus`).

> **Scope Boundary:** This repository contains only the WPF SCADA/HMI desktop application. The CODESYS PLC program and FactoryForge simulation live in a separate repository and communicate strictly via [PLC_SCADA_Integration_Contract.md](docs/contract/PLC_SCADA_Integration_Contract.md).

## Features

- **Bento Box Dashboard:** Drag-and-drop reorderable 1:1 and horizontal tiles with persisted layout and Fluent Light/Dark themes.
- **Monitoring & Operator Controls:** Machine Start/Stop, dynamic tank level gauge (`0–100%`), rate-of-change trend, live + historical Tank Level Trend chart, fill/drain valve sliders with immediate `OFF` (`0`) controls, high-level alarm threshold, and Tank Fault / High-Level alarm beacon.
- **Non-Blocking Persistence & Backup:** Schema-versioned local SQLite logging (`10 s` default interval) and consistent online backup export (default: Windows `Downloads`).
- **Configurable Settings:** Vertically resizable floating Settings dialog for Modbus TCP IP/port/unit ID, polling/timeout/retry timers, logging interval/retention, theme, and backup export path.

## Prerequisites

- **Running packaged releases:** Windows 10/11 (`win-x64`). Self-contained single-file `.exe` and per-user Inno Setup installer require no separate .NET installation.
- **Building from source:** Windows with [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- **Optional packaging & signing:** [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`) for the Windows installer, and Windows SDK (`signtool.exe`) for Authenticode code signing.

## Build, Test, Run & Package

```powershell
# Restore and build (warnings as errors)
dotnet restore ScadaHmiWaterTank.slnx
dotnet build ScadaHmiWaterTank.slnx -c Release --no-restore -warnaserror

# Run all xUnit unit tests and Reqnroll BDD scenarios
dotnet test ScadaHmiWaterTank.slnx -c Release --no-build --no-restore

# Run the desktop HMI locally
dotnet run --project ScadaHmiWaterTank.csproj

# Publish standalone single-file win-x64 .exe + portable .zip into artifacts/
./build/package.ps1 -SkipInstaller

# Direct single-file publish
dotnet publish ScadaHmiWaterTank.csproj -c Release -r win-x64 --self-contained true
```

When no PLC is reachable, the application launches cleanly into standby mode and reports Modbus connection status in the header without crashing.

## Configuration & Data Storage

- **Settings file:** `%LocalAppData%\ScadaHmiWaterTank\settings.json`
  - Defaults: Modbus TCP `127.0.0.1:502`, Unit ID `1`, `250 ms` polling, `2000 ms` timeout, auto-retry every `2 min`, `10 s` SQLite log interval, `7`-day retention, backup export folder `%UserProfile%\Downloads`.
- **SQLite database:** `%LocalAppData%\ScadaHmiWaterTank\tank-history.db`
- **Database backups:** Written on demand from Settings using SQLite online backup while periodic logging continues safely.

## CI/CD, Releases & Rollback

- **Continuous Integration ([.github/workflows/ci.yml](.github/workflows/ci.yml)):** Runs on `windows-latest` for pushes to `main`, PRs, and manual dispatches (`restore`, `Release` build with `-warnaserror`, separate `Unit` and `BDD` test runs, and unsigned portable package check).
- **Signed Releases ([.github/workflows/release.yml](.github/workflows/release.yml)):** Triggered by `v*` SemVer tags matching `<Version>` in [ScadaHmiWaterTank.csproj](ScadaHmiWaterTank.csproj). Builds, tests, compiles `installer/ScadaHmiWaterTank.iss`, Authenticode-signs `ScadaHmiWaterTank.exe` and `ScadaHmiWaterTank-<version>-setup.exe` using `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`, generates `SHA256SUMS.txt`, and publishes the GitHub Release (with notes from `docs/release-notes/<tag>.md`).

### Cutting a Release

1. Update `<Version>` in [ScadaHmiWaterTank.csproj](ScadaHmiWaterTank.csproj) and add `docs/release-notes/v<version>.md`.
2. Verify `dotnet build`, `dotnet test`, and standalone `.exe` smoke launch locally.
3. Push an annotated SemVer tag:
   ```powershell
   git tag -a v1.0.0 -m "Release 1.0.0"
   git push origin v1.0.0
   ```

### Rollback Procedure

1. Mark the faulty GitHub Release as pre-release or delete it (`gh release delete vX.Y.Z --yes`) and delete the tag if the release should be yanked (`git push origin :refs/tags/vX.Y.Z`).
2. Direct operators to install or run the previous verified release from GitHub Releases.
3. Fix the issue on a branch, merge via PR, and publish a new patch tag (e.g., `vX.Y.(Z+1)`).
