Set-Location $PSScriptRoot
$ref='C:/Users/Stewart Rogers/AppData/Local/Curl/reference/curl-8.24.0/curl-8.24.0_1-win64-mingw/bin/curl.exe'; $ours=(Resolve-Path ../lx1/wcurl/curl.exe).Path
foreach($m in 'E e.txt','T c7.txt','E c7.txt','T t.txt','D t.txt'){ $a,$c=$m -split ' '; "== windows $m"
 $r=@(./win.ps1 $a $c $ref 27100); $r | Set-Content "r.$a-$c-win"; $o=@(./win.ps1 $a $c $ours 27300); $o | Set-Content "c.$a-$c-win"
 $short={ param($x) $f=$x -split ' \| '; "$($f[0]) | $($f[1]) | $($f[2] -replace ' up=.*','')" }
 $r1=@($r | Where-Object { $_ -like 'h1*' } | ForEach-Object { & $short $_ }); $o1=@($o | Where-Object { $_ -like 'h1*' } | ForEach-Object { & $short $_ })
 $diff=0; for($i=0;$i -lt $r1.Count;$i++){ if($r1[$i] -ne $o1[$i]){ $diff++; "curl: $($r1[$i])"; "Curl: $($o1[$i])" } }; "$($r1.Count) rows, $diff differ" }
'WIN DONE'
