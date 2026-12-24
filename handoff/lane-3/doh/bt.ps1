param([string[]]$Projects,[switch]$NoTest)
Set-Location Z:\repos\Curl.lanes\lane-3
if($Projects -contains 'Transfer/Engine/Curl.Engine.UnitTests'){$Projects+='Security/Tls/Curl.Tls.UnitTests','Transfer/Networking/Curl.Networking.UnitTests'}
foreach($p in $Projects){ $n=Split-Path $p -Leaf
 $o=dotnet build $p -m:2 -warnaserror 2>&1; $o | Set-Content "<home>\AppData\Local\Temp\claude\s\451670684289\scratchpad\lane3b\build-$n.log"
 "BUILD $n exit $LASTEXITCODE"; $o | ?{ $_ -match 'error' } | select -Unique -First 12
 if($LASTEXITCODE -eq 0 -and -not $NoTest){ $t=dotnet test $p --no-build --filter "TestCategory!=Integration" 2>&1; $t | Set-Content "<home>\AppData\Local\Temp\claude\s\451670684289\scratchpad\lane3b\test-$n.log"; "TEST $n exit $LASTEXITCODE"; $t | ?{ $_ -match '^\s*failed |total:|failed:|succeeded:|Passed!|Failed!' } | select -First 25 } }
