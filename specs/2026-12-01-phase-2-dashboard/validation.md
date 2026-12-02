# Validation: Phase 2 — Dashboard Vertical Slices & BDD Verification

A Phase 2 change is mergeable only when every gate below passes.

## Build & Runtime

- [ ] `dotnet build` succeeds with zero warnings/errors on new code.
- [ ] `dotnet test` passes all Phase 1 and Phase 2 tests, including Reqnroll.
- [ ] `dotnet run` launches the dashboard; closing exits cleanly.

## Slice A — Shell, Layout & Settings

- [ ] Header shows the title and Settings cog.
- [ ] Bento grid renders 1:1 and horizontal tiles consistently.
- [ ] Drag-and-drop reorders tiles; the order survives restart.
- [ ] Missing or unknown saved tile IDs do not crash or duplicate tiles.
- [ ] Settings edit IP, port, poll interval (`200–500 ms`), and backup path; save persists and reconnects; cancel changes nothing.

## Slice B — Monitoring & Controls

- [ ] Tank Level shows live `0–100 %` and updates from snapshots.
- [ ] Start/Stop reflects PLC `MachineState`; running uses green feedback; fault/stop resets the toggle.
- [ ] Fill and Drain sliders write throttled updates and the final value; OFF writes `0` immediately.
- [ ] Alarm Threshold defaults to the adopted PLC value and writes the same way.
- [ ] No control sends values outside `0–100` or non-finite values.

## Slice C — Alarms, Logging, Trend & Backup

- [ ] Alarm tile reflects `TankFault`, `HighLevelAlarm`, and `AlarmActive` from the PLC only.
- [ ] Exactly one row is written every 10 seconds with the six required fields.
- [ ] Logging does not block the UI thread or Modbus polling.
- [ ] Trend displays historical plus live samples with time/percentage labels and does not freeze UI.
- [ ] Backup creates a valid SQLite file in the configured folder (default Downloads) while logging runs.
- [ ] Backup success/error feedback is visible; failures use `BackupOperationException`.

## BDD Coverage

- [ ] Start/Stop command.
- [ ] Fill slider and OFF.
- [ ] Drain slider and OFF.
- [ ] Alarm threshold update.
- [ ] High-level alarm display.
- [ ] Tank fault display.
- [ ] Live tank level.
- [ ] 10-second historical logging.
- [ ] PLC communication failure.
- [ ] Database backup.

## Scope Guard

- [ ] No PLC/CODESYS calculations or simulation code.
- [ ] No Phase 3 CI, packaging, or release work.
- [ ] No new NuGet dependency (trend is custom WPF).
- [ ] No placeholder tile or service presented as complete.

## Test Matrix

| Area | Coverage | Command |
|---|---|---|
| Shell/settings | Layout round-trip, settings validation/apply | `dotnet test --filter "FullyQualifiedName~MainViewModel\|FullyQualifiedName~SettingsViewModel"` |
| Monitoring/control | Service delegation, clamp, connect lifecycle | `dotnet test --filter "FullyQualifiedName~TankMonitoringService\|FullyQualifiedName~MachineControlService"` |
| Tiles | Level, machine, fill/drain, threshold, alarm commands | `dotnet test --filter "FullyQualifiedName~ViewModel"` |
| Logging/trend | 10s loop, cancellation, errors, trend windowing | `dotnet test --filter "FullyQualifiedName~DataLoggingService\|FullyQualifiedName~TrendViewModel"` |
| Backup | Consistent export during inserts | `dotnet test --filter "FullyQualifiedName~DatabaseBackupService"` |
| BDD | 10 scenarios | `dotnet test` |

## Merge Procedure

- [ ] PR links issue #9 and summarizes Phase 2 scope.
- [ ] Human review approved.
- [ ] Branch `feature/9-phase-2-dashboard` merged and deleted.
- [ ] Issue #9 closed after merge.
