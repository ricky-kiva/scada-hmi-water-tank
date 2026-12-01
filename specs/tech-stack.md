# Tech Stack & Constraints: ScadaHmiWaterTank

Scope: **WPF SCADA/HMI Desktop Application only** (external CODESYS PLC & FactoryForge simulation are out of scope for this repository).

## Technology Stack

| Layer / Concern | Technology | Notes & Constraints |
|---|---|---|
| **UI Framework** | WPF on .NET 10 LTS (`net10.0-windows`) | `WinExe`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>` |
| **UI Styling** | Windows 11-inspired WPF Fluent Theme | Reference: .NET 9+ WPF Fluent docs; centralize complex styles in `ResourceDictionary`, `Style`, `ControlTemplate`, and `Trigger` |
| **Charting** | Custom WPF | Native WPF rendering (`Canvas`/`Path`/bindings) for Tank Level Trend; no third-party charting NuGet dependency |
| **UI Architecture** | MVVM (`CommunityToolkit.Mvvm`) | `DataTemplate` ViewModel-to-View mapping; `ObservableObject` / `[ObservableProperty]` / `[RelayCommand]`; `IMessenger` only when decoupled cross-component events are needed; no business logic in code-behind |
| **Dependency Injection** | `Microsoft.Extensions.DependencyInjection` | Dependency Inversion Principle; services and repositories depend on interfaces |
| **Communication** | Modbus TCP (`NModbus`, latest) | Driven strictly by `docs/contract/PLC_SCADA_Integration_Contract.md`; IP, port, and polling interval configurable in Settings; verify via `socket` & `ctx7` before install/use |
| **Database** | SQLite (`Microsoft.Data.Sqlite`, latest) | Local historical persistence; parameterized SQL queries; schema versioning & migrations; consistent online backup to configurable folder (default: Windows Downloads); verify via `socket` & `ctx7` before install/use |
| **Unit Testing** | `xUnit` | Services, business logic, repositories, validation, Modbus data conversion, error handling (with mocked external dependencies) |
| **BDD Testing** | `Reqnroll` | Given–When–Then scenarios for all critical SCADA/HMI workflows |
| **CI/CD & Distribution** | GitHub Actions + GitHub Releases | Automated build/test and standalone Windows `.exe` publishing (e.g., self-contained deployment) |

## Software Architecture

```text
Views (XAML + Fluent ResourceDictionaries + DataTemplates + Custom WPF Trend Chart)
   │  bindings / commands only (zero business logic)
   ▼
ViewModels (CommunityToolkit.Mvvm)
   │  depends on service interfaces
   ▼
Service Layer (Interfaces + Implementations)
   ├─ IModbusCommunicationService   (SCADA <-> PLC registers per contract via NModbus)
   ├─ ITankMonitoringService        (tank level & trend coordination)
   ├─ IMachineControlService        (start/stop, fill/drain, threshold commands)
   ├─ IAlarmManagementService       (fault & high-level alarm presentation)
   ├─ IDataLoggingService           (10-second non-blocking SQLite logging)
   ├─ IDatabaseBackupService        (consistent export to configured folder; default: Windows Downloads)
   └─ ISettingsService              (persisted Modbus IP/port, polling interval, backup path, Bento layout)
   │
   ├──► Repository Layer (Microsoft.Data.Sqlite connection management, schema migrations, parameterized SQL)
   └──► /Common (Custom exceptions: ModbusCommunicationException, DatabaseOperationException, DataLoggingException, BackupOperationException)
```

## Technical & Engineering Constraints

1. **Repository Boundary (WPF Only):**
   - Do not implement PLC logic, state machines, or FactoryForge simulation components in this repository.
   - Do not duplicate PLC calculations (rate of change, alarm evaluation, machine state transitions) in WPF; the PLC is the source of truth.
2. **Contract-Driven Integration:**
   - Base all Modbus register addresses, data types, scaling, byte/word order, startup defaults, and disconnect/recovery behavior on `docs/contract/PLC_SCADA_Integration_Contract.md`.
   - Expose Modbus TCP connection target (IP/port) and polling interval as user-configurable settings in the Settings dialog (persisted across sessions).
   - Never assume undocumented PLC or FactoryForge behavior.
3. **Dependency & Documentation Gate:**
   - Inspect every new NuGet package (`CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection`, `NModbus`, `Microsoft.Data.Sqlite`, `xUnit`, `Reqnroll`) with `socket` before installation.
   - Verify framework/library APIs (WPF Fluent theme, `CommunityToolkit.Mvvm`, `NModbus`, `Microsoft.Data.Sqlite`, `Reqnroll`) via `ctx7` + `source-driven-development` before writing code.
   - Keep third-party dependencies to a reasonable minimum (use custom WPF for charting).
4. **UI & Styling Constraints:**
   - Bento Box dashboard must use a consistent grid, support mixed tile aspect ratios (1:1 square and horizontal rectangular), allow drag-and-drop reordering, and persist layout across sessions.
   - Keep styling in Resource Dictionaries rather than scattering inline styles or business logic in Views.
5. **Data & Reliability Constraints:**
   - Fixed 10-second logging interval must never block the WPF UI thread.
   - Historical log table stores only: `Timestamp`, `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`.
   - Database backups must remain consistent even if periodic logging occurs concurrently, defaulting to the Windows Downloads folder while allowing the user to configure the export destination in Settings.
   - Use custom exceptions in `/Common`, log errors, and provide clear user-facing error feedback—never silently swallow exceptions.
6. **Simplicity & Quality:**
   - Follow SOLID principles and prefer composition over unnecessary inheritance.
   - Avoid overengineering and speculative abstractions; prioritize a working, testable, maintainable system.
   - Never leave placeholder implementations disguised as completed features.
