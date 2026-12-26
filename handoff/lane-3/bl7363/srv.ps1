param([int]$Port, [string]$Cases)
Add-Type -Path (Join-Path $PSScriptRoot 'Srv.cs')
[Srv]::Run($Port, $Cases)
