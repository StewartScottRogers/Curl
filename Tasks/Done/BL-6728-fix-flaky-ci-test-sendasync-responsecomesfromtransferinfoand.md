---
id: BL-6728
title: Fix flaky CI test SendAsync_ResponseComesFromTransferInfoAndTheHeaderCallback on macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api.UnitTests/Messages/CurlClientSendAsyncTests.cs]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6728 — Fix flaky CI test SendAsync_ResponseComesFromTransferInfoAndTheHeaderCallback on macOS

## Goal

`SendAsync_ResponseComesFromTransferInfoAndTheHeaderCallback` passes on every platform without depending on thread timing.

## Context

CI run 48799252521 (commit 18356f9365) failed on macOS only: `Assert.IsTrue(easy.Disposed)` was false. The test asserted the handle disposed right after `SendAsync` returned, but `ResponseBodyStream.PerformAndDisposeAsync` completes the body buffer (line 216) before its `await using` disposes the handle, so `SendAsync` can return first. The product is right (its doc says the handle is disposed once the transfer ends, and `DisposeAsync` waits for that); the test raced it.

## Acceptance criteria

- [x] The test reads the body, awaits `response.Body.DisposeAsync()` (which completes once the handle is disposed), and only then asserts `easy.Disposed`.
- [x] `Curl.Api.UnitTests` builds with `-warnaserror` and the `CurlClientSendAsyncTests` pass (32).

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 65ac4232 4ccebc6c.
- 2026-12-11: Doing -> Done. test-only race fixed; the product disposes the handle after the body ends
