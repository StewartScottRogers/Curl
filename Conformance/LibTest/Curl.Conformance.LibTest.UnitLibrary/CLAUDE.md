# Curl.Conformance.LibTest.UnitLibrary

C# ports of upstream curl's `tests/libtest` programs, written over `Libcurl`, which the upstream
case runner runs for a case whose `<client><tool>` line names a `libNNN` program (ADR-0506).
Namespace `Curl.Conformance.LibTest`. A port is added to the explicit table
`LibTestPrograms.Ported`, never found by a reflection scan (AOT).

## Rules

- Reference `Libcurl` and `Curl.Protocol.Abstractions.UnitLibrary` only; never a protocol library,
  `Curl.Api` or `Curl.Conformance.UnitLibrary` (the case runner references this library, not the
  other way round).
- Held to the `*.UnitLibrary` gates: 100% line and branch coverage, complexity at most 10.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
