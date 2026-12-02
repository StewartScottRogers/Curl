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

## A skipped glob of several URLs (BL-6162, without `-Z`)

curl keeps the glob's URL count past the skip, so the group that transfers the URL does not move
past it. Once that transfer is done (and did not end the run), the group and each later one get one
transfer with no URL, and the run ends with exit 3; no later URL is requested (curl 8.22.0's
`src/tool_operate.c`, measured on Windows, 2026-11-29). Curl copies it:

- Each prints `curl: (3) URL using bad/illegal format or missing URL` and its group's `-w`, with an
  empty URL, the skipped URL's `%{urlnum}`, `%{conn_id}` -1 and no scheme or `Referer`.
- The first, and without `--fail-early` every one, prints `%{xfer_id}` 0 and adds a
  `curl_easy_perform` call with no option to the `--libcurl` source; the others, under
  `--fail-early`, print -1 and add nothing.
- Each group's ETag files are set up first; a group whose `--etag-save` file cannot be created gets
  no such transfer.
- The transfer that took the URL uploads only the first `-T` match, and on Windows its `-w` line
  feeds are CR LF when it wrote nothing to standard output, as no later URL switches it to binary.

## The `-D` file of a transfer with no URL (BL-6171, without `-Z`)

curl sets a `-D` file up before it finds no URL (measured on Windows against curl 8.22.0,
2026-11-29). Curl copies it:

- After its ETag files, each group that gets a transfer with no URL has its `-D` file opened and
  closed: created or truncated for a later group, and appended to for the group that transferred the
  skipped URL, so that transfer's header lines stay. A group skipped for its `--etag-save` file
  leaves its `-D` file alone.
- A `-D` file that cannot be opened, or whose `--create-dirs` directory cannot be made, is reported
  at once and no later group is set up. Each transfer already set up, the failing one included, then
  fails with `curl: (23) Failed writing received data to disk/application`, prints `%{xfer_id}` -1
  and adds nothing to the `--libcurl` source, and the run ends with exit 23.

## The same under `-Z` (BL-6172)

Under `-Z` the transfers with no URL are ordinary transfers of the run that fail at once (curl
8.22.0, measured on Windows, 2026-11-29). Curl copies it:

- The group that took the URL and each later one get one, unless its `--etag-save` file cannot be
  created. Each takes the next `%{xfer_id}`, prints `curl: (3) No URL set`, and adds nothing to the
  `--libcurl` source. It counts in the progress meter's `Xfers`.
- All are set up (ETag files, then `-D`) as soon as the taking transfer is added, however low
  `--parallel-max` is. Then each takes a slot as any transfer does, so they are reported in
  completion order.
- After a `--fail-early` failure, one past the run's first `--parallel-max` transfers is not
  performed: it prints `%{xfer_id}` -1 and the first failure's code and text, and so does each later
  one.
- A `-D` file that cannot be opened ends the setup, and every transfer not yet started, the failing
  one included, prints `%{xfer_id}` -1 and exit 23.

## Not copied

- When the run has already started transfers before that `-D` failure (the skipped URL is past the
  first batch), curl 8.22.0 never ends: it printed the failing group's `-w` text for ever, with
  `%{xfer_id}` counting on, until it was stopped (measured on Windows, 2026-11-29, BL-6172). Curl
  does not copy an endless loop, which no script can depend on: it reports the transfers with no URL
  as above and ends with exit 23.
- Two timing differences come from Curl's `-Z` run in general, not from these transfers: a
  `--fail-early` failure aborts a running transfer about a second later (ADR-0127), so a response
  that arrives sooner is kept where curl aborted it, and the progress meter may draw its first lines
  before the failure lines.
