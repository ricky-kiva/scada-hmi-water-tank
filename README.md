<p align="center">
  <img src="docs/assets/readme-logo-1-1-c.png" alt="Simple SCADA &amp; HMI Water Tank" width="420">
</p>

<h1 align="center">Simple SCADA &amp; HMI Water Tank</h1>

<p align="center">
  <a href="https://github.com/ricky-kiva/scada-hmi-water-tank/actions/workflows/ci.yml"><img src="https://github.com/ricky-kiva/scada-hmi-water-tank/actions/workflows/ci.yml/badge.svg" alt="CI status"></a>
  <a href="https://dotnet.microsoft.com/en-us/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 10"></a>
  <a href="https://github.com/ricky-kiva/plc-water-tank"><img src="https://img.shields.io/badge/CODESYS-V3.5-0066B2" alt="CODESYS V3.5"></a>
  <a href="https://github.com/malgaroshy-maker/factoryforge"><img src="https://img.shields.io/badge/FactoryForge-1.1.1-2E7D32" alt="FactoryForge 1.1.1"></a>
</p>

Windows desktop SCADA/HMI client (`ScadaHmiWaterTank`) for real-time water tank level monitoring and valve control over Modbus TCP. Built with .NET 10 WPF, MVVM (`CommunityToolkit.Mvvm`), SQLite (`Microsoft.Data.Sqlite`), and `NModbus`, paired with a CODESYS V3.5 PLC and FactoryForge 3D process simulation.

