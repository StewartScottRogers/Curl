---
id: BL-6192
title: Under --no-clobber put the number before the extension and try up to .9999, as curl 8.23.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Curl.Console/DeferredOutputFileStream.cs, Curl.Console/NoClobberFileName.cs, Curl.Console.UnitTests/NoClobberFileNameTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6192 — Under --no-clobber put the number before the extension and try up to .9999, as curl 8.23.0 does

## Goal

`--no-clobber` names a file that already exists the way curl 8.23.0 does: the number goes before the
last extension, and it tries up to 9999.

## Context

ADR-1528 step 3.3. curl 8.23.0 RELEASE-NOTES: "tool_cb_wrt: inject the no-clobber number
before the extension" and "tool_cb_wrt: try up to .9999 when no-clobbering". Upstream's code
is `src/tool_cb_wrt.c` at `curl-8_23_0`.

Measured on 2026-12-02 with the 8.23.0 Schannel reference, `curl -s --no-clobber -o <name>
file:///.../src.bin`, run repeatedly into one folder:

| `-o` name | 1st | 2nd | 3rd |
| --- | --- | --- | --- |
| `a.txt` | `a.txt` | `a-1.txt` | `a-2.txt` |
| `x.tar.gz` | `x.tar.gz` | `x.tar-1.gz` | |
| `noext` | `noext` | `noext.1` | |
| `.hidden` | `.hidden` | `.hidden.1` | |

So the new form is `-N` inserted before the last extension. A name without an extension, or one
whose only dot is the leading one, keeps the old `.N` suffix. Before 8.23.0 every name got `.N`
and stopped at 100.

Read `tool_cb_wrt.c` for the exact rule:

- how a dot in a directory part is treated
- what curl does when every number up to 9999 is taken (exit code and message)

Measure what can be measured before pinning it. The naming goes in one new file,
`Curl.Console/NoClobberFileName.cs`, called from where the output file is opened today
(`CurlCommandRunner.OutputFileTransfer.cs`, `DeferredOutputFileStream.cs`).

## Acceptance criteria

- [x] `NoClobberFileNameTests` pins every row of the table in Context: `a-1.txt`, `a-2.txt`, `x.tar-1.gz`, `noext.1`, `.hidden.1`.
- [x] A test pins that the 9999th attempt is tried, and pins what follows when every number up to 9999 is taken, as `tool_cb_wrt.c` at `curl-8_23_0` does.
- [x] A dot in a directory part (`dir.d/f`) does not count as the file's extension.
- [x] `--ai-help`'s `--no-clobber` entry describes the 8.23.0 naming.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided in ADR-1529. touches widened (nothing else in Doing names them): Curl.Console.UnitTests/CurlCommandRunnerNoClobberTests.cs and Cgr051RawByteOutputTextTests.cs (old .N and .99 pins), Curl.Cli.UnitLibrary/CurlAiHelpText.cs (the --ai-help line; CurlManual.txt is pinned by hash to 8.21.0 so left alone), Curl.Conformance.UnitTests/PassingUpstreamCases.txt (case 1683 pins the old 100 limit, taken off the ratchet). Exhaustion at 9999 not measured against real curl (needs 9999 files): kept 8.21.0 behaviour (exit 23). Code and tests are committed with the task.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 55ac4b32 1fc27114 89780c80 29f3d2c5 21efa0b3.
- 2026-12-02: Done. Built clean; Console, Cli and Conformance fast tests green; Measure-CodeQuality for Curl.Console and Curl.Cli.UnitLibrary: 0 failing members.
- 2026-12-02: Doing -> Done. Number before the extension, up to 9999 (ADR-1529)
