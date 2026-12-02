# Implementation Plan: Phase 3 — Quality Gates, CI/CD & Standalone Windows Release

Source: `specs/roadmap.md` (Phase 3), `specs/mission.md`, `specs/tech-stack.md`, `AGENTS.md` (Sections 9–10)
Requirements: `specs/2026-12-02-phase-3-release/requirements.md`
Validation: `specs/2026-12-02-phase-3-release/validation.md`
Issue: `#15`

## Overview

Harden the completed SCADA/HMI application through sequential quality review gates, automate build/test/standalone `.exe` delivery with GitHub Actions and GitHub Releases, and complete launch-readiness sign-off within one focused cycle.

## Architecture Decisions

- **Gated sequential review (`AGENTS.md` Section 9):** Run `code-review-and-quality` first, then prompt for explicit user confirmation before each follow-up (`code-simplification`, `performance-optimization`, `security-and-hardening`).
- **Self-contained single-file Windows publish:** Target `win-x64` (`net10.0-windows`, `--self-contained`, single-file with extracted native SQLite binaries) so operators run `ScadaHmiWaterTank.exe` without installing .NET 10.
- **Automated CI/CD on `windows-latest`:** Build and run all `xUnit` + `Reqnroll` tests on pushes/PRs to `main`, and publish the standalone executable to GitHub Releases on SemVer tags (`v*`).
- **Pre-launch Go/No-Go gate (`AGENTS.md` Section 10):** Present the tailored launch-readiness checklist and Go/No-Go recommendation for user approval before cutting any release tag.

## Task List

### Group 1 — Sequential Quality Review Gates

- [x] **1.1 Code review gate (`code-review-and-quality`)**
  - Acceptance: Multi-axis review (correctness, readability, architecture, security, performance) covers the codebase; required findings fixed with zero regressions.
  - Verify: `dotnet build --no-restore`; `dotnet test --no-restore --no-build`.
  - Files: scoped to review findings only
  - Depends: Phase 2 merged to `main`.

- [x] **1.2 Optional follow-up review gates (`AGENTS.md` Section 9)**
  - Acceptance: User confirms each stage (`code-simplification`, `performance-optimization`, `security-and-hardening`) before execution; dependency audit/vulnerability scan clean; no secrets or suppressed checks.
  - Verify: `dotnet build --no-restore`; `dotnet test --no-restore --no-build`; `dotnet list package --vulnerable` / `socket`.
  - Files: scoped to approved improvements
  - Depends: 1.1.

### Checkpoint 1 — Quality Hardened
- [x] All executed review gates signed off and verified.
- [x] Build has zero warnings/errors; all `xUnit` and `Reqnroll` tests pass.

### Group 2 — CI/CD & Standalone Packaging

- [x] **2.1 GitHub Actions CI & Release workflow**
  - Acceptance: Workflows on `windows-latest` restore, build (`Release`), run all `xUnit` + `Reqnroll` tests, publish standalone `win-x64` `.exe` + Inno Setup installer + Authenticode signing, and attach assets to GitHub Releases on `v*` tags (with `SHA256SUMS.txt`).
  - Verify: Workflow YAML verified against official GitHub Actions docs (`ctx7`); CI and RC Release runs pass.
  - Files: `.github/workflows/ci.yml`, `.github/workflows/release.yml`, `build/package.ps1`, `build/sign.ps1`, `installer/ScadaHmiWaterTank.iss`, `ScadaHmiWaterTank.csproj`
  - Depends: Checkpoint 1.

- [x] **2.2 Standalone `.exe` smoke check & operator documentation**
  - Acceptance: Local `dotnet publish` standalone executable runs cleanly outside `bin/Debug`, embeds `Assets/app-icon.ico`, opens Settings, initializes SQLite cleanly, and exits with code `0`; `README.md` documents prerequisites, usage, and release/rollback steps concisely.
  - Verify: `dotnet publish` + launch/exit verification on standalone `.exe`.
  - Files: `README.md`, `docs/release-notes/v1.0.0.md`, `ScadaHmiWaterTank.csproj`
  - Depends: 2.1.

### Checkpoint 2 — Release Artifact Ready
- [x] CI passes on `feature/15-phase-3-release` PR.
- [x] Standalone Windows `.exe` verified locally and ready for release packaging.

### Group 3 — Launch Readiness & Release Gate

- [x] **3.1 Launch-readiness checklist & Go/No-Go gate (`shipping-and-launch`)**
  - Acceptance: Tailored launch checklist completed, rollback/distribution plan documented, and explicit **Go/No-Go recommendation** presented to user before shipping or tagging.
  - Verify: User reviews checklist and approves Go decision.
  - Files: `specs/2026-12-02-phase-3-release/validation.md` (updated check statuses if applicable)
  - Depends: Checkpoint 2.

### Checkpoint 3 — Ready to Ship
- [ ] PR `#15` approved and merged to `main`.
- [ ] Annotated SemVer release tag pushed (upon user Go approval) producing the GitHub Release `.exe`.

## Risks and Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Single-file publish drops `e_sqlite3` native library or WPF resources | High | Enable native extraction / pack URIs and smoke-test published `.exe` outside build output |
| Skipping Section 9/10 user confirmation gates | Medium | Stop and request explicit confirmation before each optional gate and before release |
| CI test failure from Windows UI/font/path assumptions | Medium | Run tests on `windows-latest` with isolated temp paths matching CI environment |

## Open Questions

None.
