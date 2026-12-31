---
id: AF-1076
title: TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel asserts only that a transport exists
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs:TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel:weak-assertion
reproduction: none
task: BL-7567
tasks: BL-7567
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1076 - TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel asserts only that a transport exists

## Summary

Medium finding from the quality auditor at `Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs:251`: TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel asserts only that a transport exists.

## Evidence

Location: `Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs:251`

The only assertion is Assert.IsNotNull(SyslogTransportSelection.TransportFor("udp", Services(network), context));. A transport that bypasses the proxy and sends the datagram directly is also not null, so the tunnel the name promises is unchecked.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs -Pattern 'TransportFor_UdpThroughAnHttpProxy' -SimpleMatch -Context 0,6
```

- Expected: An assertion that the datagram goes through the proxy's tunnel.
- Actual: Only Assert.IsNotNull on the returned transport.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The test now asserts the action "tunnel collector:514" and that network.ConnectProxy is the given proxy.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
