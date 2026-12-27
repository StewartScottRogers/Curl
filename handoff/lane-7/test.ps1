param([string]$Projects,[string]$Libraries='',[string]$Name='a')
$s=$PSScriptRoot; $res="$s\cov-$Name"; if(Test-Path $res){Remove-Item $res -Recurse -Force}; $bad=$false
foreach($p in $Projects -split ','){ $l=Split-Path $p -Leaf
 $o=dotnet test $p --no-build --filter 'TestCategory!=Integration' --results-directory "$res\$l" '--collect:Code Coverage;Format=cobertura' 2>&1 | % {"$_"}; $x=$LASTEXITCODE
 $o | ? {$_ -match '^\s+Failed |^(Passed|Failed)!|crash'} | select -First 25
 if($x){ $bad=$true; "FAILED $l"; $o | Set-Content "$s\fail-$l.txt" } }
foreach($l in ($Libraries -split ',' | ? {$_})){ powershell -NoProfile -File Measure-CodeQuality.ps1 -SkipTestRun -ResultsDirectory $res -Library $l -ReportPath "$s\q-$l.md" *> "$s\q-$l.log"; "gate $l exit $LASTEXITCODE" }
if($bad){exit 1}; 'ALL OK'
