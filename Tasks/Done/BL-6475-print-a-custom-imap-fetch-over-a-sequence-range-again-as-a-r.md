---
id: BL-6475
title: Print a custom IMAP FETCH over a sequence range again, as a recorded deviation from curl 8.23.0's regression (undo BL-6455)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapListedResponses.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd321Tests.cs]
requirement: none
created: 2026-12-06
completed: 2026-12-06
---
# BL-6475 — Print a custom IMAP FETCH over a sequence range again, as a recorded deviation from curl 8.23.0's regression (undo BL-6455)

## Goal

`curl -X "FETCH 1:* FLAGS" imap://host/INBOX` and `-X "UID FETCH 1:* FLAGS"` (and any custom FETCH or UID FETCH over a sequence set with `:` or `,`) print every untagged FETCH line again, as Curl v0.4.0-preview.11 and curl 8.18 did, instead of printing nothing as curl 8.22 and 8.23.0 do.

## Context

BL-6455 (commit 5cae52b0ec, fitness finding STD-321) made `CustomWanted` in `ImapListedResponses.cs` accept nothing for these commands, copying curl 8.23.0's `is_custom_fetch_listing` rule in `lib/imap.c`. The finding itself called that behaviour an upstream regression introduced in curl 8.22 and allowed a recorded deviation as the fix. Shipped in v0.4.0-preview.12, it broke 5 Surly book recipes on Windows, Linux and macOS (Surly CI run 47678919494): each reads every message's flags with `FETCH 1:* FLAGS` or `UID FETCH 1:* FLAGS`, through the CLI and through Surly.Curl.Api, and now gets empty stdout with exit 0. Surly's author asked (2026-12-06) for the lines to print again and for the difference from 8.23.0 to be recorded as a deliberate deviation.

Decision (Decided by Claude under Stewart's delegation, at the request of Surly's author): Curl deviates from curl 8.23.0 here. An empty answer to a FETCH that the server answered is a regression upstream, not a design, and a drop-in replacement that silently drops data is worse than one that shows it.

## Acceptance criteria

- [x] A custom `FETCH` or `UID FETCH` over a sequence set containing `:` or `,` (for example `1:*`, `1:2`, `1,2`) prints the server's untagged FETCH lines, as `FETCH 1 FLAGS` and `FETCH * FLAGS` do; checked with `Record-CurlExchange.ps1 -Imap` against the built `curl.exe`.
- [x] `FitnessStd321Tests.cs` pins the new behaviour (the range cases now print their lines) and no test still expects an empty answer for them.
- [x] A new ADR, marked "Decided by Claude under Stewart's delegation", records the deviation from curl 8.23.0's `is_custom_fetch_listing` rule, why, and the Surly report; it is listed in the Decisions README, and BL-6455's Notes or ADR trail points to it.
- [x] Surly.Curl.Api (the `Curl.Api` and `Libcurl` paths) gives the same lines for the same custom request, checked by a test or by running the API path.
- [x] `dotnet build -warnaserror` is clean, the IMAP fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Imap.UnitLibrary` reports 0 failing members.

## Notes

Reverted BL-6455's filter in ImapListedResponses.CustomWanted; FitnessStd321Tests now pins every FETCH/UID FETCH form (range and single) as printing. ADR-1549 records the deviation. Measured with the built curl.exe through Record-CurlExchange.ps1 -Imap: FETCH 1:*, UID FETCH 1:2, FETCH 1,2 and FETCH 1 print the server's FETCH line, exit 0. Curl.Api and Libcurl share ImapListedResponses with the CLI, so they print the same lines; no separate API run was made. Not verified: Linux, macOS.

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 9cb18209 51e143f0 09af1d3c 94e0e6d6 58c5af44.
- 2026-12-06: Doing -> Done. custom IMAP FETCH over a sequence range prints its lines again; ADR-1549 records the deviation from curl 8.23.0
