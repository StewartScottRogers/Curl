---
id: BL-7698
title: Keep the connection for reuse after a download is cancelled midway on macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine, Transfer/Networking]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7698 — Keep the connection for reuse after a download is cancelled midway on macOS

## Goal

After a cancelled download, the next request reports the connection behaviour curl would report, on every platform.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe http-cancel-a-download-midway, macOS, Surly CI run 52204266596: after a cancelled download the next request reported no new connection (seen once).

## Acceptance criteria

- [x] The Notes say how a cancelled transfer's connection could be offered to the next request, or what was ruled out.
- [x] A platform-neutral unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

- Read of the code and the recipe (Surly `program.cs`, Curl.Api 1.0.2): the cancelled download's own connection is
  not offered again; only a finished body marks a connection reusable. The connection the next request most likely
  took is the warm-up request's. Inferred, not reproduced on macOS: `SendAsync` returns as the warm-up body starts,
  the program disposes the body at once, and `curl_multi_remove_handle` plus cleanup only cancelled the perform
  without waiting. A warm-up perform still unwinding on a slow thread would then return its connection to the pool
  after `big.bin` had opened a second one, and `hello.txt` would reuse it: `200`, `NumConnects` 0.
- Fix: `ManagedMultiTransfer.RemoveEntry` gives the cancelled perform to the handle and
  `ManagedEasyTransfer.DisposeAsync` waits for it (not from inside that multi handle's transfers). No ADR: it restores
  what libcurl's synchronous calls do. A `Remove` with no cleanup still does not wait.
- Test: `ManagedMultiTransferTests.DisposeAsync_TransferRemovedWhileItsConnectionIsStillClosing_WaitsUntilItIsClosed`
  failed without the fix (`Assert.IsFalse(disposedBeforeClosed)`) and passes with it. It pins that cleanup waits for
  the removed perform; it does not reproduce the reuse itself.
- `MaxConnectionsPerHostReuseTests` cap 10 accepted 8 connections once in the full Engine run, then passed 5 of 5.

Stopped 2027-01-01 at the factory's close. Its work is on master and tagged v1.0.3. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: eea3941d 6991e18e.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
