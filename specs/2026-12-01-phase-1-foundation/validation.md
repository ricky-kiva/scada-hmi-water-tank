# Validation: Phase 1 — Foundation, Dependencies & Data/Comms Core

A Phase 1 change is mergeable only when every gate below passes.

## Build & Runtime

- [ ] `dotnet build` succeeds with zero warnings/errors on new code.
- [ ] `dotnet test` passes all Phase 1 tests.
- [ ] `dotnet run` launches the shell with DI and Fluent styling; no startup exception.
- [ ] Closing the app exits cleanly; settings written during the session survive a restart.

## Dependency Gate

- [ ] Every new package was inspected with `socket`; no unresolved high/critical risk.
- [ ] `ctx7` verified WPF Fluent, `CommunityToolkit.Mvvm`, `NModbus`, `Microsoft.Data.Sqlite`, and `Reqnroll` APIs.
- [ ] Package versions are pinned in the project file.
- [ ] No package was added without recorded verification evidence in the PR.

## Contract Conformance

- [ ] Default endpoint `127.0.0.1:502`, Unit ID `1`, timeout `2000 ms`, poll `250 ms`; endpoint and interval are configurable.
- [ ] `FLOAT32` encodes/decodes as big-endian MSW-first (`ABCD`) with scaling `1.0`.
- [ ] Every `FLOAT32` write uses FC `16`, count `2`; no split FC `06` writes.
- [ ] Batch reads match the contract: FC `02` `0/4`, FC `04` `0/11`, FC `01` `0/1`, FC `03` `0/6` on connect/reconnect.
- [ ] Commands and threshold clamp to `0–100`; `NaN` and `Infinity` are never transmitted.
- [ ] Disconnect is detected on I/O error, timeout > `2000 ms`, or heartbeat unchanged > `3000 ms`.
- [ ] Reconnect reads state before writing and syncs the threshold per the contract.
- [ ] SCADA does not duplicate PLC calculations (rate of change, alarm evaluation, machine-state ownership).

## Persistence

- [ ] Database initialization creates a schema-version table and the tank-log table.
- [ ] Tank-log stores exactly `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`.
- [ ] Insert/query tests pass against a temporary database; all SQL is parameterized.
- [ ] Migrations are idempotent; repeated initialization does not corrupt or duplicate schema.
- [ ] Settings JSON persists Modbus IP/port, polling interval, backup path, and Bento layout.

## Scope Guard

- [ ] No Bento tiles, drag-and-drop, Settings dialog, trend chart, 10-second logging service, backup service, or BDD scenarios in this phase.
- [ ] No PLC/CODESYS logic or FactoryForge simulation code.
- [ ] No placeholder implementations presented as complete features.

## Test Matrix

| Area | Coverage | Command |
|---|---|---|
| Settings | Defaults, save/load round trip | `dotnet test --filter "FullyQualifiedName~Settings"` |
| SQLite | Init, schema version, insert/query, idempotent migration | `dotnet test --filter "FullyQualifiedName~TankLogRepository|FullyQualifiedName~DatabaseInitializer"` |
| Modbus conversion | `FLOAT32` `ABCD`, `UINT16`, `BOOL`, clamping, `NaN`/`Infinity` | `dotnet test --filter "FullyQualifiedName~ModbusRegisterConverter"` |
| Modbus client | Batch reads, FC16 writes, polling/cancellation, timeout/heartbeat, reconnect | `dotnet test --filter "FullyQualifiedName~ModbusCommunicationService"` |

## Merge Procedure

- [ ] PR links issue #1 and summarizes the Phase 1 scope.
- [ ] Human review approved.
- [ ] Branch `feature/1-phase-1-foundation` merged and deleted.
- [ ] Issue #1 closed after merge.
