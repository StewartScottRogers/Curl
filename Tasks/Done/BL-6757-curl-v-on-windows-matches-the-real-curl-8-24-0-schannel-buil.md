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
completed: 2026-12-16
---
# BL-6757 — curl -V on Windows matches the real curl 8.24.0 Schannel build line for line

## Goal

On Windows, `curl -V` prints the same lines as the real curl 8.24.0 Schannel build (Git for Windows 2.98.0-rc2's ucrt64 `curl.exe`), except where Curl differs on purpose under an existing ADR.

## Context

BL-6741 changed only the version and Release-Date of the Windows `-V` variant in `CurlVersionText` because no 8.24.0 Windows build was at hand. BL-6746 then measured one: the Git for Windows 2.98.0-rc2 ucrt64 `curl.exe` (PortableGit; BL-6746's Notes name it only as "the Git for Windows 2.98.0-rc2 ucrt64 curl", and BL-6736 and ADR-0957 show the gap office reaching PortableGit curl through `CURL_GAP_REFERENCE_CURL`; look in PortableGit's `ucrt64/bin`). Run `curl -V` and `curl --version` on it (curl 8.24.0) and compare with the Windows variant in `CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs`: the `curl` line, Release-Date, library versions (OpenSSL/Schannel, zlib, brotli, zstd, libidn2, libpsl, libssh2, nghttp2 and so on), the Protocols line and the Features line. Keep what Curl differs in on purpose: NTLM removed by BL-6742, HTTP2/HTTP3 per ADR-0871 and ADR-1282, and any other ADR that already pins a line. First check whether the rc2 build is the Schannel build the gap office uses as reference (ADR-0957, `CURL_GAP_REFERENCE_CURL`; Gap/ is read only here). Where rc2 differs from the Schannel reference (it may be an OpenSSL build), do not copy the difference: record it in Notes and keep the Schannel line. Upstream: https://curl.se/docs/manpage.html (curl 8.24.0).

## Acceptance criteria

- [x] The measured `curl -V` output of the 8.24.0 ucrt64 build is recorded in Notes, with its path and whether it is a Schannel or OpenSSL build.
- [x] Every line of the Windows variant of `CurlVersionText` equals the measured line, or Notes names the line and the ADR (or reason) for each deliberate difference.
- [x] `Curl.Cli.UnitTests` pins the Windows variant's library, Protocols and Features lines in a test that runs on every platform (the variant chosen by argument, not by the host OS).
- [x] The Linux and macOS variants are unchanged.
- [x] `dotnet build CommandLine/Cli/Curl.Cli.UnitLibrary -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` on `Curl.Cli.UnitTests` is green.

## Notes

- BCL survey: no new production code beyond string data; nothing to hand-build.
- Measured 2026-12-16 with `<scratchpad>\pgit\ucrt64\bin\curl.exe` (PortableGit of Git for Windows 2.98.0-rc2; Schannel, mingw, same family as ADR-0018's build; it is a Debug-enabled libcurl and prints a warning). It is the build ADR-1641 decision 6 names as the Windows reference (via `CURL_GAP_REFERENCE_CURL`); the gap office's installed Windows reference until BL-6749 is still System32 curl 8.23.0.
  `curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 Schannel zlib/1.4 brotli/1.2.1 zstd/1.6.0 libidn2/2.3.8 libpsl/0.23.3 libssh2/1.11.1 WinLDAP`; Release-Date 2026-12-09; Protocols as Curl's; Features `alt-svc AsynchDNS brotli Debug HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSPI threadsafe UnixSockets zstd`.
- Old Curl line 1: `curl 8.24.0 (Windows) libcurl/8.24.0 Schannel zlib/1.3.2 WinIDN WinLDAP`. New: the measured line with `WinIDN` for `libidn2/2.3.8`. Release-Date, Protocols and Features already matched except the deliberate differences below.
- Deliberate differences (ADR-1645): WinIDN (ADR-1553, ADR-1570, ADR-1607, ADR-1634); no `Debug` (debug-enabled rc2 build); `HTTP2`, `HTTP3` (ADR-1274, ADR-1282); `Unicode` (ADR-1542). No NTLM: 8.24.0 lists none (ADR-1641).
- Also updated `%{curl_version}` (`FormatLibraryVersion`) and the tests pinning it. Pinned lines are by argument, so run on every platform. No code logic changed, so no quality measurement needed.- Do not widen to other platform variants.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 3a9ca12d 4d83fa1c decb82fc 0c63eff3 4668d647.
- 2026-12-16: Doing -> Done. Windows -V line matches the 8.24.0 Schannel build; ADR-1645
