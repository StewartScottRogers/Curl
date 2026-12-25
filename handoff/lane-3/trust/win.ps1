param($c); Set-Location $PSScriptRoot
function Q([string[]]$a){ $r=foreach($t in 'public=https://cloudflare-quic.com/','A=https://localhost:5201/','C=https://localhost:5203/'){ $n,$u=$t -split '=',2; & $c -q -4 -s -o NUL -m 8 --http3-only @a $u 2>$null; "$n=$LASTEXITCODE" }; "$($a -join ' ') => $($r -join ' ')" }
Q @(); Q '--ca-native'; Q '--cacert','rootC.pem'; Q '--cacert','rootC.pem','--ca-native'; Q '--capath','capathC'; Q '--capath','capathC','--ca-native'
Q '--cacert','rootC.pem','--capath','emptydir','--ca-native'; Q '--cacert','rootA.pem','--capath','capathC','--ca-native'; Q '--cacert','bad.pem','--ca-native'; Q '--capath','missing','--ca-native'
Q '--cacert','rootC.pem','--ca-native','--crlfile','rootC.crl'; Q '--ca-native','--crlfile','rootC.crl'; Q '--cacert','rootC.pem','--ca-native','--pinnedpubkey','sha256//AAAA'
$env:CURL_CA_BUNDLE='rootC.pem'; 'CURL_CA_BUNDLE'; Q @(); Q '--ca-native'; $env:CURL_CA_BUNDLE=$null
'verify result'; & $c -q -4 -s -o NUL -m 8 --http3-only -w '%{ssl_verify_result} %{exitcode} %{errormsg}\n' --cacert rootC.pem --ca-native https://localhost:5201/
& $c -q -4 -sv -o NUL -m 8 --http3-only --cacert rootC.pem --capath capathC --ca-native https://localhost:5203/ 2>&1 | %{"$_"} | ?{$_ -match 'Trust|CA|Native|ertif|verif'}
'--- refused -v'; & $c -q -4 -sv -o NUL -m 8 --http3-only --cacert rootC.pem --ca-native https://localhost:5201/ 2>&1 | %{"$_"} | select -Last 14
foreach($h in 'expired','self-signed','untrusted-root','revoked','wrong.host'){ }