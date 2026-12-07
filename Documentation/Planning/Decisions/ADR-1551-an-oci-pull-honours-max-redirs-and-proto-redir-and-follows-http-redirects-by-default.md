# ADR-1551: An oci:// pull honours --max-redirs and --proto-redir, and by default follows an http redirect as curl does

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6521
- Decided by Claude under Stewart's delegation.

## Context

Fitness finding EXT-164: `OciPullFlow.FollowRedirectsAsync` followed up to a fixed 50 redirects to any `http` or
`https` `Location`, so `--proto-redir =https` and `--max-redirs 0` were ignored and a tag manifest could be fetched
over cleartext against an explicit restriction. The bearer token was already withheld from every redirected hop.

## Decision

- `--max-redirs` (`HttpRequestOptions.MaxRedirects`, default 50, -1 unlimited) bounds the redirects an `oci://` pull
  follows: exit 47, `Maximum (N) redirects followed`, checked before the protocol, as `RedirectFollower` does.
- `--proto-redir` (`HttpRequestOptions.AllowedRedirectSchemes`, mapped from the engine's redirect protocols) restricts
  the target's scheme: exit 1, `Protocol "http" is disabled (in redirect)`, the text `RedirectFollower` writes, now
  shared through `HttpRequestOptions.RedirectProtocolDisabledMessage`.
- With no `--proto-redir`, the default is curl's own, `http,https,ftp,ftps`, so a registry redirect from https to
  http is still followed by default, for a manifest as for a blob. Curl's https path does the same under `-L`; an
  `oci://` pull follows without `-L`, as ADR-1093 decided, and narrowing the default would break registries that
  redirect to plain-http storage. Whoever needs https only passes `--proto-redir =https`.
- `--proto` is not applied to redirect targets: `--proto =oci` would otherwise forbid every https redirect.

## Consequences

The oci help text says a redirect is followed within `--max-redirs` and `--proto-redir`.
