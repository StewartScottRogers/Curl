---
id: BL-6137
title: --libcurl on Linux and macOS omits CURLOPT_CAPATH and CURLOPT_PROXY_CAPATH, which curl writes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs, Curl.Cli.UnitTests/LibcurlSourceCodeProxyTlsAndAuthenticationTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6137 — --libcurl on Linux and macOS omits CURLOPT_CAPATH and CURLOPT_PROXY_CAPATH, which curl writes

## Goal

Off Windows, `--libcurl` writes the `CURLOPT_CAPATH` and `CURLOPT_PROXY_CAPATH` lines curl's OpenSSL build writes for `--capath` and `--proxy-capath`.

## Context

Found during BL-6121. curl 8.18.0 (OpenSSL 3.5.5, WSL Ubuntu, 2026-11-28), `curl -q -s --capath cad --libcurl - https://127.0.0.1:1/` writes `curl_easy_setopt(hnd, CURLOPT_CAPATH, "cad");` and then `curl_easy_setopt(hnd, CURLOPT_PROXY_CAPATH, "cad");`. With `--proxy-capath pcad` as well, the second line quotes `"pcad"`. Both come after `CURLOPT_PROXY_CAINFO` and before `CURLOPT_CRLFILE`. `--proxy-capath` alone was not measured. `LibcurlSourceCode.Generate(transfers, isWindows)` and `RevocationListLines` (BL-6121) show where platform-only lines go. The Windows (Schannel) build writes none, as `LibcurlSourceCodeProxyTlsAndAuthenticationTests` pins.

## Acceptance criteria

- [x] Off Windows, `--libcurl` writes the measured lines for `--capath` and `--proxy-capath`, alone and together, in curl's order.
- [x] On Windows the `--libcurl` output for these options is unchanged and matches real curl.
- [x] Unit tests in `Curl.Cli.UnitTests` pin each platform's output.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured curl 8.18.0 (OpenSSL 3.5.5, WSL Ubuntu, 2026-11-28) with `-q -s ... --libcurl -`:
  `--capath cad` writes `CURLOPT_CAPATH "cad"` then `CURLOPT_PROXY_CAPATH "cad"`, for https, http and
  ftp, and with `-k`; `--proxy-capath pcad` alone writes only `CURLOPT_PROXY_CAPATH "pcad"` (https,
  http, file, with or without `-x`); both together, in either order, write `cad` then `pcad`. With
  `--cacert`, `--proxy-cacert`, `--crlfile` and `--pinnedpubkey` the order is CAINFO, PROXY_CAINFO,
  CAPATH, PROXY_CAPATH, CRLFILE, PROXY_CRLFILE, PINNEDPUBLICKEY. After `--next` each group writes its
  own. `SSL_CERT_DIR` writes the same two lines, which Curl follows because
  `CaCertificateEnvironment` sets `CaCertificateDirectory`.
- Windows, measured curl 8.23.0 and 8.21.0 (Schannel): no CAPATH line for either option. Unchanged.
- The change is two lines in the OpenSSL-only method, renamed to
  `OpenSslCaDirectoryAndRevocationListLines`. No ADR: it follows measured curl, with no design choice.
  The `/feature` stages ran inline, without subagents, to stay inside the run's cost cap.
- `dotnet build` clean (0 warnings), fast tests green, `Measure-CodeQuality.ps1 -Library
  Curl.Cli.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1c122a14 84a342d7 1407ea31 3d836d5e.
- 2026-11-29: Doing -> Done. --libcurl writes CURLOPT_CAPATH and CURLOPT_PROXY_CAPATH off Windows, as curl's OpenSSL build does
