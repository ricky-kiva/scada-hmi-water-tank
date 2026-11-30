# Mission: Simple Tank Level Monitoring & Control System — V1

## Why

Industrial automation systems rely on clear separation between field control (PLC) and operator supervision (SCADA-HMI). This project demonstrates essential industrial SCADA and HMI capabilities—real-time monitoring, operator command dispatch, alarm visibility, historical trending, periodic data logging, and safe database backup—in a focused, clean, modular, and maintainable desktop application without unnecessary enterprise complexity.

## Vision

Deliver a modern, Windows 11-inspired Fluent WPF dashboard built around a **Bento Box layout** where each monitoring, control, and alarming module is self-contained, drag-and-drop reorderable, and persisted across sessions. The HMI acts as a crisp, responsive presentation and logging layer that communicates cleanly with an external PLC over **Modbus TCP** via an explicit integration contract (`PLC_SCADA_Integration_Contract.md`).

## Target Audience

- **Operators & Testers:** Users monitoring tank water level, managing machine Start/Stop, adjusting filling/draining commands and alarm thresholds, inspecting historical trends, reacting to faults/alarms, and exporting database backups.
- **Automation & Software Engineers:** Reviewers and developers evaluating clean WPF MVVM architecture, contract-driven PLC–SCADA integration, TDD/BDD testability, and production-minded error handling in a compact industrial application.

## Scope

### In Scope (This Repository — WPF SCADA/HMI Only)

1. **Bento Box Dashboard UI (Fluent Design):**
   - Grid-based Bento Box layout supporting mixed dimensions (1:1 square and horizontal rectangular tiles) using Windows 11-inspired WPF Fluent styling and centralized Resource Dictionaries, Styles, and Triggers.
   - Drag-and-drop reordering of Bento Boxes with layout persistence across application sessions.
   - Application header with title on the left and a top-right Settings cog icon opening a floating Settings dialog.
2. **Monitoring Modules:**
   - **Tank Level (1:1 Square):** Dynamic water-level tank illustration with numeric percentage (`0–100%`).
   - **Alarm Status (1:1 Square):** Alarm/beacon illustration with clear active (red) vs. inactive visual states reflecting both **Tank Fault** and **High-Level** alarms.
   - **Tank Level Trend (Horizontal Rectangle):** Real-time / near-real-time tank level vs. time graph displaying timestamps, percentages, and historical records from SQLite.
3. **Control Modules:**
   - **Filling & Draining Control:** Independent `0–100` sliders for filling and draining commands, each with an immediate `OFF` button that sets the command value to `0`, aligned with the documented Level Tank control mechanism via the PLC integration contract.
   - **Alarm Threshold Configuration:** `0–100%` slider (default `80%`) communicated to the PLC over Modbus TCP.
   - **Machine Start/Stop (1:1 Square):** Start/Stop control with clear running (green) vs. stopped visual feedback reflecting PLC-owned machine state.
4. **Modbus TCP Communication:**
   - Contract-driven client communicating commands/thresholds (`SCADA → PLC`) and reading tank measurements, machine state, and alarm/fault statuses (`PLC → SCADA`) per `PLC_SCADA_Integration_Contract.md`.
   - Explicit handling of communication failures, timeouts, and recovery.
5. **Local SQLite Logging & Backup:**
   - Non-blocking automatic logging every **10 seconds** storing only: `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, and `AlarmActive`.
   - Schema versioning, migrations, parameterized queries, and graceful error handling.
   - **Database Backup** in the Settings dialog exporting a consistent SQLite backup to the Windows default Downloads folder (even while logging runs), with extensible settings architecture.
6. **Testing & Release:**
   - Unit tests (`xUnit`) and BDD scenarios (`Reqnroll`), plus CI/CD automation (GitHub Actions) producing a standalone Windows executable for GitHub Releases.

### Out of Scope (Excluded from This Repository)

- **PLC & Simulation Implementation:** CODESYS Structured Text (ST) programming, PLC state machine (`STOPPED`, `RUNNING`, `FAULT`), Function Blocks/Actions, rate-of-change calculation, alarm evaluation, and FactoryForge (`Level Tank`, `Alarm Beacon`) simulation live in a separate repository and are excluded here.
- **Duplicating PLC Calculations in HMI:** Real-time process math, alarm activation, and machine state ownership remain on the PLC.
- **Additional Settings Beyond Database Backup:** Deferred to future versions; only the extensible dialog shell and Database Backup are in V1.
- **Enterprise-Scale Overhead:** Multi-user authentication, cloud backends, or speculative abstractions not justified by this focused project.

## Success Criteria

- All dashboard Bento Boxes render with Fluent styling, support drag-and-drop reordering, and restore their saved positions on restart.
- Operator controls (`Start/Stop`, `Fill` + `OFF`, `Drain` + `OFF`, `Alarm Threshold` default `80%`) and live indicators (`Tank Level`, `Alarm Status`, `Tank Level Trend`) operate reliably via the Modbus TCP contract.
- SQLite logs the 6 required fields every 10 seconds without blocking the UI thread, and the Trend graph displays historical + live data.
- Database Backup produces a valid, consistent SQLite file in the Windows Downloads folder even during active logging, with clear success/error feedback.
- `xUnit` unit tests and `Reqnroll` BDD scenarios pass, and CI builds/packages a standalone Windows executable.

## Assumptions & Open Questions

- **Assumption:** `PLC_SCADA_Integration_Contract.md` will be provided from the PLC repository before finalizing Modbus register mappings and scaling.
- **Open Question:** Which specific NuGet packages will be chosen for Modbus TCP (e.g., `NModbus`), SQLite (`Microsoft.Data.Sqlite`), and charting (custom WPF vs. lightweight chart package) after `socket` security inspection and `ctx7` documentation verification?
- **Open Question:** Default Modbus TCP connection target (IP/port) and polling interval prior to receiving `PLC_SCADA_Integration_Contract.md` (configurable or contracted default).
