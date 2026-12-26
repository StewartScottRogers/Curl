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
 foreach($m in @(@('direct',@(),'127.0.0.1'),@('jump',$J,'127.0.0.1'),@('wg',$W,'10.66.0.1'))){ $n=$m[0]; $o=$m[1]; $h=$m[2]; $P="https://${h}:$($B+4)"; $U="http://${h}:$($B+2)/res"
  Run "$n proxy-cacert only" ($o+$pc+@('-x',$P,$U)); Run "$n -k only" ($o+@('-k','-x',$P,$U)); Run "$n proxy-insecure only" ($o+@('--proxy-insecure','-x',$P,$U))
  Run "$n ftp passive" ($o+"ftp://${h}:$($B+6)/f"); Run "$n ftp -P" ($o+@('-P','127.0.0.1',"ftp://${h}:$($B+6)/f"))
  Run "$n dane SERVFAIL resolver" ($o+$ca+@('--dane',"${h}:$($B+9)",$(if($n -eq 'wg'){'https://ripe.net/'}else{$T}),'-o',"$log.out"))
  Run "$n dane real" ($o+@('--dane','1.1.1.1','https://ripe.net/','-o',"$log.out")) }
 Run 'jump dane + doh-url' ($J+$ca+@('--dane',"127.0.0.1:$($B+9)",'--doh-url',"https://127.0.0.1:$($B+4)/dns-query",$T))
 $JN=@('--knownhosts',"$log.kh",'--ssh-jump',"curltest:curltest-password@localhost.example:$B")
 Run 'jump named + dane + doh-url' ($JN+$ca+@('--dane',"127.0.0.1:$($B+9)",'--doh-url',"https://localhost:$($B+4)/dns-query",$T))
 foreach($d in @('--dns-over-tls',"127.0.0.1:$($B+9)"),@('--dns-over-quic',"127.0.0.1:$($B+9)"),@('--doh-url',"https://127.0.0.1:$($B+4)/q"),@('--odoh-proxy',"https://127.0.0.1:$($B+4)/p",'--odoh-target',"https://127.0.0.1:$($B+4)/t")){ Run "wg $($d[0])" ($W+$d+'http://10.66.0.1/'); Run "jump $($d[0])" ($J+$d+$ca+$T) }
} finally { Stop-Process -Id $srv.Id,$wg.Id -Force -EA Ignore }
