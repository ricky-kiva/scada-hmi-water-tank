# Requirements: Phase 2 — Dashboard Vertical Slices & BDD Verification

**Status:** Draft — awaiting review
**Source:** `specs/roadmap.md` Phase 2; `specs/mission.md`; `specs/tech-stack.md`
**Contract:** `docs/contract/PLC_SCADA_Integration_Contract.md` (V1.0)

## Objective

Complete the operator-facing HMI: persistent Bento dashboard, settings, live monitoring and controls, alarms, 10-second SQLite logging, custom trend, database backup, and BDD coverage. Phase 1 services and repositories are reused; no PLC logic is added.

## Scope

### In

- Header with title and Settings dialog (IP, port, polling interval, backup path).
- Bento grid with 1:1 and horizontal tiles, drag-and-drop order, persisted layout.
- Tiles: Tank Level, Machine Start/Stop, Fill/Drain controls with OFF, Alarm Threshold, Alarm Status, Trend.
- Service implementations: monitoring, machine control, alarm management, 10-second logging, database backup.
- Custom WPF trend chart; no chart package.
- xUnit ViewModel/service tests and Reqnroll scenarios for the 10 prioritized behaviors.

### Out

- Phase 3 review gates, CI/CD, packaging, release.
- PLC/CODESYS logic, state machine, rate-of-change, alarm evaluation, FactoryForge.
- Additional settings or enterprise features.
- New third-party packages.

## Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Bento layout | Fixed grid, tile IDs + fixed spans, order in `Settings.BentoLayout` | Simple, deterministic, easy to persist/test |
| Settings apply | Save JSON, rebuild Modbus options, reconnect | No app restart; contract values stay consistent |
| Tile structure | One ViewModel/View per tile, `DataTemplate` mapping | Isolated features, testable commands |
| Logging | 10-second background loop using `ITankLogRepository` | Keeps UI and poll loop responsive |
| Backup | `SqliteConnection.BackupDatabase` | Consistent copy during active logging |
| Trend | Custom WPF `Canvas`/`Polyline` | No charting dependency; mission constraint |
| Alarm source | PLC flags from `TankSnapshot.Alarm` | PLC is the single source of truth |

## Context & Constraints

- Runtime: .NET 10 WPF, nullable enabled, MVVM via `CommunityToolkit.Mvvm`.
- Contract defaults: `127.0.0.1:502`, Unit ID `1`, timeout `2000 ms`, poll `250 ms`; poll allowed `200–500 ms`.
- FLOAT32 writes use FC `16` count `2`; UI commands clamp to `0–100` and never send `NaN`/`Infinity`.
- Slider drags throttle/debounce `100–150 ms` and send the final value on release; Start/Stop, Fill OFF, Drain OFF write immediately.
- Machine state and fault auto-clear follow the contract; SCADA resets its toggle when the PLC is not running.
- Historical table stores exactly `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`.
- Logging interval is fixed at 10 seconds and must not block the UI thread.
- Backups default to Windows Downloads, are user-configurable, and remain consistent during logging.
- Bento layout persists across restarts and must tolerate reduced tile sets.

## Dependencies

- Phase 1 complete on `main`: DI/Fluent shell, models, settings, SQLite repository, Modbus client.
- Existing interfaces: `ITankMonitoringService`, `IMachineControlService`, `IAlarmManagementService`, `IDataLoggingService`, `IDatabaseBackupService`, `ISettingsService`, `ITankLogRepository`, `IModbusCommunicationService`.

## Open Questions

None.
