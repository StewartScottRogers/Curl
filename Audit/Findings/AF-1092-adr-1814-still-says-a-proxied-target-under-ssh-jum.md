---
id: AF-1092
title: ADR-1814 still says a proxied target under --ssh-jump or --wireguard is refused with exit 7
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-1814-ssh-jump-and-wireguard-refuse-a-socks-proxy-or-connect-tunnel.md:proxy-refusal:stale-adr
reproduction: none
task: BL-7570
tasks: BL-7570
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1092 - ADR-1814 still says a proxied target under --ssh-jump or --wireguard is refused with exit 7

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-1814-ssh-jump-and-wireguard-refuse-a-socks-proxy-or-connect-tunnel.md:17`: ADR-1814 still says a proxied target under --ssh-jump or --wireguard is refused with exit 7. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-1814-ssh-jump-and-wireguard-refuse-a-socks-proxy-or-connect-tunnel.md:17`

Status is Accepted, with no mention of ADR-2027. Line 17 says 'A target that carries a proxy is refused with exit 7 before anything is opened', and line 22 says --connect-to and --resolve 'keep applying to curl's own connector alone'. The code runs SOCKS and CONNECT proxies through the tunnel (SshJumpConnector.cs ConnectAsync, OpenFirstHop), refuses the remaining cases with CurlExitCode.NotBuiltIn (4), and applies both options through TunnelRouting. The Decisions README row for 1814 repeats exit 7.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Documentation/Planning/Decisions/ADR-1814-*.md' -Pattern 'exit 7'; & 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -sS --ssh-jump u@127.0.0.1:1 -x socks5://127.0.0.1:1 https://example.com/; "exit $LASTEXITCODE"
```

- Expected: exit 7 as the ADR states, or an ADR marked as amended or superseded by ADR-2027
- Actual: curl: (4) --ssh-jump cannot go through the proxy 127.0.0.1:1 ...; exit 4

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | ADR-1814's status line now says its exit-7 refusal is replaced by ADR-2027; line 21 keeps the historic text. Curl exits 4, as ADR-2027 says.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
