# ADR-1594: A plugin helper gets the URL without its password on its command line

- Status: Accepted
- Date: 2026-12-10
- Decided by Claude under Stewart's delegation (EXT-200, BL-6671).

## Context

ADR-1552 says credentials never go on a `curl-proto-<scheme>` helper's command line, where a process list shows them to other
local users. An outside fitness review (EXT-200) found that the `-u` refusal told users to put the credentials in the URL, and
that a URL such as `r8ok://bob:URLPASS@host/p` was then handed to the helper as its one argument, password and all, on Windows
and Linux. ADR-1142 gives the helper the URL twice: as its argument and in the `get <url>` or `put <url>` command on its
standard input, which no other user can read.

## Decision

- `HelperProtocolHandler` starts the helper with the URL as typed, its password taken out (`r8ok://bob@host/p`); the user name,
  host, path and query stay as typed. The `get` or `put` command on standard input still carries the whole URL, password
  included, so a helper that reads credentials from the URL reads them there.
- A URL password is not refused: standard input is a private channel, and refusing it would leave a helper no way to receive
  credentials at all.
- The `-u` refusal (exit 4) no longer recommends the URL: it says the helper protocol has no channel for `-u` credentials.

## Consequences

A helper that read the password from its argument must read it from the `get` or `put` line instead. Nothing a process list
shows holds a password from the URL. ADR-1552's other decisions stand.
