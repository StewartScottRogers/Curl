# ADR-1629: Curl.Api keeps one `--ratelimit-pace` hook per client, so its requests pace as one command line's transfers do

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6732 (the Surly book's report of 2026-12-11T1720, section 2)
- Decided by Claude under Stewart's delegation.
- Amends ADR-1625 (extension options through `Curl.Api`); builds on ADR-1106 (`--ratelimit-pace`).

## Context

`--ratelimit-pace` (ADR-1106) is a transfer hook that records, per origin, how long a response's `RateLimit` field says
the quota stays used up, and holds every later transfer to that origin until then. `Curl.Console` activates one hook per
option group, so every transfer of a command line (`--retry` attempts, later URLs, `-Z` parallel transfers) shares it.

`Curl.Api` (ADR-1625) asks `ExtensionHookActivation` for each transfer's hooks, and `RateLimitExtension.HookFor` gives
a new hook every time it is asked. Each `SendAsync` was its own option group, so the hold its response recorded died with
it: against an origin allowing 2 requests per 3-second window, three requests on one `CurlClient` got 200, 200, 429
within a second, as if the option were not given. The console waits and gets 200 three times.

## Decision

The pace lives as long as the `CurlClient`. `CurlClient.Create` builds the client's own activation,
`ExtensionHookActivation.ForOneClient()`, which is the activation it was given with the registered `--ratelimit-pace`
activator (`RateLimitExtension.HookFor`) replaced by `RateLimitExtension.SharedHookActivator()`: an activator that gives
every transfer it activates one and the same hook, made once per client. The engine and the request-time refusal both use
that activation. A request with `ratelimit-pace` to an origin whose quota an earlier answer on the same client said is
used up waits in `SendAsync`, on the engine's clock, until the quota resets; requests without the option, other origins
and other clients are not held.

The hook's state is a `ConcurrentDictionary` of origin to hold-until, with the longer of two holds kept, so concurrent
`SendAsync` calls share it safely. As in the console's `-Z`, requests sent together before any answer has said the quota
is used up are not held: the hook paces on what the server has said, never on a guess.

Only `--ratelimit-pace` is shared per client. Every other transfer hook keeps one instance per request, because each
reads the request's own option values (a `--graphql` query, a `--checksum` digest) at activation; sharing them by client
would carry one request's values into another's. `--ratelimit-pace` takes no value and its state is per origin, so one
instance serves every request.

## Alternatives

- **Refuse `ratelimit-pace` on a request.** The report allows it when the hold cannot outlive one request, but it can:
  the client is the natural owner, and a refusal would leave C# programs without a feature the console has.
- **A process-wide hook.** Two clients would hold each other's requests, unlike two `curl` command lines, which never
  share a pace.
- **Share every hook per client, keyed by option values.** It would make every extension's state client-lived, a much
  larger change of behaviour for hooks that were never written to outlive one option group's values.

## Consequences

- `RateLimitExtension.SharedHookActivator()` is a new public member of `Curl.Extension.RateLimit`; `Curl.Api` references
  it through `Curl.Extension.Composition`, and recognises the registered activator by delegate equality with
  `RateLimitExtension.HookFor`.
- A test-supplied activation whose transfer activators do not include `RateLimitExtension.HookFor` is used unchanged.
- `CurlRequest.ExtensionOptions`' XML doc and `Curl.Api`'s README say that `ratelimit-pace` paces the client.
