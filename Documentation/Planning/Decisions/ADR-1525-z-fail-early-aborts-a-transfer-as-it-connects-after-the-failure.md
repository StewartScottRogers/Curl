# ADR-1525: `-Z --fail-early` aborts a transfer as it connects after the failure

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6182
- Decided by Claude under Stewart's delegation

## Context

Curl aborted the running transfers of `-Z --fail-early` a second after the first failure (ADR-0127), a
connecting one once it had connected, if the abort had come by then (ADR-1517). curl 8.22.0 (Schannel, Windows,
measured 2026-11-29), with a loopback server answering after 200 ms:
`-Z -sS --etag-save nodir/x U/{a,a2} --next -sS --fail-early U/b --next -sS U/d` sends no request, prints
`curl: (3) No URL set` twice and then `curl: (42) Transfer aborted due to critical error in another transfer`,
and exits 3 within 60 ms. curl adds every transfer of the batch before it performs any, so the failure comes
while the other is still connecting, and its connect completing is the next thing that lets the abort reach it.
Curl performs one transfer after another, and a loopback connect and its request can be over before the next
one starts.

## Decision

1. A transfer whose connect (from its `  Trying ` line, ADR-1517) ends after the run has failed early is
   aborted then, without waiting for the abort delay, and reported at once. A transfer already connected keeps
   the one-second delay, and one whose connect fails still reports its own result.
2. Of a first batch within `--parallel-max`, the transfers known to fail at once (those with no URL, in an
   option group with `--fail-early`) are started first, so their failure is recorded while the others connect.
3. A first-batch transfer sets standard output to binary as it is set up, as curl does, so the `-w` lines of a
   transfer that ends before it is performed end in a bare line feed.

The abort delay of ADR-0127 is otherwise unchanged.

## Not covered

A first-batch transfer that fails at once for another reason (a URL the parser rejects, for example) still
fails in its place in the batch, so a transfer before it may have sent its request. `%{num_connects}` of a
transfer aborted as it connects is 0, where curl 8.22.0 prints 1.
