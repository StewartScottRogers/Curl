# ADR-1549: A custom IMAP FETCH over a sequence range prints its lines, unlike curl 8.22 and 8.23.0

- Status: Accepted
- Date: 2026-12-06
- Decided by Claude under Stewart's delegation (BL-6475), at the request of the Surly book's author.

## Context

Fitness finding STD-321 (BL-6455) found that curl 8.22 and 8.23.0 write nothing for a custom
`-X "FETCH 1:* FLAGS"` or `-X "UID FETCH 1:* FLAGS"` over a sequence set holding `:` or `,`
(`is_custom_fetch_listing` in `lib/imap.c`, which makes `imap_state_listsearch_resp` skip every
untagged response), where curl 8.18 and Curl v0.4.0-preview.11 print every FETCH line. The finding
called that an upstream regression and allowed a recorded deviation. BL-6455 matched 8.23.0 and
shipped it in v0.4.0-preview.12; it broke five Surly book recipes on Windows, Linux and macOS
(Surly CI run 47678919494), each reading every message's flags with `FETCH 1:* FLAGS` or
`UID FETCH 1:* FLAGS`, through the CLI and through Surly.Curl.Api, and getting empty stdout with
exit 0.

## Decision

Curl deviates from curl 8.23.0: a custom `FETCH` or `UID FETCH` over any sequence set, `:` and `,`
included, writes the server's untagged FETCH lines, as `FETCH 1 FLAGS` and `FETCH * FLAGS` do.
`ImapListedResponses.CustomWanted` no longer has the listing filter; BL-6455's change to it is
reverted. The deviation is deliberate and applies to the CLI, `Curl.Api` and `Libcurl`, which share
the protocol library.

## Why

An empty answer to a FETCH the server answered is a regression upstream, not a design: a script
that asks for every message's flags and gets nothing, with exit 0, loses data silently. A drop-in
replacement that reproduces the loss is worse than one that shows the data, and the lines printed
are exactly those curl wrote before 8.22.

## Consequences

- A script that relied on 8.22 or 8.23.0 printing nothing for such a command now sees the lines.
- If upstream restores the lines, the deviation disappears with no change here.
- Supersedes the matching-8.23.0 half of BL-6455; its other findings are unaffected.
