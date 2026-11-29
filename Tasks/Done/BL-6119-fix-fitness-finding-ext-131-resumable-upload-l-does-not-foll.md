---
id: BL-6119
title: Fix fitness finding EXT-131: --resumable-upload -L does not follow a 307 on OPTIONS or on the creation request, so nothing is uploaded and the exit code is 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.ResumableUpload.UnitLibrary/Transfer, Curl.Extension.ResumableUpload.UnitLibrary/CLAUDE.md, Curl.Extension.ResumableUpload.UnitTests/Transfer]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6119 — Fix fitness finding EXT-131: --resumable-upload -L does not follow a 307 on OPTIONS or on the creation request, so nothing is uploaded and the exit code is 0

## Goal

EXT-131 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: --resumable-upload -L does not follow a 307 on OPTIONS or on the creation request, so nothing is uploaded and the exit code is 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

This is an extension (Part B: extended protocols and extension options): it is judged against Curl's own documentation (`curl --extended-help`, `Documentation/Protocols.md`, `Documentation/Conformance/Extended/*.md`, the ADRs), never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent non-upload) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** `--resumable-upload` with redirects, both platforms.
- **Mock server:** HTTP on `127.0.0.1:27020`: `/r307?to=URL` answers `307` to URL; `/tus` is a tus 1.0 endpoint offering `creation`; every request head is logged.
- **Repro:** `curl -sS -L --resumable-upload -T up.txt -o /dev/null -w "%{http_code} %{num_redirects}\n" "http://127.0.0.1:27020/r307?to=http%3A%2F%2F127.0.0.1%3A27020%2Ftus"`, then read the server log.
- **Expected:** ADR-1379 says resumable requests go through curl's transfer "exactly as for any other request", and the same command without `--resumable-upload` follows the 307 (`PUT /r307…`, then `PUT /tus`). So the 307 should be followed to `/tus` and the OPTIONS, POST and PATCH sent there — or, if redirects stay unsupported, the command should fail with a non-zero exit and a message.
- **Actual (.NET):** prints `307 0` and exits 0. The log shows only `OPTIONS /r307?…` and `PUT /r307?…`: the 307 on OPTIONS is taken as "no tus", the port falls back to the IETF draft, and that PUT (`Upload-Draft-Interop-Version: 6`, `Upload-Complete: ?0`, `Content-Length: 0`) also gets 307. No bytes are uploaded.
- **Likely location:** `Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadTransferHook.cs`, `UploadAsync` (`OffersTus(options)` returns false on a 3xx and the hook picks `IetfUploadProtocol`); `Transfer/ResumableUploadFlow.cs`, `UploadAsync` (a non-2xx creation response is returned as the final result).
- **Acceptance check:** the repro logs OPTIONS and POST on `/tus` and PATCH on the upload resource, prints a 2xx with `1` redirect, and exits 0 — or exits non-zero with a message saying the upload was redirected.

## Acceptance criteria

- [x] the repro logs OPTIONS and POST on `/tus` and PATCH on the upload resource, prints a 2xx with `1` redirect, and exits 0 — or exits non-zero with a message saying the upload was redirected.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- ADR-1480: with `-L`, the hook gives a redirected `OPTIONS` or creation to curl's redirect follower
  (`--max-redirs`, `--proto-redir`, credential rules and `%{num_redirects}` come with it). A 303, a redirected
  append or offset retrieval (exit 22) and a redirected creation of an unrewindable upload (exit 65) fail,
  saying the upload was redirected. `OPTIONS` now goes before the upload is read, so
  `-T -` follows a redirected `OPTIONS`. Without `-L` nothing changed.
- Repro run against a PowerShell loopback mock with the built `curl.exe`: `OPTIONS /r307`, `OPTIONS /tus`,
  `POST /tus`, `PATCH /files/1`, output `204 1`, exit 0; the same for a 307 on the creation request.
- `touches` widened to the extension's `Transfer` folders and its `CLAUDE.md`: the redirect has to be carried on
  the exchange (session, exchange, outcome, exception). No other task in Doing named them.
- `Measure-CodeQuality.ps1 -Library Curl.Extension.ResumableUpload.UnitLibrary`: 100% line and branch, no failing
  member.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: cec5ac00 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. --resumable-upload -L now follows a redirected OPTIONS or creation request, and fails saying the upload was redirected where it cannot (ADR-1480).