> **Repository scope:** This repository contains only the WPF SCADA/HMI desktop client. The CODESYS PLC program lives in [`ricky-kiva/plc-water-tank`](https://github.com/ricky-kiva/plc-water-tank), and both sides communicate strictly via [`docs/contract/PLC_SCADA_Integration_Contract.md`](docs/contract/PLC_SCADA_Integration_Contract.md). When no PLC is reachable, the HMI still launches cleanly into standby mode.

## Features

- **Bento Box operator dashboard** — drag-and-drop reorderable 1:1 and horizontal tiles with session-persisted arrangement and Windows 11-inspired Fluent Light/Dark themes.
- **Machine control & tank level gauge** — Start/Stop command with running/stopped state feedback and dynamic `0–100%` water-level illustration.
- **Fill & drain valve control** — `0–100%` setpoint sliders with immediate `OFF` (`0`) actions.
- **High-level & fault alarming** — configurable `0–100%` alarm threshold (default `80%`) synced to the PLC plus clear Tank Fault and High-Level alarm beacon states.
- **Live & historical trend charts** — custom WPF Tank Level Trend (with live limit overlay) and Rate of Change Trend (`%/s`).
- **Non-blocking SQLite logging & backup** — schema-versioned local history logging (`10 s` default interval) and consistent online backup export defaulting to Windows `Downloads`.
- **Settings & Modbus diagnostics** — vertically resizable Settings dialog for Modbus TCP IP/port/unit ID, polling/timeout/auto-retry, logging interval/retention, theme, backup path, and `SimCommsOk` simulation link feedback.

## Screenshots

### Normal Operation

![Normal tank level monitoring](docs/assets/readme-ss-no-alarm-1-1-c.jpg)

### High-Level Alarm Active

![High-level alarm active](docs/assets/readme-ss-alarm-1-1-c.jpg)

### FactoryForge 3D Simulation

![FactoryForge 3D tank simulation](docs/assets/readme-ss-sim-1-1-c.jpg)

## Prerequisites

- **Running packaged releases:** Windows 10 or 11 (`x64`). Both the per-user installer and portable ZIP are self-contained and require no separate .NET runtime.
- **Building from source:** Windows with [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- **Closed-loop simulation (optional):**
  - [CODESYS V3.5](https://www.codesys.com/) (`CODESYS Control Win V3`) with [`ricky-kiva/plc-water-tank`](https://github.com/ricky-kiva/plc-water-tank)
  - [FactoryForge 1.1.1](https://github.com/malgaroshy-maker/factoryforge)
- **Local installer packaging & signing (optional):** [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`) and Windows SDK (`signtool.exe`).

## Installation

Download the latest release artifacts from [Releases](https://github.com/ricky-kiva/scada-hmi-water-tank/releases):

- **Installer (recommended):** Run `ScadaHmiWaterTank-<version>-setup.exe` for per-user installation under `%LOCALAPPDATA%\Programs\ScadaHmiWaterTank` (no administrator rights required).
- **Portable:** Extract `ScadaHmiWaterTank-<version>-portable-win-x64.zip` anywhere and launch `ScadaHmiWaterTank.exe`.

Verify any download against `SHA256SUMS.txt`:

```powershell
(Get-FileHash .\ScadaHmiWaterTank-<version>-setup.exe -Algorithm SHA256).Hash
```

> Release binaries are Authenticode-signed with an RFC 3161 timestamp. Because the current signing certificate is self-signed, Windows SmartScreen may show an unknown-publisher prompt until SmartScreen reputation or a CA-issued certificate is established.

## Running with CODESYS & FactoryForge

### A. Start CODESYS PLC

1. Open **CODESYS Control Win V3** (search from the Windows taskbar).
2. Open the PLC project (`ricky-kiva/plc-water-tank`) in **CODESYS V3.5**.
3. Build the PLC project: **Build → Generate Code** (`F11`).
4. Configure communication settings (if needed):
   - Select **Device** in the left **Devices** pane.
   - Open **Communication Settings** → **Scan Network**, choose your PC name, and press **Enter** in the device path dropdown.
   - Verify that both **Gateway** and your PC device icon display green indicators.
5. Log in to the PLC: **Online → Login** (`Alt + F8`).
6. Start PLC execution: **Debug → Start** (`F5`).

### B. Connect FactoryForge

1. Open **Command Prompt** or **PowerShell** and start the Modbus sidecar (replace `your-factory-forge-directory` with the actual path):
   ```powershell
   your-factory-forge-directory\factoryforge-sidecar.exe connect --driver modbus-tcp -o host 127.0.0.1 -o port 5502
   ```
2. Open **FactoryForge**.
3. Click **Open Saved Scene** and select `simulation/tank_level_monitoring.json`.
4. Confirm the driver status indicator in the top-right is green and shows `tank-level-monitoring`.

### C. Launch the HMI

Launch `ScadaHmiWaterTank.exe` (or run from source). By default, the HMI connects to Modbus TCP `127.0.0.1:502` (Unit ID `1`) per [`docs/contract/PLC_SCADA_Integration_Contract.md`](docs/contract/PLC_SCADA_Integration_Contract.md).

## Getting Started (Development)

```powershell
dotnet restore ScadaHmiWaterTank.slnx
dotnet build ScadaHmiWaterTank.slnx -c Release --no-restore -warnaserror
dotnet run --project ScadaHmiWaterTank.csproj
```

To package a self-contained single-file `win-x64` executable and portable archive locally into `artifacts/`:

```powershell
./build/package.ps1 -SkipInstaller
```

## Tests

```powershell
dotnet test ScadaHmiWaterTank.slnx -c Release
```

- **xUnit tests** — services, repository/migrations, Modbus register conversion, ViewModels, layout/input helpers, and packaging/resource checks (`234` tests).
- **Reqnroll BDD tests** (`tests/ScadaHmiWaterTank.Tests/Features/`) — end-to-end Given–When–Then acceptance scenarios covering control, alarming, 10-second logging, communication recovery, and consistent SQLite backup (`10` scenarios).

## Data & Configuration

| Purpose | Default Location |
|---|---|
| Settings file | `%LOCALAPPDATA%\ScadaHmiWaterTank\settings.json` |
| SQLite history database | `%LOCALAPPDATA%\ScadaHmiWaterTank\tank-history.db` |
| Database backups | `%USERPROFILE%\Downloads` (configurable in Settings) |

## CI/CD, Release & Rollback

- **CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)):** Restores, builds (`Release`, `-warnaserror`), runs split Unit and BDD `.trx` suites, and verifies unsigned portable packaging on `windows-latest`.
- **Release ([`.github/workflows/release.yml`](.github/workflows/release.yml)):** Triggered by `v*` SemVer tags matching `<Version>` in [`ScadaHmiWaterTank.csproj`](ScadaHmiWaterTank.csproj); builds, tests, compiles [`installer/ScadaHmiWaterTank.iss`](installer/ScadaHmiWaterTank.iss), Authenticode-signs `ScadaHmiWaterTank.exe` and the setup executable, writes `SHA256SUMS.txt`, and creates a GitHub Release using `docs/release-notes/<tag>.md`.
- **Rollback:** Delete or demote the faulty GitHub Release (`gh release delete vX.Y.Z --yes`) and tag (`git push origin :refs/tags/vX.Y.Z`), direct operators to the prior verified release, and ship a patched version tag.

## Attribution

- **Developer:** [Rickyslash](https://rickyslash.my.id)
- **FactoryForge:** [Mahamed Algaroshy](https://github.com/malgaroshy-maker/factoryforge)

## License

GNU General Public License v3.0 — see [`LICENSE.txt`](LICENSE.txt).
