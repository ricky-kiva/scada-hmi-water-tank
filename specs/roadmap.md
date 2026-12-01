# Roadmap: Simple Tank Level Monitoring & Control System (WPF)

**Target Timeline:** 1 Day (Lean, 3-Phase Vertical Delivery)  
**Scope:** WPF SCADA/HMI application only (excludes CODESYS PLC & FactoryForge simulation)  
**Source Specs:** [mission.md](./mission.md), [tech-stack.md](./tech-stack.md)

---

## Dependency Graph

```text
Dependencies & Contract (socket + ctx7 + docs/contract/PLC_SCADA_Integration_Contract.md)
   │
   ├──► Core DI, /Common Exceptions, Domain Models & Fluent Theme Shell
   │       │
   │       ├──► SQLite Schema / Migrations / Repository ──► 10s Logging & Backup Services ──► Trend & Settings UI
   │       │
   │       └──► Modbus TCP Client & Control/Monitor Services ──► Bento Box Dashboard Tiles
   │
   └──► xUnit + Reqnroll Verification ──► Review Gates & GitHub Actions Release (.exe)
```

---

## Phase 1: Foundation, Dependencies & Data/Comms Core

**Goal:** Establish the verifiable MVVM + DI skeleton, Fluent theme baseline, SQLite persistence core, and contract-ready Modbus TCP abstraction.

1. **Verify & Install Core Packages (`socket` + `ctx7`):**
   - Inspect and add `CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection`, `Microsoft.Data.Sqlite` (latest), `NModbus` (latest), `xUnit`, and `Reqnroll` (no charting NuGet needed—Tank Level Trend uses custom WPF).
   - Verify WPF Fluent theme configuration for .NET 10 and package APIs via `ctx7`.
2. **Application Skeleton & Contracts:**
   - Configure DI container in `App.xaml.cs`, base Fluent `ResourceDictionary` files, `/Common` custom exceptions, domain models, persisted settings (`ISettingsService` for Modbus IP/port, polling interval, backup export path defaulting to Windows Downloads, and Bento layout), and service/repository interfaces (`IModbusCommunicationService`, `ITankMonitoringService`, `IMachineControlService`, `IAlarmManagementService`, `IDataLoggingService`, `IDatabaseBackupService`, `ITankLogRepository`).
3. **SQLite & Modbus Core (TDD with `xUnit`):**
   - Implement `Microsoft.Data.Sqlite` initialization, schema versioning/migrations, and parameterized `TankLogRepository` (6 required fields).
   - Implement `NModbus` TCP client service + register conversion/validation aligned with `docs/contract/PLC_SCADA_Integration_Contract.md` and configurable IP/port/polling settings (with graceful communication failure handling).

### Checkpoint 1: Foundation Ready
- [ ] `dotnet build` succeeds with zero warnings/errors on new code
- [ ] `dotnet test` passes unit tests for SQLite repository/migrations and Modbus data conversion/error handling
- [ ] Main window launches with DI and Fluent styling applied

---

## Phase 2: End-to-End Dashboard Vertical Slices & BDD Verification

**Goal:** Deliver every functional HMI feature in lean vertical slices (Service → ViewModel → Fluent Bento Box View) and verify behavior with `xUnit` and `Reqnroll`.

1. **Slice A — Header, Settings Dialog & Bento Box Grid Shell:**
   - Implement application header (title left, Settings cog top-right opening floating extensible Settings dialog for Modbus TCP IP/port, polling interval, and database backup export location).
   - Implement grid-based Bento Box dashboard supporting 1:1 and horizontal rectangular tiles, drag-and-drop reordering, and session-persisted layout.
2. **Slice B — Monitoring & Operator Control Tiles:**
   - **Machine Start/Stop (1:1):** Start/Stop command with green running feedback and clear running/stopped state.
   - **Tank Level (1:1):** Dynamic water-level tank illustration + `0–100%` readout.
   - **Filling & Draining Control:** `0–100` sliders with immediate `OFF` (`0`) buttons.
   - **Alarm Threshold Configuration:** `0–100%` slider (default `80%`) synced to PLC.
3. **Slice C — Alarming, 10s Logging, Trend & Database Backup:**
   - **Alarm Status (1:1):** Beacon illustration with red active/inactive distinction for **Tank Fault** and **High-Level** alarms.
   - **Data Logging & Trend (Horizontal):** Non-blocking 10-second `DataLoggingService` writing to SQLite; custom WPF **Tank Level Trend** displaying timestamps, percentages, and historical + live data.
   - **Database Backup:** Consistent SQLite backup export from Settings to a user-configurable export location (defaulting to the Windows Downloads folder), with success/error feedback.
4. **BDD & Service Verification:**
   - Write and pass `Reqnroll` Given–When–Then scenarios for all 10 prioritized behaviors (start/stop, fill/drain sliders & OFF, threshold config, high-level alarm, tank fault, live tank level, 10s historical logging, PLC comms failure, database backup) plus `xUnit` tests for ViewModels/services/settings.

### Checkpoint 2: Feature Complete & Verified
- [ ] All `xUnit` unit tests and `Reqnroll` BDD scenarios pass via `dotnet test`
- [ ] All Bento Box tiles render cleanly, reorder via drag-and-drop, and persist arrangement across restarts
- [ ] 10s SQLite logging runs without UI lag and backup produces a consistent file in the configured export folder (default: Downloads)

---

## Phase 3: Quality Gates, CI/CD & Standalone Windows Release

**Goal:** Complete gated quality reviews and automate standalone Windows executable delivery.

1. **Sequential Quality Review Gates (per `AGENTS.md` Section 9):**
   - Run `code-review-and-quality`; obtain user confirmation before each optional follow-up (`code-simplification`, `performance-optimization`, `security-and-hardening`).
2. **CI/CD & Standalone Packaging:**
   - Add GitHub Actions workflow to build, run `xUnit` + `Reqnroll` tests, publish a standalone Windows executable (`dotnet publish`), and attach to GitHub Releases.
3. **Launch Readiness:**
   - Execute `shipping-and-launch` checklist and present Go/No-Go recommendation to the user.

### Checkpoint 3: Ready to Ship
- [ ] Review gates completed and approved
- [ ] GitHub Actions CI passes and produces a tested standalone Windows `.exe`
- [ ] Launch-readiness Go/No-Go reviewed by user

---

## Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Contract drift between the PLC repository and `docs/contract/PLC_SCADA_Integration_Contract.md` | High | Treat the versioned contract as the single source of truth; isolate register mapping behind `IModbusCommunicationService` and contract DTOs, and update contract + tests together on any revision. |
| Drag-and-drop Bento Box with mixed tile sizes adds UI complexity | Medium | Keep grid layout simple and deterministic (fixed column grid with span metadata + persisted tile order index) rather than building an overengineered freeform canvas. |
| Concurrent SQLite backup during 10s logging causes lock/corruption | Medium | Use SQLite's online backup API (`SqliteConnection.BackupDatabase`) or synchronized transaction/connection handling in `DatabaseBackupService` and test under active logging. |
| 1-day schedule pressure | High | Slice vertically, keep custom WPF charting and UI simple, and align abstractions strictly to the core services. |
