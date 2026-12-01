# Implementation Plan: Phase 2 — Dashboard Vertical Slices & BDD Verification

Source: `specs/roadmap.md` (Phase 2), `specs/mission.md`, `specs/tech-stack.md`, `docs/contract/PLC_SCADA_Integration_Contract.md`
Requirements: `specs/2026-12-01-phase-2-dashboard/requirements.md`
Validation: `specs/2026-12-01-phase-2-dashboard/validation.md`

## Overview

Deliver the complete operator dashboard in four lean vertical groups: shell/settings, monitoring and controls, alarms/logging/trend, and backup/BDD. Each group renders working UI tied to the Phase 1 services and leaves `dotnet build` and `dotnet test` green.

## Architecture Decisions

- MVVM only: `CommunityToolkit.Mvvm` ViewModels, bindings and commands; no business logic in code-behind.
- One `MainWindow` with a fixed Bento grid. Tiles are keyed by ID with a fixed 1:1 or horizontal span; drag-and-drop reorders IDs persisted in `Settings.BentoLayout`.
- `TankMonitoringService` owns connect/poll lifecycle; `MachineControlService` and `AlarmManagementService` wrap existing contracts. PLC remains the source of truth.
- UI state updates marshal to the WPF dispatcher; polling and 10-second logging run off the UI thread.
- Logging writes the existing six-field `TankLogEntry` through `ITankLogRepository` every 10 seconds.
- Backup uses `SqliteConnection.BackupDatabase` for a consistent copy while logging continues.
- Trend is custom WPF rendering (`Canvas`/`Polyline`); no third-party chart dependency.
- Settings changes save to JSON and reconnect Modbus without restarting the app.

## Task List

### Group 1 — Shell, Bento Layout & Settings

- [ ] **1.1 Dashboard shell and persistent Bento layout**
  - Acceptance: header title + Settings cog; consistent grid with fixed 1:1/horizontal spans; drag-and-drop reorder; layout saved to `Settings.BentoLayout` and restored after restart; missing/unknown tile IDs fall back without duplicates.
  - Verify: layout-reorder unit test; manual drag, close, reopen.
  - Files: `MainWindow.xaml(.cs)`, `ViewModels/MainViewModel.cs`, `Views/DashboardView.xaml(.cs)`, `Themes/Fluent.xaml`
  - Depends: Phase 1.

- [ ] **1.2 Settings dialog and connection lifecycle**
  - Acceptance: edits Modbus IP/port, polling interval, backup export path; validates port and poll range `200–500 ms`; saves JSON; applies new options by reconnecting Modbus; cancel leaves runtime unchanged.
  - Verify: `SettingsViewModel` tests; manual save/reconnect and restart.
  - Files: `ViewModels/SettingsViewModel.cs`, `Views/SettingsDialog.xaml(.cs)`, `Services/ServiceRegistration.cs`, `App.xaml.cs`
  - Depends: 1.1.

### Checkpoint 1 — Shell
- [ ] Build and tests pass.
- [ ] Layout survives restart; settings apply without restart.

### Group 2 — Monitoring & Operator Controls

- [ ] **2.1 Monitoring, control, and alarm service implementations**
  - Acceptance: connect + start polling through `IModbusCommunicationService`; snapshot/connection events forwarded; writes delegate to Modbus and clamp `0–100`; alarm state mirrors PLC flags.
  - Verify: service unit tests with fake `IModbusCommunicationService`; no PLC-derived alarm calculations.
  - Files: `Services/TankMonitoringService.cs`, `Services/MachineControlService.cs`, `Services/AlarmManagementService.cs`, tests
  - Depends: 1.2.

- [ ] **2.2 Tank Level and Machine Start/Stop tiles**
  - Acceptance: live `0–100 %` level with tank illustration; Start/Stop sends the command and reflects PLC `MachineState`; fault/stop resets the toggle; running state uses green feedback.
  - Verify: ViewModel tests; manual against simulated state.
  - Files: `ViewModels/TankLevelViewModel.cs`, `ViewModels/MachineControlViewModel.cs`, `Views/Tiles/TankLevelTile.xaml`, `Views/Tiles/MachineControlTile.xaml`
  - Depends: 2.1.

