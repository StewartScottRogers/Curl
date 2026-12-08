---
id: BL-6542
title: Fix CI quality gates QuicConnection.WaitForReadAsync complexity and QuicStream.HasBeenRead branch coverage
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6542 — Fix CI quality gates QuicConnection.WaitForReadAsync complexity and QuicStream.HasBeenRead branch coverage

## Goal

CI's `Quality gates (windows-latest)` job passes again: no member of `Curl.Quic.UnitLibrary` is outside a gate.

## Context

CI run 47867685947 on `f45fcae18b` (work/dark-factory, 2026-12-07) failed `Quality gates (windows-latest)` with exactly two members:

- `<WaitForReadAsync>d__36<T>.MoveNext() is outside a gate: complexity` - `QuicConnection.WaitForReadAsync<T>` (`Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs`, about line 212). The coverage-report complexity counts the async state machine, which is stricter than CA1502.
- `QuicStream.get_HasBeenRead() is outside a gate: branch` - `internal bool HasBeenRead => receiveCredit is { Consumed: > 0 };` (`QuicStream.cs:66`): a branch of the pattern (likely `receiveCredit` null) is never taken by a fast test.

Both arrived with BL-6492 (STD-338, commit `c7824f6d81`). Every other library measured clean. No behaviour change is wanted; `CodeMetricsConfig.txt` is never changed.

## Acceptance criteria

- [x] `WaitForReadAsync` is split (for example the failure choice into a small synchronous helper) so `Measure-CodeQuality.ps1 -Library Curl.Quic.UnitLibrary` no longer lists it.
- [x] A fast unit test in `Wire/Quic/Curl.Quic.UnitTests` covers every branch of `QuicStream.HasBeenRead`, and the measure no longer lists it.
- [x] `Measure-CodeQuality.ps1 -Library Curl.Quic.UnitLibrary` lists no failing member, and CodeMetricsConfig.txt is unchanged.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Quic.UnitTests` and `Curl.Http3.UnitTests`.

## Notes

Split WaitForReadAsync: the locked attempt moved to AttemptReadLocked and the failure choice to ReadFailure (both private, synchronous, same behaviour). Added QuicStreamSetTests.HasBeenRead_AStreamWithNoReceivingPart_IsFalse for the untaken null-receiveCredit branch. Measure-CodeQuality -Library Curl.Quic.UnitLibrary: 0 failing members. CodeMetricsConfig.txt untouched.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 2f82f953 0844b296 bbabf887 9a1f59c9.
- 2026-12-07: Doing -> Done. WaitForReadAsync split into two helpers; HasBeenRead branch tested; quality measure clean
