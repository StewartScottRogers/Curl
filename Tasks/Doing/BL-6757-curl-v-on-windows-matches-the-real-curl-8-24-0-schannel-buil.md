---
id: BL-6757
title: curl -V on Windows matches the real curl 8.24.0 Schannel build line for line
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs, CommandLine/Cli/Curl.Cli.UnitTests/CurlVersionTextTests.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6757 — curl -V on Windows matches the real curl 8.24.0 Schannel build line for line

## Goal

On Windows, `curl -V` prints the same lines as the real curl 8.24.0 Schannel build (Git for Windows 2.98.0-rc2's ucrt64 `curl.exe`), except where Curl differs on purpose under an existing ADR.

## Context

BL-6741 changed only the version and Release-Date of the Windows `-V` variant in `CurlVersionText` because no 8.24.0 Windows build was at hand. BL-6746 then measured one: the Git for Windows 2.98.0-rc2 ucrt64 `curl.exe` (PortableGit; BL-6746's Notes name it only as "the Git for Windows 2.98.0-rc2 ucrt64 curl", and BL-6736 and ADR-0957 show the gap office reaching PortableGit curl through `CURL_GAP_REFERENCE_CURL`; look in PortableGit's `ucrt64/bin`). Run `curl -V` and `curl --version` on it (curl 8.24.0) and compare with the Windows variant in `CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs`: the `curl` line, Release-Date, library versions (OpenSSL/Schannel, zlib, brotli, zstd, libidn2, libpsl, libssh2, nghttp2 and so on), the Protocols line and the Features line. Keep what Curl differs in on purpose: NTLM removed by BL-6742, HTTP2/HTTP3 per ADR-0871 and ADR-1282, and any other ADR that already pins a line. First check whether the rc2 build is the Schannel build the gap office uses as reference (ADR-0957, `CURL_GAP_REFERENCE_CURL`; Gap/ is read only here). Where rc2 differs from the Schannel reference (it may be an OpenSSL build), do not copy the difference: record it in Notes and keep the Schannel line. Upstream: https://curl.se/docs/manpage.html (curl 8.24.0).

## Acceptance criteria

- [ ] The measured `curl -V` output of the 8.24.0 ucrt64 build is recorded in Notes, with its path and whether it is a Schannel or OpenSSL build.
- [ ] Every line of the Windows variant of `CurlVersionText` equals the measured line, or Notes names the line and the ADR (or reason) for each deliberate difference.
- [ ] `Curl.Cli.UnitTests` pins the Windows variant's library, Protocols and Features lines in a test that runs on every platform (the variant chosen by argument, not by the host OS).
- [ ] The Linux and macOS variants are unchanged.
- [ ] `dotnet build CommandLine/Cli/Curl.Cli.UnitLibrary -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` on `Curl.Cli.UnitTests` is green.

## Notes

- BCL survey: no new production code beyond string data; nothing to hand-build.
- Do not widen to other platform variants.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 3a9ca12d 4d83fa1c decb82fc 0c63eff3 4668d647.
