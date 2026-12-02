# Validation: Phase 3 — Quality Gates, CI/CD & Standalone Windows Release

Phase 3 is mergeable and ready to ship only when every gate below passes.

## Quality Review Gates (`AGENTS.md` Section 9)

- [ ] `code-review-and-quality` completed and all required findings resolved.
- [ ] User explicitly confirmed or declined each follow-up gate (`code-simplification`, `performance-optimization`, `security-and-hardening`).
- [ ] Any approved simplification, performance, or security improvements implemented and tested without regressions.
- [ ] Package vulnerability check (`dotnet list package --vulnerable` / `socket`) shows zero unmitigated high/critical findings.
- [ ] Zero secrets, credentials, or unintended build artifacts in git diff or history.

## Build, Tests & Standalone Executable

- [ ] `dotnet build --no-restore` completes with `0 Warning(s)` and `0 Error(s)`.
- [ ] `dotnet test --no-restore --no-build` passes 100% of `xUnit` unit tests and `Reqnroll` BDD scenarios with zero skipped/disabled tests.
- [ ] `dotnet publish ScadaHmiWaterTank.csproj -c Release -r win-x64 --self-contained true` produces a standalone `ScadaHmiWaterTank.exe`.
- [ ] Standalone `ScadaHmiWaterTank.exe` copied to an isolated temp folder launches cleanly, displays the embedded icon, opens `SettingsDialog`, initializes SQLite without error, and exits cleanly (`ExitCode == 0`).

## CI/CD & Documentation

- [ ] `.github/workflows/ci-release.yml` runs on `windows-latest` and succeeds on the PR (`restore`, `build`, `test`, standalone `publish` artifact verification).
- [ ] Release job attaches the packaged standalone Windows `.exe` (and SHA-256 checksum) on `v*` tag push.
- [ ] `README.md` concisely documents build, test, standalone launch, and PLC integration boundary.

## Launch Readiness (`AGENTS.md` Section 10)

- [ ] Tailored `shipping-and-launch` checklist prepared and presented to the user.
- [ ] Rollback procedure defined (delete/yank release tag and re-publish previous stable version).
- [ ] Clear **Go/No-Go recommendation** reviewed and approved by the user before tagging/releasing.

## Scope Guard

- [ ] No new HMI features or contract deviations added.
- [ ] No PLC/CODESYS or FactoryForge simulation code added.
- [ ] No new runtime NuGet dependencies introduced.

## Merge & Release Procedure

- [ ] PR links Issue `#15` and summarizes Phase 3 deliverables and verification results.
- [ ] Human reviews and approves PR and Go/No-Go recommendation.
- [ ] Branch `feature/15-phase-3-release` merged to `main` and deleted.
- [ ] Issue `#15` closed after merge; annotated release tag (e.g., `v1.0.0`) pushed after explicit Go approval.
