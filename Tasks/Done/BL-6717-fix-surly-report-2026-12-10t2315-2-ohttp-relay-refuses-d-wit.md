---
id: BL-6717
title: Fix Surly report 2026-12-10T2315 #2: --ohttp-relay refuses -d with "cannot send a form (-F)" although ADR-1157 carries the -d body
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6717 — Fix Surly report 2026-12-10T2315 #2: --ohttp-relay refuses -d with "cannot send a form (-F)" although ADR-1157 carries the -d body

## Goal

`--ohttp-relay` accepts `-d` (and `--data-*`): the encapsulated request carries the body with `application/x-www-form-urlencoded` where no header gives a Content-Type, as ADR-1157 says. Only `-F` is refused.

## Context

Reported by the Surly book: Z:\repos\Surly\Documentation\Bug-Reports\2026-12-10T2315-Curl-bug-report.md (Surly commit 6cea0004), against Curl v0.4.0-preview.17 (Windows, Schannel). Surly-reported fixes get the next numbered preview tag once they reach a green master (CLAUDE.md, Git and GitHub). This is an extension: test it against its specification and ADR, not against curl.

Repro: `curl -sS -d name=ann --ohttp-relay http://127.0.0.1:9/relay --ohttp-keys not-keys.txt http://surl.test/`: observed `curl: (2) --ohttp-relay cannot send a form (-F)`. Expected: gets past the option check like the body-less command (which fails later with exit 8 on the bad key file).

## Acceptance criteria

- [x] The repro with `-d name=ann` no longer exits 2; with valid keys the encapsulated request is a POST with body `name=ann` and the form Content-Type.
- [x] `-F` with `--ohttp-relay` is still refused with exit 2 and the same message.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour; platform-neutral.
- [x] `Curl.Conformance.Extended.UnitTests` passes, and changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: `InnerRequest` refused every `Http.Body`, but `-d` also sets `Http.Body` (a BytesBody) beside `PostData`; only `-F` has a Body with no `PostData`. The refusal now needs `Body is not null && PostData is null`. No ADR: this restores ADR-1157 as written. Test: `ExecuteAsync_DataBodyBesideThePostFieldsBody_...`; the existing -F case still pins exit 2.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 4dca19d8 32bbcf9e c71ddfbb 13ce3af2 efc6e1b7.
- 2026-12-10: Doing -> Done. InnerRequest refuses a form only when Http.Body is set without PostData; -d is carried, -F still exit 2.
