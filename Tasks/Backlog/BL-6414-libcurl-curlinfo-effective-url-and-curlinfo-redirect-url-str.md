---
id: BL-6414
title: Libcurl CURLINFO_EFFECTIVE_URL and CURLINFO_REDIRECT_URL strip URL credentials as curl 8.23.0 does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Libcurl/Libcurl]
requirement: none
created: 2026-12-04
completed:
---
# BL-6414 — Libcurl CURLINFO_EFFECTIVE_URL and CURLINFO_REDIRECT_URL strip URL credentials as curl 8.23.0 does

## Goal

`Libcurl`'s `CURLINFO_EFFECTIVE_URL` and `CURLINFO_REDIRECT_URL` give the same credential handling as libcurl 8.23.0, whichever that is.

## Context

BL-6378 (fitness finding STD-288, `Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`) made the console's `%{url_effective}`, `%{redirect_url}`, `%{urle.user}`, `%{urle.password}` and `%{json}` strip URL credentials, as curl 8.23.0 does (`Curl.Console`, `WriteOutUrlCredentials`, commit ffe7aaee43). It left the `Libcurl` getinfo readers alone, because nobody measured whether 8.23.0 strips the credentials in libcurl's `Curl_getinfo` or only in the tool's write-out.

Start from curl 8.23.0's source: `lib/getinfo.c` (`CURLINFO_EFFECTIVE_URL`, `CURLINFO_REDIRECT_URL`) and `src/tool_writeout.c`. Find where the stripping lives.

- **If libcurl strips:** make `Libcurl` strip too, with a unit test in `Libcurl.UnitTests`.
- **If only the tool strips:** leave `Libcurl` as it is, and record that in this task's Log and in `Hosts/Libcurl/Libcurl/CLAUDE.md` or the getinfo reader's doc comment.

## Acceptance criteria

- [ ] The Log names the 8.23.0 source line that decides where the stripping lives.
- [ ] `Libcurl`'s two getinfo readers match that, with a focused unit test or a doc comment that states it.
- [ ] `dotnet build` is clean and `Libcurl.UnitTests` fast tests pass.

## Notes

## Log

- 2026-12-04: Created.
