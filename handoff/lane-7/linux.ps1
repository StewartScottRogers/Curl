Set-Location Z:/repos/Curl.lanes/lane-7; $env:GIT_DIR=$null; $s=$PSScriptRoot
$o=dotnet publish Hosts/Curl/Curl.Console -r linux-x64 --self-contained -p:PublishAot=false -p:PublishTrimmed=false -p:PublishSingleFile=false -m:2 -nologo -v q -o "$s\lin-curl" 2>&1 | % {"$_"}; "publish curl $LASTEXITCODE"; $o | ? {$_ -match 'error'} | select -Unique -First 8
$o=dotnet publish "$s\mock\mock.csproj" -r linux-x64 --self-contained -m:2 -nologo -v q -o "$s\lin-mock" 2>&1; "publish mock $LASTEXITCODE"; $o | ? {$_ -match 'error'} | select -Unique -First 8
foreach($p in 'servers','wgpeer'){ $o=dotnet build "$s\$p" -c Release -m:2 -nologo -v q 2>&1; "build $p $LASTEXITCODE"; $o | ? {$_ -match 'error'} | select -Unique -First 8 }
$o=dotnet build Hosts/Curl/Curl.Console -m:2 -nologo -v q 2>&1; "rebuild $LASTEXITCODE"
