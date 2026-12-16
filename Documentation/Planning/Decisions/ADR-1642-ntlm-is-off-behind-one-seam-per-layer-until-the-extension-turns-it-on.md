# ADR-1642 — NTLM is off behind one seam per layer until the NTLM extension turns it on

- **Status:** Accepted
- **Date:** 2026-12-16
- **Amends:** ADR-1641 decision 2 (how HTTP and proxy NTLM leaves)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"); Stewart is told afterwards. BL-6742 carries it out.

## Context

ADR-1641 decision 2 makes NTLM leave Curl's own behaviour for HTTP and proxies, as curl 8.24.0 dropped it, and
brings `--ntlm` and `--proxy-ntlm` back as an extension (BL-6744). The hand-built exchange (`Curl.Ntlm`,
`NtlmHttpAuthenticator`, the HTTP handler's NTLM legs) stays, so it needs a switch rather than a deletion. curl
8.24.0 does it in three places, and Curl has the same three:

- `src/tool_getparam.c` refuses `--ntlm`, `--proxy-ntlm` and `--no-proxy-ntlm` with `PARAM_LIBCURL_DOESNT_SUPPORT`
  (exit 2) and accepts `--no-ntlm`.
- `lib/setopt.c` drops `CURLAUTH_NTLM` from `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` and answers
  `CURLE_NOT_BUILT_IN` when no other bit is left. The curl tool sets `--anyauth` through that call, so `--anyauth`
  and `--proxy-anyauth` never pick NTLM.
- `lib/version.c` does not list `NTLM`.

## Decision

1. **The command line.** `CommandLineOptions.ActsAsNtlmBuild` (false) is set by `CommandLineParser.Parse(...,
   actsAsNtlmBuild)`, as `ActsAsEchBuild` and `ActsAsCAresBuild` are. `CommandLineOption.RefusedWithoutNtlm` refuses
   `--ntlm` and, with `alsoWhenTurnedOff`, `--proxy-ntlm` and `--no-proxy-ntlm`, with `CommandLineRefusal.InstalledLibcurlDoesNotSupport`.
   `CurlCommandRunner` and `CurlComposition.CreateRunner` carry it as `parsesAsNtlmBuild`. `--ai-help` says so.
2. **The tool's own options.** `EasyOptionsFromCommandLine` drops the NTLM bit from `--anyauth` and `--proxy-anyauth`
   unless the parse is an NTLM build, and `HttpRequestOptionsMapping` reads "every method but NTLM" as `--anyauth`.
3. **Libcurl.** `EasyAuthenticationOptionSetters.NtlmIsBuiltIn` (false, as `SrpIsBuiltIn` is a platform fact) makes
   `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` drop the NTLM bit and answer `CURLE_NOT_BUILT_IN` when nothing else is
   left. It is process-wide, as `SrpIsBuiltIn` is, so a test that turns it on is `[DoNotParallelize]`.
4. **`-V` and `curl_version_info`** list no `NTLM`, from `CurlVersionText` and `ManagedCurlVersion`.
5. **The seam BL-6744 turns on** is the three switches above together: `parsesAsNtlmBuild` for the command line,
   `NtlmIsBuiltIn` for Libcurl, and the features lists. Nothing of the exchange is deleted.
6. **The ratchet.** The upstream harness no longer reports `NTLM`, so the 53 cases of `PassingUpstreamCases.txt` that
   need it leave the list (HTTP, proxy, IMAP, POP3 and SMTP NTLM); BL-6744 returns them when the extension is on.

## Consequences

- `Curl.Api` users who set `HttpAuthenticationMethods.Ntlm` directly on `EasyAuthenticationOptions` still get NTLM:
  only `Libcurl`'s `curl_easy_setopt` face drops it, as curl's `lib/setopt.c` does.
- Mail and LDAP are unchanged here (ADR-1641 decision 2 gives them no extension; BL-6743).
