using System.Diagnostics;

namespace Curl.Conformance;

[TestClass]
public sealed class TemporaryProbeTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task Probe_ProcessPriorities()
    {
        const string script = """
            $ErrorActionPreference = 'SilentlyContinue'
            foreach ($round in 1..5) {
              $before = @{}; Get-Process | ForEach-Object { $before[$_.Id] = $_.CPU }
              Start-Sleep -Seconds 4
              $cim = @{}; Get-CimInstance Win32_Process | ForEach-Object { $cim[[int]$_.ProcessId] = $_ }
              "== round $round $(Get-Date -Format o)"
              Get-Process | ForEach-Object { [pscustomobject]@{ P = $_; Used = [double]$_.CPU - [double]$before[$_.Id] } } |
                Sort-Object Used -Descending | Where-Object { $_.Used -gt 0.2 -or $_.P.Name -match 'dotnet|testhost|Runner|Hosted|MsMpEng|MSBuild|VBCS|pwsh|provjobd' } | ForEach-Object {
                  $c = $cim[$_.P.Id]; $line = "$($c.CommandLine)"; if ($line.Length -gt 160) { $line = $line.Substring($line.Length - 160) }
                  "{0} {1} parent={2} base={3} class={4} used={5:N1} {6}" -f $_.P.Id, $_.P.Name, $c.ParentProcessId, $c.Priority, $_.P.PriorityClass, $_.Used, $line
                }
              Start-Sleep -Seconds 12
            }
            """;
        ProcessStartInfo start = new("pwsh") { RedirectStandardOutput = true };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add(script);
        using Process process = Process.Start(start)!;
        string listing = await process.StandardOutput.ReadToEndAsync();
        TestContext.DisplayMessage(MessageLevel.Warning, "PROBE7535\n" + listing);
    }
}
