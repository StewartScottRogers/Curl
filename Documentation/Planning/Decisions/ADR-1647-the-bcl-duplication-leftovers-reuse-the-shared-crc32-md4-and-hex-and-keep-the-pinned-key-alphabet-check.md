# ADR-1647 — The BCL-duplication leftovers reuse the shared CRC-32C, MD4 and hex, and keep the pinned-key alphabet check

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6755
- Decided by Claude under Stewart's delegation.

## Context

ADR-1639 sets three tiers for BCL reuse. BL-6750 to BL-6756 swapped the clear cases; four judgement items were left.

## Decision

- **Kafka CRC-32C.** `Wire/Crc32C.cs` no longer carries its own table: it runs the shared `Crc32Checksum` (Curl.Protocol.Abstractions) with the Castagnoli polynomial and reads its four big-endian bytes as a number. `System.IO.Hashing` is a package (ADR-0070), so the checksum stays hand-built, once. An extension may reference `Curl.Protocol.Abstractions`, and Kafka already did through `Curl.Extension.Abstractions`.
- **DeltaDownload MD4.** The hand-written MD4 is gone; `Md4.Hash` is a three-line adapter over `Curl.Cryptography.Md4` (the BCL has no MD4). `VerifyExtensionIsolation` forbids an extension only to reference original protocol libraries and other extensions, and Dane, WireGuard and ObliviousHttp already reference `Curl.Cryptography.UnitLibrary`, so DeltaDownload now does too. The RFC 1320 test vectors still run against the adapter.
- **Percent-escape hex tables.** The three `0123456789ABCDEF` tables (`UrlPartText`, `UrlPartSetter`, `CurlStrings`) become `Convert.ToHexString`, which is upper-case as curl's `%XX` is: a universal primitive, tier 1.
- **PinnedPublicKey base64.** Kept. `Base64.IsValid` and `Convert.TryFromBase64String` both skip spaces and tabs, which curl's strict decoder refuses, so swapping would accept pins curl rejects. The alphabet check is what decides acceptance; a comment says so.

## Consequences

Two hand-built copies and three tables are gone with identical output. The pinned key keeps its check on purpose.