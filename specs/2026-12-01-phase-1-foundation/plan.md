# Implementation Plan: Phase 1 — Foundation, Dependencies & Data/Comms Core

Source: `specs/roadmap.md` (Phase 1), `specs/mission.md`, `specs/tech-stack.md`, `docs/contract/PLC_SCADA_Integration_Contract.md`
Requirements: `specs/2026-12-01-phase-1-foundation/requirements.md`
Validation: `specs/2026-12-01-phase-1-foundation/validation.md`

## Overview

Deliver the Phase 1 foundation in four lean groups: dependency gate, application skeleton/contracts, SQLite core, and Modbus core. Each group leaves the solution buildable and testable. UI feature tiles, logging/backup services, BDD, and CI are deferred to Phases 2–3.

## Architecture Decisions

- One WPF project plus a separate xUnit test project; no production code in the test project.
- Interfaces first, implementations behind them; DI composition in `App.xaml.cs`.
- Modbus register conversion is a pure, unit-tested component; `IModbusCommunicationService` owns transport, polling, and failure detection.
- Settings persist as JSON under `%LocalAppData%` using built-in `System.Text.Json`.
- SQLite uses a repository and an explicit schema-version table; all SQL is parameterized.
- No PLC calculations, UI tiles, or placeholder implementations in this phase.

## Task List

### Group 1 — Dependency Gate & Build Baseline

- [ ] **1.1 Verify dependencies and APIs**
  - Acceptance: `socket` reports no unresolved high/critical risk for each new package; `ctx7` confirms WPF Fluent, `CommunityToolkit.Mvvm`, `NModbus`, `Microsoft.Data.Sqlite`, and `Reqnroll` APIs; versions are pinned.
  - Verify: record `socket`/`ctx7` commands and results in the PR; `dotnet restore` succeeds.
  - Files: `ScadaHmiWaterTank.csproj`
  - Depends: none.

- [ ] **1.2 Add packages and test project**
  - Acceptance: all listed packages referenced; `tests/ScadaHmiWaterTank.Tests` added to `ScadaHmiWaterTank.slnx`; baseline `dotnet build` and `dotnet test` pass.
  - Verify: `dotnet build`; `dotnet test`.
  - Files: `ScadaHmiWaterTank.csproj`, `ScadaHmiWaterTank.slnx`, `tests/ScadaHmiWaterTank.Tests/ScadaHmiWaterTank.Tests.csproj`
  - Depends: 1.1.

### Checkpoint 1 — Dependencies

- [ ] Restore/build/test succeed; no package installed without `socket`/`ctx7` evidence.
- [ ] Human reviews the dependency choices before implementation continues.

### Group 2 — Skeleton & Contracts

- [ ] **2.1 DI composition and Fluent shell**
  - Acceptance: `App.xaml.cs` builds the service provider and resolves `MainWindow`; Fluent resource dictionaries are merged; app launches without startup exceptions.
  - Verify: `dotnet run`; visual check of the shell.
  - Files: `App.xaml`, `App.xaml.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`, `Themes/*.xaml`, `Services/ServiceRegistration.cs`
  - Depends: 1.2.

- [ ] **2.2 Domain models and custom exceptions**
  - Acceptance: models cover tank snapshot, machine state, alarms, and settings; `/Common` exceptions cover Modbus, database, logging, and backup failures; solution compiles.
  - Verify: `dotnet build`; unit test for model defaults.
  - Files: `Models/*.cs`, `Common/*.cs`, `tests/.../Models/*.cs`
  - Depends: 1.2.

- [ ] **2.3 Interfaces and settings persistence**
  - Acceptance: all service/repository interfaces from `tech-stack.md` exist; `ISettingsService` loads/saves JSON with documented defaults and survives a restart; no UI dependency.
  - Verify: round-trip unit test; `dotnet build`.
  - Files: `Services/*.cs`, `Models/Settings.cs`, `tests/.../Services/*.cs`
  - Depends: 2.2.

### Checkpoint 2 — Skeleton

- [ ] App launches with DI and Fluent styling.
- [ ] Settings survive an application restart.

### Group 3 — SQLite Persistence Core

- [ ] **3.1 Schema, migrations, and `TankLogRepository` (TDD)**
  - Acceptance: database initialization creates a schema-version table and the tank-log table with exactly the six required fields; insert/query works; migrations are idempotent; all SQL is parameterized.
  - Verify: `dotnet test --filter "FullyQualifiedName~TankLogRepository|FullyQualifiedName~DatabaseInitializer"`; `dotnet build`.
  - Files: `Data/DatabaseInitializer.cs`, `Data/TankLogRepository.cs`, `Data/ITankLogRepository.cs`, `tests/.../Data/*.cs`
  - Depends: 2.2, 2.3.

### Checkpoint 3 — Persistence

- [ ] Repository tests pass against a temporary database.
- [ ] Re-running initialization does not duplicate or corrupt schema.

### Group 4 — Modbus TCP Core

- [ ] **4.1 Register conversion and validation (TDD)**
  - Acceptance: `FLOAT32` encodes/decodes as big-endian MSW-first (`ABCD`) with scaling `1.0`; `UINT16` and `BOOL` conversions are covered; commands/threshold clamp to `0–100`; `NaN`/`Infinity` are rejected.
  - Verify: `dotnet test --filter "FullyQualifiedName~ModbusRegisterConverter"`.
  - Files: `Modbus/ModbusRegisterConverter.cs`, `tests/.../Modbus/ModbusRegisterConverterTests.cs`
  - Depends: 2.2.

- [ ] **4.2 `NModbus` client core (TDD)**
  - Acceptance: connect/disconnect; batch reads match the contract; all `FLOAT32` writes use FC `16` count `2`; polling honors the configured interval and cancellation; failure detection covers I/O error, >`2000 ms` timeout, and heartbeat unchanged >`3000 ms`; reconnect reads state before writing and syncs the threshold; polling never blocks the UI thread.
  - Verify: `dotnet test --filter "FullyQualifiedName~ModbusCommunicationService"`; `dotnet build`.
  - Files: `Modbus/ModbusCommunicationService.cs`, `Modbus/IModbusCommunicationService.cs`, `Modbus/ModbusDtos.cs`, `tests/.../Modbus/*.cs`
  - Depends: 4.1, 2.3.

### Checkpoint 4 — Phase Gate

- [ ] `dotnet build` succeeds with zero warnings/errors on new code.
- [ ] `dotnet test` passes all Phase 1 tests.
- [ ] `dotnet run` launches the shell with DI and Fluent styling.
- [ ] `validation.md` contract, persistence, and scope checks pass.
- [ ] Human reviews and approves the Phase 1 PR.

## Risks and Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| `NModbus` API differs from expectations | Medium | Verify with `ctx7`; isolate behind an interface and fake transport for tests |
| WPF Fluent theme setup on .NET 10 is unclear | Medium | Verify official docs before styling; keep the shell minimal |
| Test project cannot reference the WPF `WinExe` | Low | Target `net10.0-windows` and reference the production project directly |
| One-day schedule pressure | High | Keep this phase to the eight tasks above; defer all Phase 2–3 work |

## Open Questions

None. Escalate only if a dependency fails the `socket` gate or `ctx7` cannot verify an API.
