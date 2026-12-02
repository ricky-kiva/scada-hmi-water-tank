# Requirements: Phase 3 — Quality Gates, CI/CD & Standalone Windows Release

**Status:** Draft — awaiting review
**Source:** `specs/roadmap.md` Phase 3; `specs/mission.md`; `specs/tech-stack.md`; `AGENTS.md` Sections 9–10
**Contract:** `docs/contract/PLC_SCADA_Integration_Contract.md` (V1.0)

## Objective

Verify production quality across the completed WPF SCADA/HMI application via gated reviews, automate CI testing and standalone Windows executable releases with GitHub Actions, and complete pre-launch Go/No-Go readiness.

## Scope

### In

- Sequential quality review gates (`code-review-and-quality`, plus user-gated `code-simplification`, `performance-optimization`, and `security-and-hardening`).
- Dependency security inspection (`dotnet list package --vulnerable` / `socket`) and secret hygiene verification.
- GitHub Actions workflow (`windows-latest`) running restore, build, `xUnit` + `Reqnroll` tests, standalone `win-x64` `dotnet publish`, and GitHub Release attachment on `v*` tags.
- Standalone `.exe` publish validation (`Assets/app-icon.ico`, WPF Fluent styling, `Microsoft.Data.Sqlite` native binaries, clean exit).
- Concise `README.md` covering build, test, configuration, and standalone execution.
- `shipping-and-launch` readiness checklist and Go/No-Go recommendation (`AGENTS.md` Section 10).

### Out

- New dashboard tiles, UI redesigns, or Settings feature additions.
- PLC/CODESYS logic, FactoryForge simulation, or `PLC_SCADA_Integration_Contract.md` changes.
- Windows installer (`MSI`/`MSIX`), code-signing certificates, or auto-update services.
- New runtime NuGet packages.

## Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Standalone runtime | `win-x64` self-contained single-file (`net10.0-windows`) | Runs on Windows without separate .NET 10 Desktop Runtime installation |
| CI runner | `windows-latest` | WPF (`UseWPF=true`) requires Windows SDK/desktop build and test execution |
| Release trigger | Annotated SemVer tags (`v*`) after Go approval | Keeps PR CI fast while gating public GitHub Releases on human sign-off |
| Review execution | Sequential Section 9 gates with user confirmation prompts | Prevents unapproved churn while ensuring full quality coverage |

## Context & Constraints

- **Gate rules (`AGENTS.md`):** Never auto-run `code-simplification`, `performance-optimization`, or `security-and-hardening` without user confirmation unless explicitly overridden; never launch/tag a release before user review of the Go/No-Go checklist.
- **Verification discipline:** Read official workflow/CLI docs via `ctx7` before authoring GitHub Actions YAML or publish flags.
- **Repository boundary:** WPF SCADA/HMI desktop client only; no secrets, credentials, or `.env` files committed; no disabled checks or skipped tests.
- **Clean packaging:** Published standalone `.exe` must launch cleanly into a working dashboard when no PLC is present and handle SQLite initialization/backup normally.

## Dependencies

- Phase 1 and Phase 2 merged cleanly on `main` (`376fa7e`, 237 passing `xUnit` + `Reqnroll` tests).
- Existing `.csproj`, `Assets/app-icon.ico`, and GitHub repository (`ricky-kiva/scada-hmi-water-tank`) with GitHub Actions / Releases enabled.

## Open Questions

None.
