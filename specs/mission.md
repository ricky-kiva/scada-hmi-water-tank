# Mission: Simple Tank Level Monitoring & Control System — V1

## Why

Industrial automation systems rely on clear separation between field control (PLC) and operator supervision (SCADA-HMI). This project demonstrates essential industrial SCADA and HMI capabilities—real-time monitoring, operator command dispatch, alarm visibility, historical trending, periodic data logging, and safe database backup—in a focused, clean, modular, and maintainable desktop application without unnecessary enterprise complexity.

## Vision

Deliver a modern, Windows 11-inspired Fluent WPF dashboard built around a **Bento Box layout** where each monitoring, control, and alarming module is self-contained, drag-and-drop reorderable, and persisted across sessions. The HMI acts as a crisp, responsive presentation and logging layer that communicates cleanly with an external PLC over **Modbus TCP** via an explicit integration contract (`docs/contract/PLC_SCADA_Integration_Contract.md`).

## Target Audience

- **Operators & Testers:** Users monitoring tank water level, managing machine Start/Stop, adjusting filling/draining commands and alarm thresholds, inspecting historical trends, reacting to faults/alarms, and exporting database backups.
- **Automation & Software Engineers:** Reviewers and developers evaluating clean WPF MVVM architecture, contract-driven PLC–SCADA integration, TDD/BDD testability, and production-minded error handling in a compact industrial application.

## Scope

### In Scope (This Repository — WPF SCADA/HMI Only)

1. **Bento Box Dashboard UI (Fluent Design):**
   - Grid-based Bento Box layout supporting mixed dimensions (1:1 square and horizontal rectangular tiles) using Windows 11-inspired WPF Fluent styling and centralized Resource Dictionaries, Styles, and Triggers.
   - Drag-and-drop reordering of Bento Boxes with layout persistence across application sessions.
   - Application header with title on the left and a top-right Settings cog icon opening a floating Settings dialog (Modbus TCP IP/port, polling interval, and database backup export).
2. **Monitoring Modules:**
   - **Tank Level (1:1 Square):** Dynamic water-level tank illustration with numeric percentage (`0–100%`).
   - **Alarm Status (1:1 Square):** Alarm/beacon illustration with clear active (red) vs. inactive visual states reflecting both **Tank Fault** and **High-Level** alarms.
   - **Tank Level Trend (Horizontal Rectangle):** Real-time / near-real-time tank level vs. time graph built with custom WPF rendering, displaying timestamps, percentages, and historical records from SQLite.
3. **Control Modules:**
   - **Filling & Draining Control:** Independent `0–100` sliders for filling and draining commands, each with an immediate `OFF` button that sets the command value to `0`, aligned with the documented Level Tank control mechanism via the PLC integration contract.
   - **Alarm Threshold Configuration:** `0–100%` slider (default `80%`) communicated to the PLC over Modbus TCP.
   - **Machine Start/Stop (1:1 Square):** Start/Stop control with clear running (green) vs. stopped visual feedback reflecting PLC-owned machine state.
4. **Modbus TCP Communication:**
   - Contract-driven `NModbus` client communicating commands/thresholds (`SCADA → PLC`) and reading tank measurements, machine state, and alarm/fault statuses (`PLC → SCADA`) per `docs/contract/PLC_SCADA_Integration_Contract.md`.
   - User-configurable Modbus TCP target (IP address and TCP port) and polling interval in the Settings dialog, persisted across sessions.
   - Explicit handling of communication failures, timeouts, and recovery.
5. **Local SQLite Logging & Backup:**
   - Non-blocking automatic logging via `Microsoft.Data.Sqlite` every **10 seconds** storing only: `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, and `AlarmActive`.
   - Schema versioning, migrations, parameterized queries, and graceful error handling.
   - **Database Backup** in the Settings dialog exporting a consistent SQLite backup to a user-configurable destination folder (defaulting to the Windows Downloads folder), even while logging runs, with an extensible settings architecture.
6. **Testing & Release:**
   - Unit tests (`xUnit`) and BDD scenarios (`Reqnroll`), plus CI/CD automation (GitHub Actions) producing a standalone Windows executable for GitHub Releases.

### Out of Scope (Excluded from This Repository)

- **PLC & Simulation Implementation:** CODESYS Structured Text (ST) programming, PLC state machine (`STOPPED`, `RUNNING`, `FAULT`), Function Blocks/Actions, rate-of-change calculation, alarm evaluation, and FactoryForge (`Level Tank`, `Alarm Beacon`) simulation live in a separate repository and are excluded here.
- **Duplicating PLC Calculations in HMI:** Real-time process math, alarm activation, and machine state ownership remain on the PLC.
- **Additional Unrelated Settings:** Only V1 Settings features (Modbus TCP IP/port, polling interval, and Database Backup with configurable export path) are included; additional settings remain deferred while keeping the dialog architecture extensible.
- **Enterprise-Scale Overhead:** Multi-user authentication, cloud backends, or speculative abstractions not justified by this focused project.

## Success Criteria

- All dashboard Bento Boxes render with Fluent styling, support drag-and-drop reordering, and restore their saved positions on restart.
- Operator controls (`Start/Stop`, `Fill` + `OFF`, `Drain` + `OFF`, `Alarm Threshold` default `80%`) and live indicators (`Tank Level`, `Alarm Status`, custom WPF `Tank Level Trend`) operate reliably via the Modbus TCP contract using Settings-configured connection and polling parameters.
- SQLite logs the 6 required fields every 10 seconds without blocking the UI thread, and the Trend graph displays historical + live data.
- Database Backup produces a valid, consistent SQLite file in the configured export folder (defaulting to Windows Downloads) even during active logging, with clear success/error feedback.
- `xUnit` unit tests and `Reqnroll` BDD scenarios pass, and CI builds/packages a standalone Windows executable.

## Assumptions & Open Questions

- **Assumption:** `docs/contract/PLC_SCADA_Integration_Contract.md` (V1.0) is the authoritative, version-controlled source for Modbus register mappings, data scaling, default connection/polling presets, and disconnect/recovery behavior. PLC-side implementation remains in the separate PLC repository.
- **Open Questions:** None. The contract is present in this repository; future contract revisions must be synced to `docs/contract/PLC_SCADA_Integration_Contract.md` before SCADA implementation changes.
