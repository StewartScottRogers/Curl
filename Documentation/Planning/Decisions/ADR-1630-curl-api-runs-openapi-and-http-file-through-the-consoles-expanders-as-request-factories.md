# ADR-1630: Curl.Api runs `--openapi` and `--http-file` through the console's expanders as request factories

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6734 (the Surly book's report of 2026-12-11T1720)
- Decided by Claude under Stewart's delegation.
- Amends ADR-1625, whose refusal of `--openapi` and `--http-file` in `CurlRequest.ExtensionOptions` stays.

## Context

`--openapi` and `--http-file` are argument expanders (ADR-1040), not transfer hooks: they rewrite the command line into
the method, URL, headers, cookies and body of one or more requests. ADR-1625 refuses them on a request, which left a
C# program no way to use either feature, short of re-implementing the parsers.

## Decision

Two static factory members on `CurlRequest`, in `Curl.Api`'s new `Expanders/` folder, which run the console's own
pipeline over the arguments the option would have been given and read the result:

- `CurlRequest.FromOpenApi(string descriptionPath, string operationId, string? server = null, IEnumerable<KeyValuePair<string, string>>? parameters = null)`
  returns the one request `--openapi <path> --operation <id> [--openapi-server <server>] name=value...` sends.
- `CurlRequest.FromHttpFile(string path, string? environment = null)` returns an `IReadOnlyList<CurlRequest>`, one per
  request in the `.http` file in file order, as `--http-file <path> [--http-env <environment>]` sends them.

`ExpandedCommandLineRequests` builds the arguments, runs `ArgumentExpansion.Expand` over `ExtensionArgumentExpanderCatalogue.Entries`
(the same list and the same file reader as `CurlCommandRunner`), parses the result with `CommandLineParser.Parse` and
maps each `--next` group's options onto a `CurlRequest`: method (`-X`, `--head`, else `POST` with a body, else `GET`),
URL, headers (`Name: value` to `Headers`, `Name:` to `RemovedHeaders`, `Name;` to `EmptyHeaders`), `-b` cookies to
`Http.Cookie`, and the body (`PostData` to bytes, form parts to a `CurlMultipartContent`). Nothing is parsed by hand.

The refusals are the console's, as `CurlException`s with the console's exit code as the `CurlCode` and the text it prints
after `curl: `: an `ArgumentExpansionException` (an unknown operation, a missing parameter, a file that cannot be read, a
file with no request) and a `CommandLineParser` refusal (a `< file` body it cannot read, exit 26), including a refusal in
a later group. With `CURL_EXTENSIONS=0` the expansion is skipped as the console skips it, so the parser refuses the
option as unknown.

## Consequences

- The members take paths, as the options do; files are read from disk at call time. A description or `.http` file held
  in memory has no member yet.
- `Curl.Api` references the extensions only through `Curl.Extension.Composition`, as before; no csproj changes.
- A request is built, not sent; options of the console the expanders never emit (`--globoff` for a URL with brackets,
  which `CurlRequest` never globs) have no effect, since the engine takes the URL as given.
