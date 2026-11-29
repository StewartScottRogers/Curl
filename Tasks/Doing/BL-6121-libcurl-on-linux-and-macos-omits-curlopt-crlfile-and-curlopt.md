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
completed:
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

- [ ] Off Windows, `--libcurl` writes both lines for `--crlfile`, and the measured lines for `--proxy-crlfile`, in curl's order.
- [ ] On Windows the `--libcurl` output for these options is unchanged and matches real curl.
- [ ] Unit tests in `Curl.Cli.UnitTests` pin each platform's output.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 20a73f53 84a342d7 1407ea31 3d836d5e.