- [ ] **2.3 Fill/Drain and Alarm Threshold tiles**
  - Acceptance: independent `0–100` sliders; drag writes throttled to `100–150 ms` and final value on release; OFF writes `0` immediately; threshold defaults to the adopted PLC value and writes the same way; no NaN/Infinity transmitted.
  - Verify: ViewModel command/throttle tests; manual slider and OFF behavior.
  - Files: `ViewModels/FillDrainViewModel.cs`, `ViewModels/AlarmThresholdViewModel.cs`, `Views/Tiles/FillDrainTile.xaml`, `Views/Tiles/AlarmThresholdTile.xaml`
  - Depends: 2.1.

### Checkpoint 2 — Controls
- [ ] All monitoring/control tiles update from live snapshots.
- [ ] Commands reach the Modbus service with correct clamp/debounce behavior.

### Group 3 — Alarms, 10-Second Logging & Trend

- [ ] **3.1 Alarm Status tile**
  - Acceptance: beacon and labels distinguish Tank Fault and High-Level alarm; uses only `TankSnapshot.Alarm` (no local threshold evaluation); inactive state is visually distinct without relying on color alone.
  - Verify: `AlarmStatusViewModel` tests; visual check for active/inactive.
  - Files: `ViewModels/AlarmStatusViewModel.cs`, `Views/Tiles/AlarmStatusTile.xaml`
  - Depends: 2.1.

- [ ] **3.2 Non-blocking 10-second data logging**
  - Acceptance: writes exactly `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive` every 10 seconds; runs off the UI thread; starts with the app; stops cleanly; skips stale values while disconnected; failures use `DataLoggingException` and visible status.
  - Verify: `DataLoggingService` interval/cancel/error tests; manual SQLite row count.
  - Files: `Services/DataLoggingService.cs`, `Services/ServiceRegistration.cs`, tests
  - Depends: 2.1, Phase 1 repository.

- [ ] **3.3 Tank Level Trend tile**
  - Acceptance: custom WPF chart shows historical rows plus live samples, time and percentage axes/labels, and a bounded window; updates without UI freezing.
  - Verify: `TrendViewModel` windowing tests; manual live + historical check.
  - Files: `ViewModels/TrendViewModel.cs`, `Views/Tiles/TrendTile.xaml`, `Controls/TrendChart.xaml(.cs)`
  - Depends: 3.2.

### Checkpoint 3 — Alarms, Logging, Trend
- [ ] Alarm tile reflects PLC flags.
- [ ] 10-second rows appear without UI lag.
- [ ] Trend renders historical and live data.

### Group 4 — Backup & BDD Verification

- [ ] **4.1 Consistent database backup**
  - Acceptance: Settings button exports a valid SQLite backup to the configured folder (default Downloads); unique filename; works while logging is active; success/failure feedback; failures use `BackupOperationException`.
  - Verify: `DatabaseBackupService` test under concurrent inserts; open the exported file and query rows.
  - Files: `Services/DatabaseBackupService.cs`, `ViewModels/SettingsViewModel.cs`, `Views/SettingsDialog.xaml`, tests
  - Depends: 1.2, 3.2.

- [ ] **4.2 Reqnroll scenarios and ViewModel/service tests**
  - Acceptance: Given–When–Then scenarios pass for all 10 prioritized behaviors; xUnit covers ViewModels, settings, logging, backup, and error paths.
  - Verify: `dotnet test` runs both xUnit and Reqnroll.
  - Files: `tests/ScadaHmiWaterTank.Tests/Features/*.feature`, `tests/.../StepDefinitions/*.cs`, new ViewModel tests
  - Depends: Groups 1–3.

- [ ] **4.3 Phase verification**
  - Acceptance: `validation.md` checks pass; no Phase 3 or PLC work included.
  - Verify: `dotnet build`; `dotnet test`; `dotnet run`.
  - Files: none
  - Depends: 4.1, 4.2.

### Checkpoint 4 — Phase Gate
- [ ] `dotnet build` has zero warnings/errors on new code.
- [ ] `dotnet test` passes all Phase 2 xUnit and Reqnroll tests.
- [ ] App launches and every tile, settings, logging, trend, and backup works.
- [ ] Human reviews and approves the Phase 2 PR.

## Risks and Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Drag-and-drop Bento complexity | Medium | Fixed grid + ordered tile IDs and fixed spans; no freeform canvas |
| UI thread blocked by polling/logging | High | Background loops; dispatcher-only property updates |
| Backup while logging corrupts output | Medium | `SqliteConnection.BackupDatabase`; test with concurrent inserts |
| Custom trend overruns schedule | Medium | Fixed window, simple polyline, no chart NuGet |
| BDD step explosion | Medium | One feature file and shared step helpers for 10 behaviors |

## Open Questions

None. Escalate only if the contract or an existing interface must change.
