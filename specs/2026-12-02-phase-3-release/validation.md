# Validation: Phase 3 — Quality Gates, CI/CD & Standalone Windows Release

Phase 3 is mergeable and ready to ship only when every gate below passes.

## Quality Review Gates (`AGENTS.md` Section 9)

- [x] `code-review-and-quality` completed and required findings resolved (Group 1 PR `#18`, Modbus/UI fix PR `#20`, Group 2 PR `#22`).
- [x] User authorized sequential execution of follow-up gates (`code-simplification`, `performance-optimization`, `security-and-hardening`) for Phase 3 Task Groups 1–2.
- [x] Approved simplification, performance, and security improvements implemented and verified without regressions.
- [x] Package vulnerability scan (`dotnet list package --vulnerable --include-transitive`) reports zero vulnerable packages for `ScadaHmiWaterTank` and `ScadaHmiWaterTank.Tests`.
- [x] Zero secrets, credentials, `.env`/certificate files, or unintended build artifacts in tracked repository files.

## Build, Tests & Standalone Executable

- [x] `dotnet build ScadaHmiWaterTank.slnx -c Release --no-restore -warnaserror` completes with `0 Warning(s)` and `0 Error(s)`.
- [x] `dotnet test tests/ScadaHmiWaterTank.Tests/ScadaHmiWaterTank.Tests.csproj -c Release --no-build --no-restore` passes 100% (`244`: `234` xUnit + `10` Reqnroll BDD) with `0` failed and `0` skipped.
- [x] `dotnet publish ScadaHmiWaterTank.csproj -c Release -r win-x64 --self-contained true` and `./build/package.ps1` produce standalone single-file `ScadaHmiWaterTank.exe`, portable ZIP, and per-user Inno Setup installer.
- [x] Standalone `ScadaHmiWaterTank.exe` copied to isolated `%TEMP%` folder launches cleanly (`ProductVersion=1.0.0`, embedded `32x32` icon), opens `Settings`, initializes SQLite DB, and exits with code `0`.

## CI/CD & Documentation

- [x] `.github/workflows/ci.yml` runs on `windows-latest` and succeeds on PR `#22` (`46923607501`) and PR `#16` (`46927291357`).
- [x] `.github/workflows/release.yml` verified end-to-end via prerelease `v1.0.0-rc.2` (`46923265986`): Inno Setup installer, Authenticode signing (`CN=Rickyslash`, RFC 3161 timestamp), `SHA256SUMS.txt`, and GitHub Release creation (RC release/tag deleted after verification).
- [x] `README.md` and `docs/release-notes/v1.0.0.md` document build, test, standalone launch, PLC boundary, release, and rollback steps.

## Launch Readiness (`AGENTS.md` Section 10 — Windows WPF Desktop Target)

- [x] Tailored `shipping-and-launch` checklist completed for Windows `win-x64` standalone + Inno Setup distribution.
- [x] Rollback procedure documented (`README.md`: yank release/tag, direct operators to prior stable release, patch forward).
- [ ] Clear **Go/No-Go recommendation** reviewed and approved by the user before tagging/releasing.

## Scope Guard

- [x] No unrequested HMI feature additions or contract deviations (`docs/contract/PLC_SCADA_Integration_Contract.md`).
- [x] No PLC/CODESYS or FactoryForge simulation code added.
- [x] No new runtime NuGet dependencies introduced.

## Merge & Release Procedure

- [x] PR `#16` links Issue `#15` and tracks Phase 3 deliverables and CI verification.
- [ ] Human reviews and approves Task Group 3 PR, PR `#16`, and the **Go/No-Go** recommendation.
- [ ] Branch `feature/15-phase-3-release` merged to `main` and deleted.
- [ ] Issue `#15` closed after merge; annotated `v1.0.0` release tag pushed only after explicit Go approval.
