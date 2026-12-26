Set-Location $PSScriptRoot
$ref='C:/Users/Stewart Rogers/AppData/Local/Curl/reference/curl-8.24.0/curl-8.24.0_1-win64-mingw/bin/curl.exe'; $ours=(Resolve-Path ../lx1/wcurl/curl.exe).Path
foreach($m in 'D','T'){ foreach($c in @('curl 8.24.0',$ref),@('Curl',$ours)){ "== $m $($c[0])"; ./winr.ps1 $m race.txt $c[1] 27500 | Where-Object { $_ -like 'h1*' } | ForEach-Object { $f=$_ -split ' \| '; "$($f[0]) -> $($f[1]) $($f[2] -replace '\[.*','')" } | Group-Object | Sort-Object Name | ForEach-Object { "$($_.Count)x $($_.Name)" } } }
