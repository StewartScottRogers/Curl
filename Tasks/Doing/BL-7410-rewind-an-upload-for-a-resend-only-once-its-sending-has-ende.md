---
id: BL-7410
title: Rewind an upload for a resend only once its sending has ended, under CURLOPT_KEEP_SENDING_ON_ERROR
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Retry.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7410 — Rewind an upload for a resend only once its sending has ended, under CURLOPT_KEEP_SENDING_ON_ERROR

## Goal

A response that asks for a resend while `CURLOPT_KEEP_SENDING_ON_ERROR` keeps the body going never disturbs the body still being sent, nor the one sent again.

## Context

Read in the code by session lane 3 on 2026-12-26 during BL-7363, not measured. With that libcurl option a 401 or 407 that arrives while an HTTP/1.x upload is held up is read beside the upload (ADR-1928). `RetryOfAsync` then rewinds a stream body at the head, before `FinishSendingBodyAsync` has ended the sending, so the first request may go on from the start of the body and the resend may begin part way. No command-line option sets it.

## Acceptance criteria

- [ ] libcurl 8.24.0 is measured for a 401 answered with Digest during a held-up upload under the option.
- [ ] Curl sends the same bytes in both requests, pinned by a focused unit test that is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: c5b745f7 10c005a2 c271975f.
