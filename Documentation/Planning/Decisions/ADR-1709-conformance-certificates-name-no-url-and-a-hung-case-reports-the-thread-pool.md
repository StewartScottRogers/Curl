# ADR-1709: Conformance certificates name no URL, and a hung case reports the thread pool (BL-7071)

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation.

## Context

Upstream cases 2402, 2404 and 2406 ran past their time limits once on Windows CI (run 51029111015). Nothing in the log
said what they waited on.

The certificates the harness generates from upstream's `.prm` files carried two URLs on upstream's web server:
`http://test.curl.se/ca/EdelCurlRoot.cer` (`authorityInfoAccess`) and `EdelCurlRoot.crl` (`crlDistributionPoints`).
Windows downloads them itself while it builds a certificate chain. Both ends of a conformance handshake build one: the
stand-in's `SslStream` server and Curl's Schannel build, which follows these links as Schannel does (ADR-1296). The
download runs synchronously on the calling thread for up to 15 seconds, and the thread pool does not see that thread as
blocked. So cases meant to run in memory waited on the network, and on the name server: the host name does not resolve.

Measured with the URLs pointed at a loopback server that accepts and never answers, on Windows 11: one handshake took
15.6 s when only the server end could download and 15.2 s when only the client end could, against under 0.1 s when neither
could. A full conformance run on four processors took 2 m 28 s, against 1 m 18 s with the extensions left out,
and the first attempts of cases 2070 and 2087 ended with "curl did not finish within 20 seconds".

This shows that the harness could hang on the network. It does not show that it did so in run 51029111015: that run
recorded nothing about its network, and cases 2402, 2404 and 2406 did not fail in the measurement.

## Decision

1. `UpstreamTestCertificateGenerator` leaves both extensions out of every certificate it writes. The vendored `.prm`
   files are unchanged.
2. `CaseThreadPoolSampler` samples the process at 10, 20 and 30 seconds of every upstream case, on a thread of its own:
   the pool's threads, minimum threads, pending and completed work items, the process's processor time, and the memory
   load at the last garbage collection. A case that fails after the first sample carries the samples in its failure
   text, with one more taken as the failure is reported.

The sampling thread waits on a monitor. It uses neither a timer nor the pool, because a timer's callback needs a pool
thread and would be silent when the pool has none. A sample taken long after it was due means the whole process was held
up, not only the pool.

## Alternatives

- Point the URLs at a closed loopback port: Windows retries a refused connection, and the wait would still be there.
- Turn downloads off in the stand-ins' `SslStream` options: the client end is Curl's own code and must keep following
  the links, as curl's Schannel build does. (ADR-1804 amends this: curl does not follow them under `-k`, and the
  stand-ins now turn them off too.)
- Raise the time limits or drop the cases: that hides a wait on the network instead of removing it.
- Write a process dump: it says more, but CI has nowhere to keep one, and the samples fit in the failure text.

## Consequences

- A case that needed a certificate with either extension would have to generate its own; no vendored case prints or
  checks them.
- The harness starts one more thread per case attempt; it ends with the case.
- A failure that is only slow, not hung, also carries the samples once it has run for 10 seconds.
