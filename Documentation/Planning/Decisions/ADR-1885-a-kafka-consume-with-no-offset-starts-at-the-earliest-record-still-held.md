# ADR-1885: A Kafka consume with no offset starts at the earliest record still held

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7180)
- Amends ADR-1076

## Context

ADR-1076 made 0 the offset a consume starts at when the URL names none. A partition's oldest records are deleted by
retention or `kafka-delete-records.sh`, after which offset 0 no longer exists and the broker answers Fetch with
OFFSET_OUT_OF_RANGE, so a plain `curl kafka://host/topic` wrote nothing and exited 8. The user could not learn which
offset to name.

## Decision

With no `?offset=` in the URL, the flow still fetches from 0. When that first Fetch answers OFFSET_OUT_OF_RANGE, it
sends ListOffsets v1 (the oldest version Kafka 4.0 accepts) with timestamp -2 (earliest) and fetches from the offset
answered. An answer of 0 ends with the Fetch's error; a ListOffsets error ends with exit 8 naming it.

`?offset=N`, `0` included, is taken as asked: out of range is an error. A later Fetch that falls out of range is an
error too, so records deleted during a consume are never skipped silently.

## Alternatives

- Ask ListOffsets before every consume: one more round trip for the common untrimmed topic.
- A new `offset=earliest` query: the plain URL would still fail.
