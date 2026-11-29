---
id: BL-6121
title: --libcurl on Linux and macOS omits CURLOPT_CRLFILE and CURLOPT_PROXY_CRLFILE, which curl writes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs, Curl.Cli.UnitTests/LibcurlSourceCodeProxyTlsAndAuthenticationTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6121 — --libcurl on Linux and macOS omits CURLOPT_CRLFILE and CURLOPT_PROXY_CRLFILE, which curl writes

## Goal

Off Windows, `--libcurl` writes the `CURLOPT_CRLFILE` and `CURLOPT_PROXY_CRLFILE` lines curl's OpenSSL build writes for `--crlfile` and `--proxy-crlfile`.

## Context

Found during BL-6104. curl 8.18.0 (OpenSSL 3.5.5, WSL Ubuntu, 2026-11-28),
`curl -s --crlfile bl6104.crl -x https://127.0.0.1:1 --libcurl - http://x/`, writes
`curl_easy_setopt(hnd, CURLOPT_CRLFILE, "bl6104.crl");` and then
`curl_easy_setopt(hnd, CURLOPT_PROXY_CRLFILE, "bl6104.crl");`. No file in `Curl.Cli.UnitLibrary`
names either option, and `LibcurlSourceCodeProxyTlsAndAuthenticationTests` pins no line for
`--crlfile` on any platform. The Windows (Schannel) build writes none, as those tests pin: check
that with real curl before changing them. Measure the lines' order among the others, and what
`--proxy-crlfile` alone writes, before pinning output.

## Acceptance criteria

- [x] Off Windows, `--libcurl` writes both lines for `--crlfile`, and the measured lines for `--proxy-crlfile`, in curl's order.
- [x] On Windows the `--libcurl` output for these options is unchanged and matches real curl.
- [x] Unit tests in `Curl.Cli.UnitTests` pin each platform's output.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-28 with `--libcurl -` and `-q -s`, curl 8.18.0 (OpenSSL 3.5.5, WSL Ubuntu), URLs on
  `127.0.0.1:1`: `--crlfile c.crl` writes `CURLOPT_CRLFILE "c.crl"` then `CURLOPT_PROXY_CRLFILE "c.crl"`
  (http, https, with or without a proxy); `--proxy-crlfile p.crl` alone writes only
  `CURLOPT_PROXY_CRLFILE "p.crl"`, with or without `-x`; both options write `c.crl` then `p.crl`, on ftp
  too. The lines come after `CAINFO`, `PROXY_CAINFO`, `CAPATH`, `PROXY_CAPATH` and before
  `PINNEDPUBLICKEY`.
- Windows, same day: curl 8.23.0 (System32, Schannel) and curl 8.21.0 (mingw, Schannel) write neither
  line for `--crlfile`, `--proxy-crlfile` or both. Unchanged in Curl.
- Added `LibcurlSourceCode.Generate(transfers, isWindows)`, as `CommandLineParser.Parse` has, so both
  platforms' output is tested on every platform. The Schannel-pinning tests now pass `isWindows: true`;
  without that their two `crlfile` rows would fail on Linux and macOS. No ADR: this only matches the
  platform's curl.
- Filed BL-6137: the OpenSSL build also writes `CAPATH` and `PROXY_CAPATH`, which Curl omits.
- `Measure-CodeQuality.ps1 -Library Curl.Cli.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 20a73f53 84a342d7 1407ea31 3d836d5e.
- 2026-11-28: Doing -> Done. --libcurl writes CURLOPT_CRLFILE and CURLOPT_PROXY_CRLFILE off Windows
