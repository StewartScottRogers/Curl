---
id: BL-7019
title: Fix fitness finding STD-546: `-T` to the root of an `ipfs://` or `ipns://` URL drops the file name
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.Ipfs.cs, Transfer/Core/Curl.Core.UnitLibrary/IpfsGatewayRewriter.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/UploadTransferUrl.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7019 — Fix fitness finding STD-546: `-T` to the root of an `ipfs://` or `ipns://` URL drops the file name

## Goal

Finding STD-546 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-546: `-T` to the root of an `ipfs://` or `ipns://` URL drops the file name

- **Severity / confidence:** Medium, Confirmed. **Platform:** Windows and Linux.
- **Set-up:** any HTTP server on P that logs request lines.
- **Repro:** `curl -sS -m 5 -T '{f,g}.txt' --ipfs-gateway http://127.0.0.1:P ipfs://<CID>/`
- **Expected:** `PUT /ipfs/<CID>/f.txt`, then `PUT /ipfs/<CID>/g.txt`.
- **Actual:** `PUT /ipfs/<CID>` twice, exit 0, so the second file goes to the same URL as the first. `ipfs://<CID>` and `ipns://name/` do the same. A subfolder ending in a slash works.
- **Source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.Ipfs.cs` (`TryRewriteIpfsUrl`), `IpfsGatewayRewriter.cs`, `UploadTransferUrl.cs`. Probably the root slash is lost in the rewrite, or the name is added to the wrong URL.
- **Related, Low:** curl ignores HTTP-only options (`-L`, `--compressed`, `-b`, `-c`, `--http1.0`) on ipfs URLs; the port honours them. This is not in the known-defects file: document it or match it.
- **Acceptance:** the two PUT lines above.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-546's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Done. Cause: the gateway rewrite drops a path of `/`, and the `-T` name was appended after it. curl 8.24.0 appends first (`setup_transfer_upload` before `url_proto_and_rewrite`); measured the same on 8.23.0. `TryRewriteIpfsUrl` now does so. The HTTP-options row is recorded in `Known-Upstream-Curl-Defects.md`. No ADR.

- 2026-12-22 recheck on curl 8.24.0: `-T` with one file and a two-file set to `ipfs://CID/`, `CID`, `ipns://name/`, `CID/sub/`, `CID/sub`, `CID/?x=1`, `CID?x=1` and a gateway with a path (15 cases): requests, exit code, stdout and stderr identical. No change. BL-7006 (STD-533) was rechecked too (set, delete, delete with `-c` on the first group, three groups, three URLs): all identical, `-c` bringing the deleted cookie back in both.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 3737d80f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
