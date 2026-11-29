---
id: BL-6118
title: Fix fitness finding EXT-130: az/abfs/abfss uploads (-T) rewrite an all-digit or hex account name into a dotted quad, so the upload and the bearer token go to the wrong host, or fail
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/UploadTransferUrl.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6118 — Fix fitness finding EXT-130: az/abfs/abfss uploads (-T) rewrite an all-digit or hex account name into a dotted quad, so the upload and the bearer token go to the wrong host, or fail

## Goal

EXT-130 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: az/abfs/abfss uploads (-T) rewrite an all-digit or hex account name into a dotted quad, so the upload and the bearer token go to the wrong host, or fail. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

This is an extension (Part B: extended protocols and extension options): it is judged against Curl's own documentation (`curl --extended-help`, `Documentation/Protocols.md`, `Documentation/Conformance/Extended/*.md`, the ADRs), never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (security-relevant: the token is sent to the wrong host) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** Azure Storage upload URL, both platforms. Next to the EXT-120 fix (which covered s3 and gs only); brings back EXT-117 on the upload path.
- **Mock server:** an HTTPS server on `127.0.0.1:27010` that logs request heads (any host name is routed to it with `--connect-to "::127.0.0.1:27010"`). `up.txt` is a 3-byte file.
- **Repro:**
  1. `curl -sS -k --oauth2-bearer TOKSECRET --connect-to "::127.0.0.1:27010" -T up.txt "abfss://fs@12345678/x" -o /dev/null`
  2. `curl -sS -k --oauth2-bearer TOKSECRET --connect-to "::127.0.0.1:27010" -T up.txt "az://12345678/ctr/b" -o /dev/null`
  3. Control: the same URLs without `-T`.
- **Expected:** the same account mapping as the GET path, by the port's own rule (`AzureStorageUrlMapping.IsNumericIpv4Spelling`: a spelling whose first octet is 0, such as `12345678`, is an account name): `Host: 12345678.dfs.core.windows.net`, and for az `PUT /ctr/b` with `Host: 12345678.blob.core.windows.net`.
- **Actual (.NET):** step 1 exits 0 and logs `PUT /fs/x?resource=file`, `PATCH …append`, `PATCH …flush`, all with `Host: 0.188.97.78` and `Authorization: Bearer TOKSECRET` (without `--connect-to` the port would connect to 0.188.97.78); `abfs://fs@0x10/x` logs `Host: 0.0.0.16`. Step 2 fails with `curl: (3) An Azure Storage upload needs a blob name in the URL` (the URL is re-read in emulator layout). The GET controls log the account hosts.
- **Likely location:** `Curl.Cli.UnitLibrary/UploadTransferUrl.cs` (`Format` / `AppendHost` / `HostToWrite`): only `s3` and `gs` keep the host as typed (`url.Scheme is not ("s3" or "gs")`, ~line 144); add `az`, `abfs` and `abfss`.
- **Acceptance check:** step 1 logs `Host: 12345678.dfs.core.windows.net` for all three requests; step 2 logs `PUT /ctr/b` with `Host: 12345678.blob.core.windows.net` and exits 0; `abfss://fs@0x7f000001/x -T` still goes to the emulator host 127.0.0.1.

## Acceptance criteria

- [ ] step 1 logs `Host: 12345678.dfs.core.windows.net` for all three requests; step 2 logs `PUT /ctr/b` with `Host: 12345678.blob.core.windows.net` and exits 0; `abfss://fs@0x7f000001/x -T` still goes to the emulator host 127.0.0.1.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 77789b16 69116afe 3d836d5e.
