---
id: AF-1091
title: ADR-2027 and the --ssh-jump help say HTTP/3 through a proxy fails with exit 4; under --ssh-jump it exits 7 or 3
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-2027-ssh-jump-and-wireguard-carry-proxies-connect-to-and-resolve.md:http3-through-a-proxy-exit:stale-adr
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
# AF-1091 - ADR-2027 and the --ssh-jump help say HTTP/3 through a proxy fails with exit 4; under --ssh-jump it exits 7 or 3

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-2027-ssh-jump-and-wireguard-carry-proxies-connect-to-and-resolve.md:25`: ADR-2027 and the --ssh-jump help say HTTP/3 through a proxy fails with exit 4; under --ssh-jump it exits 7 or 3. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-2027-ssh-jump-and-wireguard-carry-proxies-connect-to-and-resolve.md:25`

The ADR's Decision (lines 23-25) lists 'HTTP/3 through a proxy' as refused by name with exit 4 (NotBuiltIn) under both options. The --ssh-jump description at Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpExtension.cs:17 makes the same claim. SshJumpConnector does not override ConnectMultiplexedAsync, so the IConnector default answers exit 7, 'QUIC is not available on this connector'. With -x socks5h:// the answer is exit 3, 'HTTP/3 is not supported over a SOCKS proxy'. Only WireGuardConnector returns NotBuiltIn for this case.

## Reproduction

Run from the repository root:

```powershell
& 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -q -sS -m 10 --ssh-jump u@127.0.0.1:1 --http3-only -x http://127.0.0.1:1 https://example.com/; "exit $LASTEXITCODE"
```

- Expected: exit 4, with a message naming --ssh-jump and the proxy
- Actual: curl: (7) QUIC is not available on this connector; exit 7

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Curl prints 'curl: (4) --ssh-jump cannot carry HTTP/3 through the proxy 127.0.0.1:1...' and exits 4, as ADR-2027 line 23 now says. The ADR states the SOCKS case as exit 3.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
