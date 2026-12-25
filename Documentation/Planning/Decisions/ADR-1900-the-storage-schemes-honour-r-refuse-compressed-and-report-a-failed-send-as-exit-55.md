# ADR-1900: The storage schemes honour `-R`, refuse `--compressed`, and report an upload the server stops reading

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7206
- Decided by Claude under Stewart's delegation.
- Extends the refusals of ADR-1557.

## Context

Fitness findings EXT-286 and EXT-287. `s3`, `gs`, `az`, `abfs` and `abfss` downloads ignored `-R` and `--compressed`:
the file kept the current time and gzip bytes were written undecoded, both with exit 0. An upload whose server answered
403 and closed without reading the body ended with exit 2 and the platform's `IOException` text.

## Decision

- `-R` is honoured: a successful transfer carries the last response's `Last-Modified`, read as curl reads a date, so the
  output file gets that time. No header, or the instant one second before the epoch, leaves the time alone, as over http.
- `--compressed` is refused with exit 4 before any connection (`UnsentRequestOptionRefusal`, so `oci` refuses it too).
  These schemes write an object's bytes as stored, verify them against the hashes the service declares for those stored
  bytes, and send no `Accept-Encoding`. Decoding would be a second content decoder beside the http one, which an
  extension may not reference.
- A send that fails reads the server's answer: a status of 300 or more is reported as usual (exit 22 with the
  service's code and message). Otherwise the transfer ends with exit 55, `Send failure: Connection was reset`.
- A read that fails on `gs`, `az` and `abfs[s]` ends with exit 56, as on `s3`.

## Consequences

A `.curlrc` or a client default that asks for compression now makes these schemes fail with exit 4 where they used to
succeed. Whether the server's answer survives the reset is up to the operating system, so a refused upload may report 55
rather than 22. This decision left `oci` downloads ignoring `-R`; ADR-1910 honours it there too.

`FitnessRemoteTimeAndFailedSendTests` (s3, gs, az) and `UnsentRequestOptionRefusalTests` pin it.
