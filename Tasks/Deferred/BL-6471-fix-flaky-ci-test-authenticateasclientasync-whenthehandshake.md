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
- [x] The test passes 50 times in a row locally (`dotnet test Transfer/Networking/Curl.Networking.UnitTests --filter "FullyQualifiedName~AuthenticateAsClientAsync_WhenTheHandshakeSucceeds_RecordsWhenItBeganAndWhenItCompleted"` in a loop).
- [x] `dotnet build -warnaserror` is clean and the fast tests of the changed projects are green.
## Notes

- 2026-12-05 (lane sess-2): **Cause not found; not reproduced.** What was checked:
  - Not an Integration test: it runs both ends of the handshake over `InMemoryDuplexStream`, with no socket, disk or network, so it belongs in `Curl.Networking.UnitTests`.
  - The CI log (run 47583966391, shard 3, under coverage) shows the handshake PHASE ended after 3 ms with exit 35 and `schannel: failed to receive handshake`. `TlsFailureMessages` uses that text when the client's exception has no `Win32Exception` inside, so the client's own transport most likely saw end-of-stream: the echo server's `AuthenticateAsServerAsync` ended early. The test discarded the server's exception, so the log cannot say why.
  - It occurred once in the 60 most recent failed CI runs on `work/dark-factory`. No other `SslStreamTlsProviderTests` handshake failed in any of them. The same refusal was seen before in BL-2792 and BL-4880, also once each and also without a cause.
  - Not reproduced on this Windows 11 machine:
    - the target test, 50 times in a row;
    - the whole `SslStreamTlsProviderTests` class, 8 times;
    - the whole project, 12 times under `--collect:Code Coverage;Format=cobertura` pinned to 4 cores (like the CI runner), plus 3 more times with a 20,000-handshake stress test running alongside;
    - 30,000 parallel handshakes against the shared echo server and certificate.
  - Ruled out:
    - **Certificate lifetime:** valid from 1 day before to 1 day after the class starts.
    - **Port reuse:** there is no socket.
    - **The chunk queue and `ConnectionStream`'s held writes:** both have a single reader, and held writes are released on the next read.
    - **A second server certificate with client-certificate requests mixed in:** a 20,000-handshake stress test of this showed no intermittent failures. Its only failures were deterministic TLS 1.3-only server cases, which the provider's default protocol range does not reach.
  - **Change made (diagnostic only, not a retry):** when the handshake fails, the test now records the echo server's exception as `ACT refused handshake, server side` (with the existing `ServerFailureAsync`). The next CI occurrence will name the server-side cause. The assertions are unchanged.
  - Criteria 1 and 2 are not ticked: no cause was found, so none was removed.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 78c4e56e 79919027 303b6a9c 397163ad.
- 2026-12-05: Doing -> Blocked. Not reproduced locally (50 single runs, 12 full coverage runs, 30,000 parallel handshakes) and the CI log lacks the server's exception; the test now records it, so the next CI failure names the cause
- 2026-12-05: Blocked -> Deferred. Closed as not reproducible (Stewart, 2026-12-05): 1 failure in 60 failed CI runs, none in 50+12 local runs or 50,000 stress handshakes; the test now logs the server-side exception (9f3bdeec13), so a recurrence files a new task with its cause
