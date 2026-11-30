# Tech Stack & Constraints: ScadaHmiWaterTank

Scope: **WPF SCADA/HMI Desktop Application only** (external CODESYS PLC & FactoryForge simulation are out of scope for this repository).

## Technology Stack

| Layer / Concern | Technology | Notes & Constraints |
|---|---|---|
| **UI Framework** | WPF on .NET 10 LTS (`net10.0-windows`) | `WinExe`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>` |
| **UI Styling** | Windows 11-inspired WPF Fluent Theme | Reference: .NET 9+ WPF Fluent docs; centralize complex styles in `ResourceDictionary`, `Style`, `ControlTemplate`, and `Trigger` |
| **UI Architecture** | MVVM (`CommunityToolkit.Mvvm`) | `DataTemplate` ViewModel-to-View mapping; `ObservableObject` / `[ObservableProperty]` / `[RelayCommand]`; `IMessenger` only when decoupled cross-component events are needed; no business logic in code-behind |
| **Dependency Injection** | `Microsoft.Extensions.DependencyInjection` | Dependency Inversion Principle; services and repositories depend on interfaces |
| **Communication** | Modbus TCP (Client) | Driven strictly by `PLC_SCADA_Integration_Contract.md`; package TBD after `socket` & `ctx7` verification |
| **Database** | SQLite | Local historical persistence; parameterized SQL queries; schema versioning & migrations; consistent online backup; package TBD (e.g., `Microsoft.Data.Sqlite`) after `socket` & `ctx7` verification |
| **Unit Testing** | `xUnit` | Services, business logic, repositories, validation, Modbus data conversion, error handling (with mocked external dependencies) |
| **BDD Testing** | `Reqnroll` | Given–When–Then scenarios for all critical SCADA/HMI workflows |
| **CI/CD & Distribution** | GitHub Actions + GitHub Releases | Automated build/test and standalone Windows `.exe` publishing (e.g., self-contained deployment) |

## Software Architecture

```text
Views (XAML + Fluent ResourceDictionaries + DataTemplates)
   │  bindings / commands only (zero business logic)
   ▼
ViewModels (CommunityToolkit.Mvvm)
   │  depends on service interfaces
   ▼
Service Layer (Interfaces + Implementations)
   ├─ IModbusCommunicationService   (SCADA <-> PLC registers per contract)
   ├─ ITankMonitoringService        (tank level & trend coordination)
   ├─ IMachineControlService        (start/stop, fill/drain, threshold commands)
   ├─ IAlarmManagementService       (fault & high-level alarm presentation)
   ├─ IDataLoggingService           (10-second non-blocking SQLite logging)
   └─ IDatabaseBackupService        (consistent export to Windows Downloads)
   │
   ├──► Repository Layer (SQLite connection management, schema migrations, parameterized SQL)
   └──► /Common (Custom exceptions: ModbusCommunicationException, DatabaseOperationException, DataLoggingException, BackupOperationException)
```

## Technical & Engineering Constraints

1. **Repository Boundary (WPF Only):**
   - Do not implement PLC logic, state machines, or FactoryForge simulation components in this repository.
   - Do not duplicate PLC calculations (rate of change, alarm evaluation, machine state transitions) in WPF; the PLC is the source of truth.
2. **Contract-Driven Integration:**
   - Base all Modbus register addresses, data types, scaling, byte/word order, polling cycles, startup defaults, and disconnect/recovery behavior on `PLC_SCADA_Integration_Contract.md`.
   - Never assume undocumented PLC or FactoryForge behavior.
3. **Dependency & Documentation Gate:**
   - Inspect every new NuGet package with `socket` before installation.
   - Verify framework/library APIs (WPF Fluent theme, `CommunityToolkit.Mvvm`, SQLite, Modbus TCP, `Reqnroll`) via `ctx7` + `source-driven-development` before writing code.
   - Keep third-party dependencies to a reasonable minimum.
4. **UI & Styling Constraints:**
   - Bento Box dashboard must use a consistent grid, support mixed tile aspect ratios (1:1 square and horizontal rectangular), allow drag-and-drop reordering, and persist layout across sessions.
   - Keep styling in Resource Dictionaries rather than scattering inline styles or business logic in Views.
5. **Data & Reliability Constraints:**
   - Fixed 10-second logging interval must never block the WPF UI thread.
   - Historical log table stores only: `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`.
   - Database backups must remain consistent even if periodic logging occurs concurrently, and must export to the Windows default Downloads folder.
   - Use custom exceptions in `/Common`, log errors, and provide clear user-facing error feedback—never silently swallow exceptions.
6. **Simplicity & Quality:**
   - Follow SOLID principles and prefer composition over unnecessary inheritance.
   - Avoid overengineering and speculative abstractions; prioritize a working, testable, maintainable system.
   - Never leave placeholder implementations disguised as completed features.
