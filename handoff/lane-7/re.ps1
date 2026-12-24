foreach($p in 'Hosts/Curl/Curl.Console.UnitTests','Hosts/Api/Curl.Api.UnitTests'){ $o=dotnet build $p -m:2 -warnaserror -nologo -v q 2>&1; "build $p exit $LASTEXITCODE"; if($LASTEXITCODE){ $o | select -Last 8; exit 1 } }
& $PSScriptRoot/test.ps1 -Name r2 -Projects 'Hosts/Curl/Curl.Console.UnitTests'
powershell -NoProfile -File Measure-CodeQuality.ps1 -SkipTestRun -ResultsDirectory "$PSScriptRoot/cov-r" -Library Curl.Api -ReportPath "$PSScriptRoot/q-Curl.Api.md" *> "$PSScriptRoot/q-Curl.Api.log"; "gate Curl.Api exit $LASTEXITCODE"
