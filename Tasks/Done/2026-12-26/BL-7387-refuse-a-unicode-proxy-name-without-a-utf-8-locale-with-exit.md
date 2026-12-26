---
id: BL-7387
title: Refuse a Unicode proxy name without a UTF-8 locale with exit 3 as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions, Transfer/Core]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7387 — Refuse a Unicode proxy name without a UTF-8 locale with exit 3 as curl does

## Goal

A proxy name typed in Unicode, off Windows without a UTF-8 locale, ends with the exit code and message curl 8.24.0 gives.

## Context

Measured by session lane 2 on 2026-12-25 on Ubuntu (BL-7350), no locale set: for `-x http://bücher.example:18111` and `-x socks5h://bücher.example:18111`, curl 8.18.0 exits 3, `curl: (3) URL using bad/illegal format or missing URL`; Curl exits 2, `curl: (2) curl rejects the URL "http://bücher.example:18111/".` (the URL named is the proxy's). A URL host and `--connect-to` already match. curl 8.24.0 (both Linux container images, table in BL-7350) gives the same exit 3 and message under `LC_ALL=C`. Also under `C.UTF-8`: 8.24.0 names a Unicode proxy in Punycode in its connect failure line (`over proxy xn--bcher-kva.example`), Curl as typed. And on musl (Alpine) with no locale variable set, 8.24.0 treats the locale as UTF-8 and connects (exit 7); Curl reads only the variables and refuses a Unicode URL host with exit 3.

## Acceptance criteria

- [x] Off Windows without a UTF-8 locale, a Unicode `-x` proxy name gives the exit code and message measured from curl 8.24.0, pinned by a unit test.

## Notes

Session lane 2, 2026-12-26. Measured curl 8.24.0 built from its release source in a Debian container (no official Linux build): with no locale set, a Unicode proxy name gives exit 3, `URL using bad/illegal format or missing URL`, for `-x` with every scheme, `--preproxy` and `http_proxy`; `--noproxy '*'` skips it. `ProxySelector` now refuses it, through the new `CurlUrl.LocaleRefusesUnicodeHostName`; the built linux-x64 Curl matched in that container. Test: `ProxySelectorUnicodeProxyNameTests`. Follow-ups BL-7406, BL-7407. No ADR.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: dc392640.
- 2026-12-26: Doing -> Done. CI run 51965601730 passed
