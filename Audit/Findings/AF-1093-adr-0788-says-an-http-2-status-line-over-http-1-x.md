---
id: AF-1093
title: ADR-0788 says an HTTP/2 status line over HTTP/1.x is exit 8 on Windows; Curl exits 1
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:http2-status-line-on-windows:stale-adr
reproduction: none
task: BL-7572
tasks: BL-7572
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1093 - ADR-0788 says an HTTP/2 status line over HTTP/1.x is exit 8 on Windows; Curl exits 1

## Summary

High finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:32`: ADR-0788 says an HTTP/2 status line over HTTP/1.x is exit 8 on Windows; Curl exits 1. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-0788-http2-status-line-over-http1-refused-on-every-platform.md:32`

The ADR (Accepted) says of test1704's 'HTTP/2 101 OK' that it fails with exit 8 'with or without --http2', and that 'A Windows script that read such a reply as a 200 now sees exit 8'. HttpResponseHeadReader.IsWithoutHttp2 (line 885) is true on Windows when no h2c upgrade was asked and no HTTP/1.x status line came first. HttpStatusLine.RefusalOverHttp1 then gives exit 1, 'Unsupported HTTP version (2.0) in response'. No ADR records this change, and the Decisions README row still says exit 8 on Windows.

## Reproduction

Run from the repository root:

```powershell
$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0); $l.Start(); $c=Start-Process 'Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe' -ArgumentList '-q','-sS','-m','10',"http://127.0.0.1:$($l.LocalEndpoint.Port)/" -NoNewWindow -PassThru; $null=$c.Handle; $s=$l.AcceptTcpClient(); $t=$s.GetStream(); [void]$t.Read((New-Object byte[] 4096),0,4096); $r=[Text.Encoding]::ASCII.GetBytes("HTTP/2 101 OK`r`n`r`nHTTP/1.1 200 OK`r`nContent-Length: 0`r`n`r`n"); $t.Write($r,0,$r.Length); $c.WaitForExit(); $l.Stop(); "exit $($c.ExitCode)"
```

- Expected: On Windows: exit 8, Version mismatch (from HTTP/1 to HTTP/2)
- Actual: On Windows: curl: (1) Unsupported HTTP version (2.0) in response; exit 1

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The reproduction gives 'curl: (8) Version mismatch (from HTTP/1 to HTTP/2)' and exit 8, as ADR-0788 now records.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
