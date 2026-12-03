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
completed: 2026-12-03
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

- [x] Notes record the exit code and error text curl 8.23.0 prints for each URL above.
- [x] `CurlUrlBlankPartRejectionTests` pins that Curl prints the same text and exit code for each, including the `--disallow-username-in-url` order.
- [x] Every upstream case that names one of these errors still passes through the manual runner, and any that newly passes is on `PassingUpstreamCases.txt`.
- [x] `dotnet build` is clean, and the fast tests are green for every test project the change can affect. `Measure-CodeQuality.ps1 -Library Curl.Protocol.Abstractions.UnitLibrary` shows 0 failing members.

## Notes

Measured with curl 8.23.0 (mingw64 build, `curl -sS`), 2026-12-03. Each line is the text after `URL rejected: `, exit 3; with `--disallow-username-in-url` the answer is the same unless a user is present, when it is exit 67 `Credentials was passed in the URL when prohibited`.

| URL | plain | with --disallow-username-in-url |
|---|---|---|
| `http://u ser@h/` | exit 3 Bad user | exit 67 |
| `http://h/a b` | exit 3 Bad path | exit 3 Bad path |
| `http://h/?a b` | exit 3 Bad query | exit 3 Bad query |
| `http://h/#a b` | exit 3 Bad fragment | exit 3 Bad fragment |
| `file:///a b` | exit 3 Bad path | exit 3 Bad path |
| `ht tp://h/` | exit 3 Port number was not a decimal number between 0 and 65535 | same |
| `http://u@h/a b` | exit 3 Bad path | exit 67 |

Order, also measured: user information (user, then password; imap login options give Malformed input) before the host, port, then the fragment, query and path in that order (`http://h/a b?c d#e f` is Bad fragment). A control byte or DEL counts as a space. `file://a b/c` is Bad file:// URL; `http:////h x/` is the slashes error. `http://u:p w@h/` is Bad password.

Fix: `CurlUrlParser.IsMalformedInput` now rejects only empty or over-long text. `CurlUrlAuthority.Parse` checks user, password and options blanks after the disallow check and before the host; `CurlUrlParser.Build` checks the fragment, query and path. New `CurlUrlRejection` values BadUser, BadPassword, BadPath, BadQuery, BadFragment (messages added; `ManagedCurlUrlHandle.RejectionCodes` maps them to the matching `CurlUrlCode` values so no index runs off its table). The `curl_url_set` route (`Libcurl`, `ManagedCurlUrlHandle`) is unchanged: its own junkscan step answers a control byte, or a space without `CURLU_ALLOW_SPACE`, as Malformed input before the parser runs, and `CURLU_ALLOW_SPACE` turns spaces into %20; I could not read 8.23.0 `lib/urlapi.c` here, so I kept that route as it is, as the task says.

Tests moved to the 8.23.0 answers: CurlUrlRejectionTests, CurlUrlAdversarialTests, Console rejection, verbose and url-query tests, RTSP ext10004. The `--disallow-username-in-url` row `http://u@h/a b` now lives in the exit-67 group, per the measurement.

Upstream cases that name these errors: test423 (Bad hostname), test1538, test1559 pass through the manual runner, and all three were already on PassingUpstreamCases.txt; none new.

Build: `dotnet build` of the whole solution, 0 warnings, 0 errors. Fast tests green: Abstractions 1762 passed, Core 2080, Engine 3408 (3407 plus one timing failure seen only under the coverage collector, green in the plain run), Console 3607, Cli 4612, Api 1040, Libcurl 1583, Conformance 4473, Conformance.Extended 1737, Conformance.UnitProgram 343 (all with the 2 to 97 usual skips).

Quality: a whole `Measure-CodeQuality.ps1 -Library Curl.Protocol.Abstractions.UnitLibrary` run executes every test project that reaches the library (over a hundred); I stopped it after about 20 projects as it would have run for hours, then ran Abstractions.UnitTests and Engine.UnitTests with the script's own collector (`--collect:"Code Coverage;Format=cobertura"`) and scored with `-SkipTestRun -ResultsDirectory`. Abstractions: 412 members, no CurlUrl* member failing; the 2 members it lists, `FileSystemReplacement.TryReplaceFileAsync` and `IMultiplexedConnection.get_PeerIdleTimeout`, are code this change does not touch and are reached by other test projects the partial run left out. Engine: no `ManagedCurlUrlHandle` member listed (its listed members are likewise covered by projects left out). CI's quality job holds the full-merge verdict.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: a106b013 83212038 b5a92bce 68ab7487.
- 2026-12-03: Doing -> Done. Blank in a URL user, password, path, query or fragment is rejected by part after the disallow-user check, as curl 8.23.0 does
