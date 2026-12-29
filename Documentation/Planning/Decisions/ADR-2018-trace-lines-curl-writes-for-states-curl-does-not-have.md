# ADR-2018 — Trace lines that report states Curl does not have are not imitated

- **Status:** Accepted
- **Date:** 2026-12-28
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions").

## Context

`--trace-config` and `-vvv` print curl 8.24.0's inner machine (measured with the glibc build of `curlimages/curl:8.24.0`,
BL-7523, BL-7366 and BL-7514). Curl does not poll, does not drive OpenSSL's state machine through a BIO, and awaits
where curl loops.

## Decision

Curl writes the lines for what it does, and leaves out or keeps its own order for the following. Tests pin Curl's lines;
comparisons with curl normalise times, addresses, ports, descriptors and the order of racing connections.

- **Poll and wait repeats.** curl writes one `[MULTI] pollset[...]` / `multi_wait` pair per pass of its loop, so their
  number depends on when packets arrive (two extra pairs for an h2c response, two for a TLS handshake). Curl writes one
  pair per wait it has. The `[TCP] recv(len=...) -> 81, 0` would-block lines and `[DNS]` poll lines (ADR-2001) likewise.
- **`[TIMER] ... expires in` and `gives multi timeout` during the connect.** curl writes them between the `pollset` and
  `multi_wait` lines; Curl writes them before both.
- **`[TCP] local address` at the socket's opening.** curl reads the socket's local end as soon as `connect` returns,
  and the line says `0.0.0.0 port 0...` in Curl. The real address and port are real information, but Curl writes the
  line when the attempt starts and `ITcpDialer` hands the local end back only with the finished connection. Writing it
  would need every dialer to report its socket before the connect ends (a new member of the interface and its
  stand-ins), or holding back every later line of the attempt, which changes the order when two addresses race. The
  `Established connection` line of the same trace has the real address and port of the socket that won.
- **OpenSSL's steps under `ssl` and `network`.** The `ossl_connect, step N`, `ossl_bio_cf_in_read`,
  `ossl_bio_cf_out_write` and `ossl_recv` lines are OpenSSL's state machine and BIO, which Curl has neither of.

## Consequences

A script that counts these lines sees fewer from Curl. None of them carries data Curl could print that curl does not.
