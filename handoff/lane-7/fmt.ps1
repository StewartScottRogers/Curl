$files = git diff --name-only e5e3333aa4 HEAD -- '*.cs'
$by = $files | Group-Object { $p = Split-Path $_; while (-not (Get-ChildItem $p -Filter *.csproj -EA Ignore)) { $p = Split-Path $p }; $p }
foreach($g in $by){ $o = dotnet format (Get-ChildItem $g.Name -Filter *.csproj)[0].FullName --no-restore --verify-no-changes --include $g.Group 2>&1; "format $($g.Name) ($($g.Count) files) exit $LASTEXITCODE"; if($LASTEXITCODE){ $o | select -First 8 } }
foreach($p in 'handoff/lane-7/servers','handoff/lane-7/wgpeer'){ $o = dotnet build $p -c Release -m:2 -nologo -v q 2>&1; "build $p exit $LASTEXITCODE"; if($LASTEXITCODE){ $o | ? {"$_" -match 'error'} | select -First 8 } }
