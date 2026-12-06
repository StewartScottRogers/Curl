---
id: BL-6471
title: Fix flaky CI test AuthenticateAsClientAsync_WhenTheHandshakeSucceeds_RecordsWhenItBeganAndWhenItCompleted on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6471 — Fix flaky CI test AuthenticateAsClientAsync_WhenTheHandshakeSucceeds_RecordsWhenItBeganAndWhenItCompleted on Windows

## Goal

`Curl.Networking.SslStreamTlsProviderTests.AuthenticateAsClientAsync_WhenTheHandshakeSucceeds_RecordsWhenItBeganAndWhenItCompleted` passes on every CI run, not only most: the cause of its one-off failure is found and removed (in the test or in the code it tests), without weakening what it checks.

## Context

Failed once in CI run 47583966391 (commit `ff9a0fd240`, job `Quality gates shard 3 of 3 (windows-latest)`) on `work/dark-factory`, then passed on the following runs, so it is flaky rather than broken: Assert.AreEqual(CurlExitCode.Ok, result.ExitCode) failed; the handshake ended with "schannel: failed to receive handshake, SSL/TLS connection failed" after 21 ms. The test does a real loopback TLS handshake; a commit with no Networking change (ff9a0fd240 moved only a task file) failed it once, and the next runs passed. Read the failure with `gh run view 47583966391 --log-failed`. Test project: `Transfer/Networking/Curl.Networking.UnitTests`. Inject `TimeProvider` rather than widening a timeout; never `Thread.Sleep`.

## Acceptance criteria

- [ ] The cause of the one-off failure is named in Notes, with the evidence for it.
- [ ] The fix removes that cause; any timeout is not simply raised, and the test's assertions are not weakened.
- [ ] The test passes 50 times in a row locally (`dotnet test Transfer/Networking/Curl.Networking.UnitTests --filter "FullyQualifiedName~AuthenticateAsClientAsync_WhenTheHandshakeSucceeds_RecordsWhenItBeganAndWhenItCompleted"` in a loop).
- [ ] `dotnet build -warnaserror` is clean and the fast tests of the changed projects are green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 78c4e56e 79919027 303b6a9c 397163ad.
