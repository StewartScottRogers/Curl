param([string]$C39,[string]$C38,[string]$C40)
$ErrorActionPreference='Stop'; $env:GIT_DIR=$null; Set-Location Z:/repos/Curl.lanes/lane-7
function PathOf($id,$state){ (Get-ChildItem "Tasks/$state" -Filter "$id-*")[0].FullName }
function Write-Text($f,$x){ [IO.File]::WriteAllText($f,$x) }
foreach($id in 'BL-7239','BL-7240'){ # their criteria shared one line; only the line breaks change
 & .claude/skills/task-board/task-board.ps1 move -Id $id -To Backlog -Reason 'Put each acceptance criterion on its own line; text unchanged, then reclaimed.' | Out-Null
 $f=PathOf $id 'Backlog'; Write-Text $f ([IO.File]::ReadAllText($f).Replace("`r`n","`n").Replace('.- [ ] ',".`n- [ ] "))
 & .claude/skills/task-board/task-board.ps1 move -Id $id -To Doing | Out-Null }
$gates='- Gates: every member this task changed is at 100% line and branch coverage, complexity at most 10, CRAP at most 30. Measured in {0}.'
$e2e='- End to end on Windows, against loopback servers, an SSH server and a WireGuard peer built from the test code, rerun after the rebase. Not run on Linux.'
$notes=@{
 'BL-7239'=@("- Fixed in $C39 (ADR-1827). Cause: the connector handed an ``https://`` proxy the origin's TLS provider. ``ForwardProxyAwareTlsProvider`` now gives it the one built from the ``--proxy-*`` options; ``--named-pipe`` and ``--vsock`` use it too.",
  '- Measured, preview.30 -> now, the same for `--ssh-jump` and `--wireguard`: `--proxy-cacert ca.pem` exit 60 -> 200; `-k` 200 -> exit 60; `--proxy-insecure` exit 60 -> 200. Each now equals the run without a tunnel.',
  $e2e, ($gates -f 'the Curl.Console, Curl.Engine, Curl.Networking, NamedPipe and VirtualMachineSocket libraries'))
 'BL-7238'=@("- Fixed in $C38 (ADR-1828). Cause: ``--dane`` built its own dialers. The host now lends the checks the group's tunnel, and a lookup the tunnel cannot carry fails the transfer with exit 60.",
  '- `--ssh-jump`: preview.30 asked the resolver by UDP directly; now the query arrives through the jump host over TCP, and SERVFAIL ends with exit 60. `--wireguard`: the query reaches the resolver from the peer, over UDP, and SERVFAIL ends with exit 60; `--dane 1.1.1.1 https://ripe.net/` succeeds through the peer.',
  '- A `--doh-url` or `--dns-over-tls` server asked only for the jump host''s own name is judged before the tunnel is open, so with `--dane` that lookup is refused (exit 6) and nothing is sent.',
  '- `--dns-over-tls`, `--dns-over-quic`, `--odoh-proxy` and `--doh-url`: with `--wireguard` exit 2 naming both options, as before; with `--ssh-jump` still unused, which the options'' help now says.',
  '- Not measured: a successful `--dane` through `--ssh-jump` against a DNSSEC-signed host; the loopback jump server opens no channel to the internet.',
  $e2e, ($gates -f 'Curl.Api, Curl.Console, Curl.Engine, Extension.Abstractions, Dane, EncryptedDns, ObliviousDoh, QuicMigration, SshJump and WireGuard'))
 'BL-7240'=@("- Fixed in $C40 (ADR-1829). Under a tunnel the FTP listener refuses before it listens, so no ``EPRT`` or ``PORT`` is sent.",
  '- Measured: `--ssh-jump` and `--wireguard` with `-P 127.0.0.1` end with exit 30 and `--ssh-jump cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel` (or `--wireguard`); the server log stops at `PWD`. preview.30 sent `EPRT |1|127.0.0.1|51691|`. Passive mode still works under both.',
  $e2e, ($gates -f 'Curl.Api, Curl.Console, Curl.Engine, Extension.Abstractions, SshJump, WireGuard, Ftp and Protocol.Abstractions (there the script also lists two members in files this task did not touch)')) }
foreach($id in $notes.Keys){ $f=PathOf $id 'Doing'; $x=[IO.File]::ReadAllText($f).Replace("`r`n","`n").Replace('- [ ] ','- [x] ')
 Write-Text $f $x.Replace("## Notes`n`n","## Notes`n`n$($notes[$id] -join "`n")`n`n") }
$gate='- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).'; $unit='- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.'
$new=@(
 @{ t='Share one WireGuard tunnel between the connections of a --wireguard run'; p='Normal'; x=@('Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel/')
  g='The connections of one `--wireguard` run use one handshake and one session with the peer.'
  c="Found in BL-7238 and BL-7240. Measured on 2026-12-23 on Windows against a loopback peer: every connection makes its own handshake with the same key. One ``ftp://`` passive download made 2, and one ``--dane 1.1.1.1 https://ripe.net/`` made 17.`n`nOnly read, not measured: a real peer keeps one endpoint and one current session per key, so a later handshake should displace the earlier one and may stall the first connection (FTP data beside control, a DANE lookup during the connect, ``-Z``). The loopback peer keeps a session per UDP endpoint, so it hides this. Measure against a real WireGuard peer first."
  a='- [ ] A passive FTP download, a `--dane` transfer and a `-Z` run each make one handshake with the peer, apart from rekeying.','- [ ] The same runs finish against a real WireGuard peer.' },
 @{ t='Offer HTTP/2 to an https:// proxy under --ssh-jump and --wireguard when --proxy-http2 is given'; p='Low'; x='Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpConnector.cs','Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel/WireGuardConnector.cs'
  g='`--proxy-http2` with an `https://` forward proxy behaves under a tunnel as it does without one, or is refused by name.'
  c='Found in BL-7239 by reading the code, not measured: the tunnel connectors offer the proxy no ALPN, so `--proxy-http2` would be ignored. Measure it with and without a tunnel first, and close the task if they agree.'
  a=@('- [ ] The ALPN names the proxy is offered, and the HTTP version used with it, are the same with a tunnel as without one, or the option is refused with a message that names it.') })
foreach($t in $new){
 $o=& .claude/skills/task-board/task-board.ps1 new -Title $t.t -Priority $t.p -Pipeline feature -Touches $t.x 2>&1 | Out-String; $o.Trim()
 $id=[regex]::Match($o,'BL-\d+').Value; $f=PathOf $id 'Backlog'
 $x=[IO.File]::ReadAllText($f).Replace("`r`n","`n"); $head=$x.Substring(0,$x.IndexOf('## Goal')); $log=$x.Substring($x.IndexOf('## Log'))
 Write-Text $f ($head+"## Goal`n`n$($t.g)`n`n## Context`n`n$($t.c)`n`n## Acceptance criteria`n`n$((@($t.a)+$unit+$gate) -join "`n")`n`n## Notes`n`n"+$log) }
git status --short
