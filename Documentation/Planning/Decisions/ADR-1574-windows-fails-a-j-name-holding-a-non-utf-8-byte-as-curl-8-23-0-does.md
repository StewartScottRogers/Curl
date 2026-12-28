# ADR-1574: Windows fails a -J name holding a non-UTF-8 byte as curl 8.23.0 does

Status: Superseded on 2026-12-27 by the amended ADR-1850 (BL-7498): both Windows builds of curl 8.24.0 save such a name. Decided by Claude under Stewart's delegation.

## Context

STD-381 (BL-6568): with `-OJ` and `Content-Disposition: attachment; filename="caf\xE9-17.txt"` (raw byte E9), curl 8.23.0 on Windows exits 23 (`client returned ERROR on write of 57 bytes`) and creates no file. Curl wrote a file whose name held the lone surrogate U+DCE9. Linux already matches curl: it creates the raw-byte name.

## Decision

`DeferredOutputFileStream.TryOpenUnderNameAsync` fails the open, with no warning and no file, when `OperatingSystem.IsWindows()` and the name holds an escaped byte (`RawByteFileName.HoldsEscapedByte`). Linux and macOS are unchanged.

## Consequences

`FitnessStd381Tests` pins each platform in its own `[OSCondition]` test. The expected result is the review's; curl was not re-measured here.
