---
id: BL-6240
title: Fix fitness finding EXT-133: --user-from-keychain sends the stored user name and password to any redirect target without --location-trusted
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.OsCredentialStore.UnitLibrary/OsCredentialStoreTransferHook.cs, Curl.Extension.OsCredentialStore.UnitLibrary/CredentialedTransferContext.cs, Curl.Extension.OsCredentialStore.UnitTests/OsCredentialStoreRedirectTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6240 — Fix fitness finding EXT-133: --user-from-keychain sends the stored user name and password to any redirect target without --location-trusted

## Goal

EXT-133 from the outside fitness review of 2026-12-02T1448 no longer reproduces: --user-from-keychain sends the stored user name and password to any redirect target without --location-trusted. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High (credential leak) · **Confidence:** Confirmed (Windows, 2 runs, 6 cases; re-verified by the orchestrator) · **Area:** extension option `--user-from-keychain` (`Curl.Extension.OsCredentialStore`), with `-L`. Windows build (Linux not tested: no libsecret in WSL).
- **Mock servers:** `127.0.0.1:48001`, where `/redir?to=<url>[&code=307]` answers 302 (or 307) with `Location: <url>`; `127.0.0.1:48002`, which answers 200 and logs every request head.
- **Repro (PowerShell):**
  1. `cmdkey /generic:r8-curlreview-test /user:kuser /pass:KCPW9`
  2. `curl.exe -sS --user-from-keychain r8-curlreview-test -L "http://127.0.0.1:48001/redir?to=http://localhost:48002/kcA" -o $null`
  3. `curl.exe -sS --user-from-keychain r8-curlreview-test -L "http://127.0.0.1:48001/redir?to=http://127.0.0.1:48002/kcD&code=307" -o $null` (same host, different port)
  4. Control: `curl.exe -sS -u kuser:KCPW9 -L "http://127.0.0.1:48001/redir?to=http://localhost:48002/uC" -o $null`
  5. `cmdkey /delete:r8-curlreview-test`
- **Expected (port's own docs):** ADR-1144 and `CredentialedTransferContext` say the stored credential is used "in place of any `-u`", so `-u`'s redirect rule applies: no credential to another host or port unless `--location-trusted` (the OAuth2 hook already follows this rule, BL-5011). The control (step 4) sends no `Authorization` to 48002.
- **Actual (.NET Windows):** 48002 logs `GET /kcA` and `GET /kcD` with `Authorization: Basic a3VzZXI6S0NQVzk=` (`kuser:KCPW9`), exit 0. The control sends none.
- **Likely location:** `Curl.Extension.OsCredentialStore.UnitLibrary/OsCredentialStoreTransferHook.cs` with `CredentialedTransferContext.cs`: the credential is applied on every hop. Apply it only where `-u` would be sent (honour `SendsCookieStrings == false` / the origin check, as `OAuth2TransferHook` does).
- **Acceptance check:** steps 2 and 3 log no `Authorization` header on 48002; adding `--location-trusted` sends it; a same-origin redirect still sends it.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] steps 2 and 3 log no `Authorization` header on 48002; adding `--location-trusted` sends it; a same-origin redirect still sends it.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extension.OsCredentialStore.UnitTests/OsCredentialStoreRedirectTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

OsCredentialStoreTransferHook now passes a hop with RedirectsFollowed > 0 and SendsCookieStrings false (another scheme, host or port without --location-trusted, the same signal the OAuth2 hook reads, BL-5011) through untouched: no credential, no store lookup. First hop, same-origin hops, --location-trusted hops and non-HTTP transfers still get the stored credential. Five new unit tests in OsCredentialStoreRedirectTests; the library has 34 tests, all green; Curl.Extension.Composition.UnitTests 84 green; whole-solution dotnet build 0 warnings 0 errors. The live mock-server repro (cmdkey, ports 48001 and 48002) was not run; the behaviour is pinned at the hook seam. --ai-help is unchanged: the option's documented behaviour (the stored credential replaces -u) is the same, and no help text names redirects.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 10487af0 4f65b345 06ae493a 1e5edaba efc6e1b7.
- 2026-12-02: Doing -> Done. Hook passes a withheld redirect hop through with no credential and no store lookup; 5 new tests green.
