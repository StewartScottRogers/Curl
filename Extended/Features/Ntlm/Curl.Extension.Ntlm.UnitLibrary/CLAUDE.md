# Curl.Extension.Ntlm.UnitLibrary

The NTLM option extension (ADR-0999, ADR-1641, ADR-1642, ADR-1644), tested against MS-NLMP and the behaviour of ADR-0181 and
ADR-0270, not against curl. Namespace `Curl.Extension.Ntlm`. It references only `Curl.Extension.Abstractions.UnitLibrary`.

- `NtlmExtension` gives the description `--extended-help` and `--ai-help extensions` list, and the two option names it keeps
  working. It adds no option: `--ntlm` and `--proxy-ntlm` are curl's own names, which curl 8.24.0 refuses.
- The switch is `ExtensionSwitch.AreOn` in `Curl.Extension.Composition`: `Curl.Console` reads the command line as an NTLM build
  (`CommandLineOptions.ActsAsNtlmBuild`) and sets `CURLOPT_HTTPAUTH`/`CURLOPT_PROXYAUTH` through `CurlEasy.SetOption(..., ntlmIsBuiltIn: true)`
  on its own handles exactly when extensions are on. `CURL_EXTENSIONS=0` gives curl 8.24.0's refusal.
- The NTLM exchange stays in `Curl.Ntlm` and the HTTP handler (SMB uses it too); nothing here may reference an original protocol.

Held to the four quality gates in the root `CLAUDE.md`. Its tests are in `Curl.Extension.Ntlm.UnitTests`.
