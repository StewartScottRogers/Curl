$s=$PSScriptRoot; $out="$s\after.txt"; Set-Content $out "start $(Get-Date -Format HH:mm)"
function Say { process { Add-Content $out "$_"; $_ } }
$t='Transfer/Networking/Curl.Networking.UnitTests','Transfer/Engine/Curl.Engine.UnitTests','Hosts/Curl/Curl.Console.UnitTests','Hosts/Api/Curl.Api.UnitTests','Extended/Abstractions/Curl.Extension.Abstractions.UnitTests','Extended/Features/Dane/Curl.Extension.Dane.UnitTests','Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitTests','Extended/Features/SshJump/Curl.Extension.SshJump.UnitTests','Extended/Composition/Curl.Extension.Composition.UnitTests','Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests','Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests','Conformance/Extended/Curl.Conformance.Extended.UnitTests'
foreach($p in $t){ $o=dotnet build $p -m:2 -warnaserror -nologo -v q 2>&1; if($LASTEXITCODE){ "FAILED $p" | Say; $o | ? {"$_" -match 'error'} | select -Unique -First 8 | Say; exit 1 }; "ok $p" | Say }
pwsh -NoProfile -File "$s\test.ps1" -Projects ($t -join ',') -Name after | Say
'END' | Say
