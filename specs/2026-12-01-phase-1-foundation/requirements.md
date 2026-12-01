# Requirements: Phase 1 — Foundation, Dependencies & Data/Comms Core

**Status:** Draft — awaiting review
**Source:** `specs/roadmap.md` Phase 1; `specs/mission.md`; `specs/tech-stack.md`
**Contract:** `docs/contract/PLC_SCADA_Integration_Contract.md` (V1.0)

## Objective

Build the smallest verifiable foundation for the HMI: verified packages, MVVM + DI application shell, shared contracts/models, SQLite history storage, and a contract-conformant Modbus TCP client core. No dashboard feature work in this phase.

## Scope

### In

- Package verification via `socket`; API verification via `ctx7`.
- WPF shell: DI composition, Fluent resource baseline, startup wiring.
- `/Common` exceptions, domain models, service/repository interfaces.
- Persisted settings: Modbus IP/port, polling interval, backup export path, Bento layout.
- SQLite initialization, schema versioning/migrations, `TankLogRepository` for the six required fields.
- Modbus TCP client: connect/disconnect, batch reads, atomic FC16 `FLOAT32` writes, polling, validation, failure/timeout detection.
- `xUnit` coverage for SQLite and Modbus conversion/validation.

### Out

- Bento tiles, drag-and-drop, Settings dialog, trend chart.
- 10-second logging service, backup service, alarm presentation.
- Reqnroll scenarios, CI/CD, release packaging.
- PLC/CODESYS logic and FactoryForge simulation.

## Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Test project | `tests/ScadaHmiWaterTank.Tests` (`net10.0-windows`, xUnit) | Keeps production project clean; Reqnroll scenarios can live here later |
| Settings storage | JSON at `%LocalAppData%\ScadaHmiWaterTank\settings.json` via `System.Text.Json` | No extra dependency; survives restarts |
| Modbus boundary | `IModbusCommunicationService` + pure register converter | Conversion is testable without a PLC; NModbus stays isolated |
| SQLite access | Repository + schema-version table; parameterized SQL | Matches tech-stack constraints |
| UI scope | Shell only; no feature tiles | Phase 1 gate is foundation, not features |

## Context & Constraints

- Runtime: .NET 10 LTS, WPF, nullable enabled, implicit usings.
- MVVM via `CommunityToolkit.Mvvm`; DI via `Microsoft.Extensions.DependencyInjection`.
- Contract defaults: `127.0.0.1:502`, Unit ID `1`, timeout `2000 ms`, poll `250 ms` (allowed `200–500 ms`).
- `FLOAT32` = 2 registers, big-endian MSW first (`ABCD`), scaling `1.0`; writes use FC `16`, count `2`.
- Reads per poll: FC `02` addr `0` count `4`; FC `04` addr `0` count `11`; FC `01` addr `0` count `1`; FC `03` addr `0` count `6` on connect/reconnect.
- Writes: `FillCommand` `40001–40002`, `DrainCommand` `40003–40004`, `AlarmThreshold` `40005–40006`; `MachineCommand` coil `00001`.
- Validation: clamp commands/threshold to `0–100`; never transmit `NaN`/`Infinity`.
- Disconnect: any I/O error, timeout > `2000 ms`, or `PlcHeartbeat` unchanged > `3000 ms`.
- Connect/reconnect: read state before writing; adopt a non-zero threshold, otherwise write `80.0` or the persisted value.
- Log schema fields only: `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`.
- The 10-second logging loop must never block the UI thread (implemented in Phase 2; schema supports it now).

## Dependencies

- `CommunityToolkit.Mvvm`
- `Microsoft.Extensions.DependencyInjection`
- `Microsoft.Data.Sqlite`
- `NModbus`
- `xUnit`
- `Reqnroll` (added now; scenarios in Phase 2)

## Open Questions

None. If `socket` or `ctx7` is unavailable, stop and report instead of skipping the gate.
