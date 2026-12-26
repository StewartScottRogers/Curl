param([string]$Curl,[string]$Tag,[int]$B=47700)
$s=$PSScriptRoot; $log="$s\e2e-$Tag.log"; Remove-Item "$log*" -Force -EA Ignore
foreach($v in 'http_proxy','https_proxy','HTTPS_PROXY','ALL_PROXY','all_proxy','NO_PROXY','no_proxy'){ Remove-Item "env:$v" -EA Ignore }
$srv=Start-Process dotnet -ArgumentList "`"$s\servers\bin\Release\net10.0\Curl.Extension.SshJump.UnitTests.dll`"","`"$log`"",$B -PassThru -WindowStyle Hidden -RedirectStandardError "$log.err"
$wg=Start-Process dotnet -ArgumentList "`"$s\wgpeer\bin\Release\net10.0\Curl.Extension.WireGuard.UnitTests.dll`"",($B+20),"`"$log.wg`"","`"$log.peer`"" -PassThru -WindowStyle Hidden -RedirectStandardError "$log.wgerr"
try {
 $n=0; while(-not ((Test-Path $log) -and (Get-Content $log -Raw) -match 'ready' -and (Test-Path "$log.peer")) -and $n++ -lt 100){ Start-Sleep -Milliseconds 200 }
 $J=@('--knownhosts',"$log.kh",'--ssh-jump',"curltest:curltest-password@127.0.0.1:$B"); $W=@('--wireguard',"$log.wg")
 $pc=@('--proxy-cacert',"$log.ca.pem"); $ca=@('--cacert',"$log.ca.pem"); $R="http://127.0.0.1:$($B+2)/res"; $T="https://localhost:$($B+4)/x"
 function Run($name,[string[]]$a){ $b1=@(Get-Content $log).Count; $b2=@(Get-Content "$log.peer").Count
  $sw=[Diagnostics.Stopwatch]::StartNew(); $o=& $Curl -q -sS -m 25 @a -w '[%{http_code} v%{http_version}]' 2>&1 | % {"$_"}; $x=$LASTEXITCODE; Start-Sleep -Milliseconds 200
  $t=($o -join ' | '); "== $name"; "   exit $x in $([int]$sw.ElapsedMilliseconds) ms: $($t.Substring([Math]::Max(0,$t.Length-330)))"; Get-Content $log | select -Skip $b1 | % { "   log $_" }; Get-Content "$log.peer" | select -Skip $b2 | group | % { "   peer $($_.Name) x$($_.Count)" } }
 Run 'wg dane local resolver' ($W+@('--dane',"10.66.0.1:$($B+9)",'https://ripe.net/','-o',"$log.out"))
} finally { Stop-Process -Id $srv.Id,$wg.Id -Force -EA Ignore }

