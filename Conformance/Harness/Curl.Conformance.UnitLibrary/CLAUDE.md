# Curl.Conformance.UnitLibrary

The harness that runs curl's own upstream test cases (`tests/data/test*`) against Curl, in
process, as data-driven MSTest cases (ADR-0013).

## Rules

- Reference only `Curl.Protocol.Abstractions.UnitLibrary`, `Curl.Tls.UnitLibrary` (the TLS 1.3
  stand-in, ADR-0522), `Curl.Config.UnitLibrary` (ADR-0712) and `Libcurl` (BL-2990); no protocol
  library. A stand-in that needs a protocol's wire code is a library of its own, as
  `Curl.Conformance.SshServer.UnitLibrary` is (ADR-0456).
- It never opens a socket: every connection goes to an in-memory server.
- A new stand-in is an `UpstreamStandInFront` in a new file plus one line in
  `UpstreamStandInFronts.Create` (ADR-0721); `UpstreamCaseRunner` keeps only the shared code.
- The parser recognises tag lines by hand, not with `Regex`: source-generated regex code would
  count against the coverage gate.
- A debug-build behaviour sits behind a harness seam; the shipped `curl` never turns it on.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
