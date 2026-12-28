# ADR-2010 — A transfer refused before it has a connection is retried by the tool

- **Status:** Accepted
- **Date:** 2026-12-27
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions").

## Context

The outside fitness review of 2026-12-27 found that `--retry-all-errors` did not retry an error raised before a
connection is made (STD-640). In curl the URL, the `--resolve` entries, the proxy and the URL's credentials are read
inside `curl_easy_perform`, so its retry loop sees their errors like any other. Curl checks them in the tool's runner,
before the engine performs the transfer, so the retry loop around the engine never saw them.

## Decision

The runner retries such a refusal itself (`CurlCommandRunner.RetryRefusalAsync`), with the same `TransferRetrier` and
retry policy as a performed transfer. The checks that refused the transfer run again for each attempt, so their `-v`
lines come again; the result cannot change, so the first refusal is the last. As measured on curl 8.24.0, Windows and
Linux:

- Each attempt writes its failure line, and the retry warning unless `-s` was given. No progress meter is drawn.
- Each attempt takes the next `%{xfer_id}`, and none takes a `%{conn_id}`: it prints -1, and the next transfer that
  connects takes the number.
- What curl's tool refuses while it sets the transfer up is never retried, ends the run, and prints -1 for both: a `-G`
  query or a `-T` file name that cannot be put on the URL, `-O` on a URL without a usable name, and a `--interface`,
  `--ech` or `-U` value libcurl refuses. A `-T` or `-F` file that does not open is not retried either.

The alternative was to move the checks into the engine's perform. That would change the order of every message the
runner writes around them, for the same output.

## Consequences

A command with `--retry-all-errors` and a URL that can never work now waits through all its retries, as with curl.
