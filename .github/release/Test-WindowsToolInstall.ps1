<#
.SYNOPSIS
  Fails when the Windows install of the Surly.Curl tool changes or runs any of its arguments.

.DESCRIPTION
  Installs Surly.Curl from -PackageDirectory into a temporary folder, as `dotnet tool install`
  does for a user, and checks that the install is curl.exe and not the batch file curl.cmd, whose
  arguments cmd.exe would parse again (BL-6739, ADR-1637). Then it sends arguments that cmd.exe
  would change or run to a loopback server that answers with the request it got, and compares.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageDirectory,
    [Parameter(Mandatory)][string]$Version
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$work = Join-Path ([IO.Path]::GetTempPath()) ("curl-tool-" + [guid]::NewGuid().ToString('N'))
$tools = Join-Path $work 'tools'
New-Item -ItemType Directory -Path $work | Out-Null
$server = $null
$previousPackages = $env:NUGET_PACKAGES
try {
    # A configuration of its own, so the install can only come from -PackageDirectory.
    $source = (Resolve-Path -LiteralPath $PackageDirectory).Path
    $config = Join-Path $work 'nuget.config'
    Set-Content -LiteralPath $config -Value "<configuration><packageSources><clear /><add key=`"packed`" value=`"$source`" /></packageSources></configuration>"
    $env:NUGET_PACKAGES = Join-Path $work 'packages'
    dotnet tool install Surly.Curl --version $Version --tool-path $tools --configfile $config
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool install failed' }
    if (Test-Path (Join-Path $tools 'curl.cmd')) { throw 'the install is the batch file curl.cmd' }
    $curl = Join-Path $tools 'curl.exe'
    if (-not (Test-Path $curl)) { throw 'the install has no curl.exe' }

    $probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $probe.Start(); $port = $probe.LocalEndpoint.Port; $probe.Stop()
    $base = "http://127.0.0.1:$port/"
    $server = [Net.HttpListener]::new()
    $server.Prefixes.Add($base)
    $server.Start()
    $answering = Start-ThreadJob -ArgumentList $server -ScriptBlock {
        param($server)
        while ($server.IsListening) {
            try { $context = $server.GetContext() } catch { return }
            $body = [IO.StreamReader]::new($context.Request.InputStream).ReadToEnd()
            $bytes = [Text.Encoding]::UTF8.GetBytes("$($context.Request.HttpMethod) $($context.Request.RawUrl) $body|")
            $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
            $context.Response.Close()
        }
    }

    $cases = @(
        @{ Arguments = @("$base`?a=1&ver"); Expected = 'GET /?a=1&ver |' }
        @{ Arguments = @("$base`?a=1&b=2"); Expected = 'GET /?a=1&b=2 |' }
        @{ Arguments = @("$base`?a=%OS%"); Expected = 'GET /?a=%OS% |' }
        @{ Arguments = @("$base`?a^b"); Expected = 'GET /?a^b |' }
        @{ Arguments = @('-d', 'x=1&ver', $base); Expected = 'POST / x=1&ver|' }
    )
    $problems = @(foreach ($case in $cases) {
        $arguments = $case.Arguments
        $answer = (& $curl -sS -m 20 @arguments 2>&1 | Out-String).Trim()
        if ($LASTEXITCODE -ne 0 -or $answer -cne $case.Expected) { "curl $arguments gave exit $LASTEXITCODE and '$answer', not '$($case.Expected)'" }
    })
    if ($problems.Count -gt 0) { throw ($problems -join "`n") }
    Write-Host "The installed curl.exe passes all $($cases.Count) arguments on unchanged"
}
finally {
    $env:NUGET_PACKAGES = $previousPackages
    if ($server) { $server.Close() }
    if ($answering) { $answering | Wait-Job -Timeout 5 | Out-Null; $answering | Remove-Job -Force }
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
