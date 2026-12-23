---
id: BL-6996
title: Fix fitness findings EXT-221, EXT-255: Linux output files and dictionaries holding private data stay world-readable
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs, CommandLine/Output/Curl.Output.UnitLibrary/DiagnosticLogWriter.cs, Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/CodeFile.cs, Extended/Features/CompressionDictionary/Curl.Extension.CompressionDictionary.UnitLibrary/DictionaryStore.cs, Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/CodeGenerationTransferHook.cs, Transfer/Core/Curl.Core.UnitLibrary/FileSystem/OwnerOnlyFile.cs, Hosts/Curl/Curl.Console/RunDiagnosticLog.cs, Hosts/Api/Curl.Api/Composition/ClientDiagnosticLog.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6996 — Fix fitness findings EXT-221, EXT-255: Linux output files and dictionaries holding private data stay world-readable

## Goal

Findings EXT-221, EXT-255 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The findings, verbatim:

### EXT-221 (PARTLY FIXED): An existing 0644 output file keeps 0644 when credentials are written to it

- **Severity / confidence:** Low, Confirmed, Linux.
- Repro: `touch h.har; chmod 644 h.har; curl -sS --har h.har -H 'X-Api-Key: S' http://127.0.0.1:P/ -o /dev/null; stat -c %a h.har`.
- Expected: 600, as for a new file. `--oauth2-token-cache` does tighten an existing file.
- Actual: 644. The same happens for `--log-file`, `--csharp` and `--powershell`.
- Source: `UnixCreateMode` applies only when a file is created (`HarTransferHook`, the code-file writer, `DiagnosticLogWriter`).
- Acceptance: `stat` prints 600.

### EXT-255: `--compression-dictionary` stores response bodies world-readable

- **Severity / confidence:** Low, Confirmed, Linux.
- Repro: `curl --compression-dictionary dd URL_WITH_Use-As-Dictionary -o x; stat -c %a dd dd/*`.
- Expected: 700/600, as `--cache-dir` (ADR-1594).
- Actual: 755/644.
- Source: `DictionaryStore.StoreAsync`.
- Acceptance: `stat` prints 700 and 600.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-221's acceptance check holds on the platforms it names.
- [x] EXT-255's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit `fix(security): BL-6996 ...`. Both findings reproduced by reading: `UnixCreateMode` applies only to a file the
open creates, and `DictionaryStore.StoreAsync` set no mode.

- EXT-221 (ADR-1705): `--har`, `--csharp`, `--powershell` and `--log-file` (the console's and `Curl.Api`'s) call
  `Curl.Core`'s `OwnerOnlyFile.RestrictToOwner` on the open handle before writing. It changes regular files only and
  ignores a refused `chmod`. Not the token cache's temp-and-rename, which would replace `/dev/stdout`, a fifo or a link.
- EXT-255 (ADR-1706): the dictionary directory is created `0700` and files written `0600` to a temporary file that
  replaces the old one, as `--cache-dir` does.

Run on real Linux (Docker, `dotnet/sdk:10.0`, uncommitted tree, before the `ClientDiagnosticLog` method split):
existing `0644` and new files give `600`; `dd` `700` and its files `600`; as root `/dev/null` stays `666`; a fifo and
`/dev/stdout` piped still transfer; a `666` file owned by root, written by uid 65534, is written and left `666`.
macOS was not run.

Gates (Windows): Core, Har, CodeGeneration, CompressionDictionary, Console and Api at 100% lines and branches, no
failing member (Api re-measured after the split). `Curl.Extended.Protocol.S3.UnitTests` was left out of the coverage
run: it hangs under the collector (BL-7099). Core's five IDN tests fail on Linux only with no locale set (BL-7100). The full merged measurement on the rebased
tree is left to CI's quality job.
- 2026-12-22: CI run 51168249836 (18a2f634ab): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 7129ec14 cb1a1c89 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51168249836 (18a2f634ab) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
