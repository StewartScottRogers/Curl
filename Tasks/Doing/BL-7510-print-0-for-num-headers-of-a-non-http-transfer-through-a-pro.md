---
id: BL-7510
title: Print 0 for num_headers of a non-HTTP transfer through a proxy tunnel
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-27
completed:
---
# BL-7510 — Print 0 for num_headers of a non-HTTP transfer through a proxy tunnel

## Goal

`%{num_headers}` is 0 for a transfer other than HTTP through a proxy tunnel, as with curl 8.24.0.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7458. With `-p -x http://127.0.0.1:P` and a CONNECT reply that has one header, curl 8.24.0
prints 0 for `ftp`, `imap`, `pop3`, `smtp` and `gopher` (two Linux builds; `ftp` and `imap` also with two Windows builds), and Curl 1. For `http` and `https` both are
right, and for a `telnet` transfer ended by `-m` both print 1. `%{size_header}` matches. BL-1609 made the count.

## Acceptance criteria

- [ ] `%{num_headers}` through a tunnel equals curl 8.24.0's for every scheme named above, `telnet` included.
- [ ] A focused unit test pins it.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: b14b87e5 c1c60e77 722cb6df c271975f efc6e1b7.
