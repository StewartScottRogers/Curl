# ADR-1527: Under `-Z --fail-early` a first-batch transfer whose URL curl rejects is started first

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6187).

## Context

Measured on the platform's curl with `-Z -sS --fail-early -w '%{urlnum} %{exitcode}\n' http://127.0.0.1:P/a http://127.0.0.1:99999/`
against a loopback server answering after 200 ms: no request reaches the server, stdout is `1 3` then `0 42`, stderr
is the `URL rejected` line then the exit 42 line, exit 3. Curl rejected the URL as it added the transfers, before any
connection was attempted. Curl sent the request for the first transfer and exited 3 with `0 0` after `1 3`.

## Decision

A transfer held in the first batch of a `--fail-early` group whose URL `TryParseTransferUrl` rejects is noted as failing
at once (`ParallelRun.NoteLastHeldFailsAtOnce`, as for a transfer with no URL), so it starts first and the others are
aborted before they send. Separately, the `-w` lines of a transfer with no URL end in a bare line feed off Windows
whatever other transfers did, as every other `-w` line does (`!runsOnWindows || standardOutputSwitchedToBinary`).

## Consequences

The URL is parsed one extra time per `--fail-early` first-batch transfer; the parse has no side effects.
