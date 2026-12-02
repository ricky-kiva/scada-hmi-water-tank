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

Windows desktop SCADA/HMI client for monitoring and controlling a water tank over Modbus TCP. Paired with the CODESYS V3.5 PLC project in [`ricky-kiva/plc-water-tank`](https://github.com/ricky-kiva/plc-water-tank) and [FactoryForge](https://github.com/malgaroshy-maker/factoryforge) 3D simulation via [`PLC_SCADA_Integration_Contract.md`](docs/contract/PLC_SCADA_Integration_Contract.md).

## Features

- **Bento Box dashboard** — drag-and-drop reorderable tiles with saved layout and Light/Dark themes.
- **Tank & machine control** — Start/Stop command, live `0–100%` tank gauge, and fill/drain sliders with `OFF` buttons.
- **Alarms** — configurable high-level threshold (`80%` default) with High-Level and Tank Fault beacon indicators.
- **Live & historical trends** — Tank Level Trend and Rate of Change Trend (`%/s`).
- **SQLite logging & backup** — background `10 s` history logging and on-demand database export.
- **Settings** — Modbus TCP IP/port/unit ID, polling/logging intervals, theme, and backup folder.

## Screenshots

### Normal Operation

![Normal tank level monitoring](docs/assets/readme-ss-no-alarm-1-1-c.jpg)

### High-Level Alarm Active

![High-level alarm active](docs/assets/readme-ss-alarm-1-1-c.jpg)

### FactoryForge 3D Simulation

![FactoryForge 3D tank simulation](docs/assets/readme-ss-sim-1-1-c.jpg)

## Prerequisites

- **Packaged release:** Windows 10 or 11 (`x64`) — no .NET runtime install needed.
- **From source:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- **Live simulation (optional):** [CODESYS V3.5](https://www.codesys.com/) (`CODESYS Control Win V3`) and [FactoryForge 1.1.1](https://github.com/malgaroshy-maker/factoryforge).

## Installation

Download artifacts from [Releases](https://github.com/ricky-kiva/scada-hmi-water-tank/releases):

- **Installer (recommended):** Run `ScadaHmiWaterTank-<version>-setup.exe` (installs per user under `%LOCALAPPDATA%\Programs\ScadaHmiWaterTank`).
- **Portable:** Extract `ScadaHmiWaterTank-<version>-portable-win-x64.zip` and run `ScadaHmiWaterTank.exe`.

Verify checksums against `SHA256SUMS.txt`:

```powershell
(Get-FileHash .\ScadaHmiWaterTank-<version>-setup.exe -Algorithm SHA256).Hash
```

> Binaries use a self-signed Authenticode certificate, so Windows SmartScreen may show an unknown-publisher warning.

## Running with CODESYS & FactoryForge

### A. CODESYS

1. Open **CODESYS Control Win V3** (search from the Windows taskbar).
2. Open the PLC project in **CODESYS V3.5**.
3. Build: **Build → Generate Code** (`F11`).
4. Configure communication (if needed):
   - Select **Device** in the left **Devices** pane.
   - Open **Communication Settings** → **Scan Network**, select your PC name, and press **Enter** in the dropdown.
   - Confirm both **Gateway** and your PC show green indicators.
5. Log in: **Online → Login** (`Alt + F8`).
6. Start PLC: **Debug → Start** (`F5`).

### B. FactoryForge

1. Open **Command Prompt** or **PowerShell** and run (replace `your-factory-forge-directory` with your actual path):
   ```powershell
   your-factory-forge-directory\factoryforge-sidecar.exe connect --driver modbus-tcp -o host 127.0.0.1 -o port 5502
   ```
2. Open **FactoryForge**, click **Open Saved Scene**, and choose `simulation/tank_level_monitoring.json`.
3. Confirm the top-right driver indicator is green and shows `tank-level-monitoring`.

### C. HMI

Launch `ScadaHmiWaterTank.exe` (connects by default to `127.0.0.1:502`, Unit ID `1`; starts in standby mode if no PLC is present).

## Development & Tests

```powershell
dotnet restore ScadaHmiWaterTank.slnx
dotnet build ScadaHmiWaterTank.slnx -c Release --no-restore -warnaserror
dotnet test ScadaHmiWaterTank.slnx -c Release
dotnet run --project ScadaHmiWaterTank.csproj
```

Local standalone `win-x64` package build (output in `artifacts/`):

```powershell
./build/package.ps1 -SkipInstaller
```

## Data Paths

| Purpose | Default Location |
|---|---|
| Settings | `%LOCALAPPDATA%\ScadaHmiWaterTank\settings.json` |
| SQLite history DB | `%LOCALAPPDATA%\ScadaHmiWaterTank\tank-history.db` |
| Database backups | `%USERPROFILE%\Downloads` |

## Release & Rollback

- **CI / Release:** `.github/workflows/ci.yml` runs build, unit/BDD tests, and portable packaging; pushing a `v*` tag matching `<Version>` triggers `.github/workflows/release.yml` to build, test, sign, and publish installer + portable assets to GitHub Releases.
- **Rollback:** Delete or demote the release (`gh release delete vX.Y.Z --yes`) and tag (`git push origin :refs/tags/vX.Y.Z`), roll operators back to the previous release, and tag a patched version.

## Attribution

- **Developer:** [Rickyslash](https://rickyslash.my.id)
- **FactoryForge:** [Mahamed Algaroshy](https://github.com/malgaroshy-maker/factoryforge)

## License

GNU General Public License v3.0 — see [`LICENSE.txt`](LICENSE.txt).
