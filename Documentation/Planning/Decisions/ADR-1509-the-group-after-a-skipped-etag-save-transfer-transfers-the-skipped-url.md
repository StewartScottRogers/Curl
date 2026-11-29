# ADR-1509 — The group after a skipped `--etag-save` transfer transfers the skipped URL

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6144
- Decided by Claude under Stewart's delegation.

## Context

A transfer whose `--etag-save` file cannot be created is skipped. With more option groups after
`--next`, curl 8.22.0 (Windows, measured with `Record-CurlExchange.ps1`) then requests the
skipped URL with the next group's options, and never that group's own URLs:
`--etag-save nodir/x -o o1 U/a --next -H 'X-G: 2' -o o2 -w '%{url}' U/b` makes one request, for
`/a` with `X-G: 2`, writes `o1`, and prints `U/a`. curl's `create_single` returns before it moves
its URL cursor on, `single_transfer_cleanup` does not reset the cursor, and `create_transfer`
goes on to the next group, which reads the cursor where it stopped.

This looks like a defect in curl, but a drop-in replacement sends the same requests.

## Decision

Curl copies it:

- The next group transfers the skipped URL, with its own options and the URL's output entry,
  `-T` file and `%{urlnum}`; its own URLs are never transferred. The group after it carries on
  with its own URLs. A second skip passes the URL on again.
- The skipped transfer takes no `%{xfer_id}`.
- The URL is taken as written, not as a glob, and a skipping group under `-g` leaves no `-T` file,
  as curl's cursor holds neither.
- Under `-Z` the ETag files are set up before each transfer starts, so a skipped one is never
  held or started.

`CommandLineOptions.TakingOverUrlOf` makes the next group's options over the skipped URL.

## Not copied yet

For a skipped URL that is a glob of several URLs, curl then also reports a second transfer with no
URL (exit 3). That is a task of its own.
