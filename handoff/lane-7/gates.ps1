$s=$PSScriptRoot
foreach($l in 'Curl.Extension.ObliviousDoh.UnitLibrary','Curl.Extension.QuicMigration.UnitLibrary','Curl.Extension.SshJump.UnitLibrary','Curl.Extension.VirtualMachineSocket.UnitLibrary','Curl.Extension.WireGuard.UnitLibrary','Curl.Original.Protocol.Ftp.UnitLibrary','Curl.Engine.UnitLibrary','Curl.Networking.UnitLibrary','Curl.Console'){
 powershell -NoProfile -File Measure-CodeQuality.ps1 -SkipTestRun -ResultsDirectory "$s\cov-r" -Library $l -ReportPath "$s\q-$l.md" *> "$s\q-$l.log"; "gate $l exit $LASTEXITCODE" }
