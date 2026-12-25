# ADR-1644 — The NTLM extension turns the seams on by default, and the curl tool sets NTLM per handle

- **Status:** Accepted
- **Date:** 2026-12-16
- **Amends:** ADR-1642 decision 5 (how the seams are turned on)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"); Stewart is told afterwards. BL-6744 carries it out.

## Context

ADR-1641 decision 2 brings `--ntlm` and `--proxy-ntlm` back as an extension, and ADR-1642 left one switch per layer off:
the command line's `ActsAsNtlmBuild`, Libcurl's process-wide `EasyAuthenticationOptionSetters.NtlmIsBuiltIn`, and the features lists.
The options keep curl's own names, so the extension cannot register them as `ExtensionOption`s (the registry refuses a name curl has).

## Decision

1. **`Curl.Extension.Ntlm`** (`Extended/Features/Ntlm/`) is the extension: its `NtlmExtension.Description` is registered in
   `ExtensionDescriptionCatalogue`, so `--extended-help` and `--ai-help extensions` list it. It references only `Curl.Extension.Abstractions`.
2. **The switch is `CURL_EXTENSIONS`.** `ExtensionSwitch.AreOn` is the one place that reads it. `CurlCommandRunner` reads the command line as an NTLM
   build, and sets `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` as one, exactly when extensions are on. `parsesAsNtlmBuild` is now `bool?`: `null`
   (the default) follows `ExtensionSwitch`; a test passes `true` or `false`. Under `CURL_EXTENSIONS=0` every refusal of ADR-1642 holds.
3. **No global is mutated.** The curl tool's handles ask for the NTLM bit call by call: `CurlEasy.SetOptionAsNtlmBuild(option, value, ntlmIsBuiltIn)`
   (internal, visible to `curl`) goes through `EasyOptionDispatch.SetOptionAsNtlmBuild`, which sets the two method masks with the bit kept.
   `Libcurl`'s public `SetOption` and `CurlLibrary.EasyInit` are unchanged, so `Libcurl` still has no NTLM, as the task requires. The static
   `NtlmIsBuiltIn` stays only as the default of that face (and the knob the existing conformance tests turn); nothing in production sets it.
4. **`--anyauth` and `--proxy-anyauth` never pick NTLM**, extension on or off. `--anyauth` is the group's `EveryAuthSchemeRequested` (now public), whose
   mask loses the NTLM bit in an NTLM build too, as does `--proxy-anyauth`'s `Any`. So `--anyauth --ntlm` is plain `--anyauth` (curl 8.24.0 reads it the same way).
5. **`curl -V` and `curl_version_info` list no `NTLM`**, and `Curl.Api`'s command-line requests carry no authentication, so nothing there changes.
6. **The ratchet.** The 53 NTLM-only upstream cases stay off `PassingUpstreamCases.txt`: the harness gates them on the `NTLM` feature that `-V` no longer lists,
   and the extension is tested against MS-NLMP and ADR-0181/ADR-0270 in the unit tests, not against curl.

## Consequences

- A script that used `--ntlm` keeps working with extensions on; `CURL_EXTENSIONS=0` gives curl 8.24.0's exit 2.
- `--ai-help` says both: the option works by default as an extension and is refused with `CURL_EXTENSIONS=0`.
