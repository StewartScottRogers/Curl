---
id: BL-6193
title: Rename CURL_GLOBAL_WIN32 to CURL_GLOBAL_WINSOCK in Libcurl, as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Libcurl/Global/CurlGlobalFlags.cs, Libcurl.UnitTests/Global]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6193 — Rename CURL_GLOBAL_WIN32 to CURL_GLOBAL_WINSOCK in Libcurl, as curl 8.23.0 does

## Goal

Libcurl names the flag with value 2 `CURL_GLOBAL_WINSOCK`, as curl 8.23.0's `curl.h` does, and keeps
the old name exactly as the header keeps it.

## Context

ADR-1528 step 3.3. curl 8.23.0 RELEASE-NOTES: "lib: CURL_GLOBAL_WIN32 -> CURL_GLOBAL_WINSOCK".
Today the flag is `Libcurl/Global/CurlGlobalFlags.cs` line 18:
`CURL_GLOBAL_WIN32 (2): initialise the Win32 socket library`.

Read `include/curl/curl.h` at `curl-8_23_0` before changing anything:

- If it keeps `CURL_GLOBAL_WIN32` as a deprecated alias of `CURL_GLOBAL_WINSOCK`, keep both
  names here, the old one marked `[Obsolete]` with the header's wording.
- If it drops the old name, drop it.

Callers inside the solution use the new name either way.

## Acceptance criteria

- [x] `CurlGlobalFlags` has `CURL_GLOBAL_WINSOCK` = 2, documented in the header's own words.
- [x] `CURL_GLOBAL_WIN32` is kept or removed exactly as `curl.h` at `curl-8_23_0` does, and this task's Notes quote the header line.
- [x] A test in `Libcurl.UnitTests/Global` pins the value and, if kept, that the alias equals it.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Header at curl-8_23_0: `#define CURL_GLOBAL_WIN32 CURL_GLOBAL_WINSOCK /* for compatibility */`, so both names are kept: `Winsock` = 2, `Win32` = `Winsock` marked `[Obsolete]`. Enum has no methods, so no quality run was needed.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 31f2d7ca fb14a229 27863ee9 21efa0b3.
- 2026-12-02: Doing -> Done. CURL_GLOBAL_WINSOCK added, WIN32 kept as obsolete alias
