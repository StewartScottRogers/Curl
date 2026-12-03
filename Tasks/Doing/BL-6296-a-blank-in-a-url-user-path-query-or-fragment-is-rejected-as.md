---
id: BL-6296
title: A blank in a URL user, path, query or fragment is rejected as Bad user, Bad path, Bad query or Bad fragment, after the --disallow-username-in-url check, as curl 8.23.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitLibrary/CurlUrlParser.cs, Curl.Protocol.Abstractions.UnitTests/CurlUrlBlankPartRejectionTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6296 — A blank in a URL user, path, query or fragment is rejected as Bad user, Bad path, Bad query or Bad fragment, after the --disallow-username-in-url check, as curl 8.23.0 does

## Goal

A blank in a URL's user, path, query or fragment fails with the same exit code and error text as
curl 8.23.0. When `--disallow-username-in-url` applies, its check runs first, as it does in curl.

## Context

Follow-up to BL-6256 (commit `da5ca4fa77`). That fix made a blank in the host give `Bad hostname`.
Its lane saw that the 8.23.0 reference answers a blank elsewhere in the URL with `Bad user`,
`Bad path`, `Bad query` or `Bad fragment`, where Curl still says `Malformed input to a URL function`.
With `--disallow-username-in-url`, curl gives exit 67 before any of those.

`CurlUrlParser.IsMalformedInput` in `Curl.Protocol.Abstractions.UnitLibrary` decides this. BL-6256
changed the `--disallow-username-in-url` test row to `http://u@h/a b` to keep its old expectation, so
revisit that row.

Measure every case with the 8.23.0 reference:
`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`. The curl on PATH is 8.22.0. Check:

- `http://u ser@h/`
- `http://h/a b`
- `http://h/?a b`
- `http://h/#a b`
- `file:///a b`
- the `ht tp://` scheme form
- each of the above with `--disallow-username-in-url`

The `--libcurl`/`curl_url_set` routes (`Libcurl`, `ManagedCurlUrlHandle`) may answer differently. Check
what curl 8.23.0's `lib/urlapi.c` does for `CURLU_ALLOW_SPACE`, and keep them as they are unless curl
differs.

## Acceptance criteria

- [ ] Notes record the exit code and error text curl 8.23.0 prints for each URL above.
- [ ] `CurlUrlBlankPartRejectionTests` pins that Curl prints the same text and exit code for each, including the `--disallow-username-in-url` order.
- [ ] Every upstream case that names one of these errors still passes through the manual runner, and any that newly passes is on `PassingUpstreamCases.txt`.
- [ ] `dotnet build` is clean, and the fast tests are green for every test project the change can affect. `Measure-CodeQuality.ps1 -Library Curl.Protocol.Abstractions.UnitLibrary` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: a106b013 83212038 b5a92bce 68ab7487.
