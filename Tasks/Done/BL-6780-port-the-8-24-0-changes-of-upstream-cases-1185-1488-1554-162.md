---
id: BL-6780
title: Port the 8.24.0 changes of upstream cases 1185, 1488, 1554, 1627 and 551 into the conformance harness
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamChecksrcRun.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamChecksrcScript.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest1488Script.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1554.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib551.cs, Conformance/UnitProgram/Curl.Conformance.UnitProgram.UnitLibrary/UrlParsing/Unit1627SchemeLookup.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6780 - Port the 8.24.0 changes of upstream cases 1185, 1488, 1554, 1627 and 551 into the conformance harness

## Goal

The harness runs the 8.24.0 versions of upstream checksrc, symbols-in-versions, shared-cache, digest-POST libtest and Curl_get_scheme programs, so test1185, test1488, test1554, test1627 and test551 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. These five cases changed in the harness's own emulations, not in Curl's behaviour as far as measured, so they are one task of independent files:

- test1185 (checksrc): 8.24.0 adds a `%LOGDIR/.checksrc` file with `enable PRINTFZ` and a rule that bans `%zu`/`%zd`/`%zx` masks in printf-family calls (`use of %zd/%zu/%zx is banned (use ...)`), with `/* !checksrc! disable BANNEDFUNC 1 */`. Fails at stdout line 114.
- test1488 (symbols-in-versions): the command is now `test1488.pl SRCDIR/.. SRCDIR/../docs/VERSIONS.md` (the include path argument is gone); `UpstreamTest1488Script` throws ArgumentOutOfRangeException.
- test1554 (shared connection cache): upstream's lib1554 now makes fewer lock calls; the expected output drops the second `-] Mutex lock SHARE` / `[- Mutex unlock SHARE` / `-] Mutex lock CONNECT` / `[- Mutex unlock CONNECT` group. Port 8.24.0's `lib1554.c`; if the extra calls come from Libcurl's share handling, fix that too (upstream: `share: connection pool shutdowns [28]`, `share: use curl_refcount and change checks [408]`).
- test1627 (Curl_get_scheme): 8.24.0 adds the invalid schemes `"pop\x13"` and `"pop\x13s"` to the table, so the program prints `543 invokes` (Curl: 541).
- test551 (proxy Digest POST from a read callback): no longer uses `lib547` as its tool and now needs `md5`; the harness skips it as "libtest program not ported".

## Acceptance criteria

- [x] test1185, test1488, test1554, test1627 and test551 pass.
- [x] Cases 1185, 1488, 1554, 1627 and 551 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Ported all five. 1185: PRINTFZ extended warning (UpstreamChecksrcScanLastChecks, tested in UpstreamChecksrcScanLastChecksTests). 1488: the include argument is gone, so VERSIONS.md is argument 2. 1627: the two `pop\x13` rows, 543 invokes. 1554: `curl_share_cleanup` takes no lock callbacks in 8.24.0 (ManagedShareHandle.Cleanup, Engine tests updated). 551: lib547 is now lib551 (547 and 548 were removed upstream), `Lib551` replaces `Lib547`.
- Measured from each library's own test project only: Curl.Conformance.UnitLibrary, Curl.Conformance.LibTest.UnitLibrary, Curl.Conformance.UnitProgram.UnitLibrary and Curl.Engine.UnitLibrary report 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b55aff02 16423fe2 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. cases 1185, 1488, 1554, 1627 and 551 ported and on the ratchet
