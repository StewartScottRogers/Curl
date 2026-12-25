<#
.SYNOPSIS
    Breaks one library's code on purpose, one small change at a time, and reports which
    changes its tests notice.

.DESCRIPTION
    Mutation testing for the quality auditor (BL-1009, ADR-0267), with no package: PowerShell
    over git and dotnet. For -Library Curl.<Area>.UnitLibrary it checks out -Commit in a
    throwaway worktree, <repo>.audit\mutation-<stamp> beside the repository, builds and tests
    the library's twin Curl.<Area>.UnitTests once unmutated (the baseline), then for each of
    up to -MaxMutants sampled sites applies one operator change, rebuilds the twin and runs
    its fast tests. The worktree is removed at the end, even on failure, so the checkout it
    is run from is never touched. If the baseline does not build and pass, it stops, writes
    no mutants, and exits 2.

    Sites: each line of each .cs file in the library (not obj/ or bin/), skipping comment
    lines, using and namespace lines, attributes and preprocessor lines, and never inside a
    string or char literal or a trailing // comment. Operators, one mutant per occurrence:

        ==  -> !=      !=  -> ==      ' < ' -> ' <= '   ' > ' -> ' >= '
        ' <= ' -> ' < '               ' >= ' -> ' > '   &&  -> ||      ||  -> &&
        '+ 1' -> '- 1'  '- 1' -> '+ 1' (not followed by a digit)
        true -> false  false -> true  (whole words, but never the one inside
                                       ConfigureAwait(...), an equivalent mutant)
                                                            !(  -> (

    The spaces around < and > keep generics such as List<int> out. The sites are sorted by
    file, line and column, then -MaxMutants are sampled with System.Random(-Seed), so the same
    commit and seed always give the same sites.

    Outcomes, per mutant:
        killed      the build succeeded and at least one test failed, or a process of the
                    test run passed -MaxMemoryGB and the run was stopped (reason: memory limit)
        survived    the build succeeded and every test passed: the tests did not notice
        timedOut    the tests ran past -TimeoutSeconds (counted as killed)
        stillborn   the mutant did not build (not counted)

    score = (killed + timedOut) / (killed + timedOut + survived), or null with no counted
    mutant. The twin is built with -p:TreatWarningsAsErrors=false, so an analyzer warning a
    mutant causes does not make it stillborn and hide it.

    Each mutant names its member: the method, constructor, property or field whose declaration
    is the nearest one above the site (a line with a C# modifier such as public or private
    followed by a name and "(", "{", "=>" or "="), or "-" when there is none. A surviving-mutant
    finding's key is built from it (Quality.md, ADR-0422).

    Targeted mode (-Site): instead of sampling, mutate exactly one site and report its outcome,
    so a finding's reproduction is the one mutant it names (ADR-0422). The site is
    <library-relative or repository-relative file>:<line>[:<operator>]. With no operator, the
    line's first site is used. When the line holds no site with that operator - lines move
    between commits - the nearest line with one inside the same member (-Member, else the member
    found at the given line) is used, and resolvedLine says which. When there is none, outcome
    is site-missing and no mutant runs. The JSON then also carries site, resolvedLine and
    outcome.

    -ExcludeBaselineFailures: when the unmutated tests fail, record the failing tests (from a
    trx log), rerun the baseline without them, and, if that passes, run every mutant without
    them too; their names are in excludedTests. One red test elsewhere in the twin then no
    longer stops the run. A baseline that does not build still stops it.

.PARAMETER Library
    The library to mutate, e.g. Curl.Original.Protocol.Dict.UnitLibrary. Its tests are the same name
    with .UnitTests.

.PARAMETER Commit
    The commit to check out. Default HEAD.

.PARAMETER MaxMutants
    How many sites to sample. Default 50.

.PARAMETER Seed
    The sampling seed. Default 0.

.PARAMETER TimeoutSeconds
    The limit for one test run. Default 600.

.PARAMETER MaxMemoryGB
    The memory limit for one test run: its process tree is read about once a second, and the run
    is stopped once any process in it holds a working set past this many GB; a mutant stopped so
    is killed, with reason "memory limit", and an unmutated baseline stopped so fails. 0 turns the
    watch off. Default 8 (BL-4827: a mutant's testhost took 80 GB of the machine in 4 minutes).

.PARAMETER OutFile
    Write the JSON result here as well as to standard output.

.PARAMETER Site
    Targeted mode: <file>:<line>[:<operator>], e.g.
    Transfer/Networking/Curl.Networking.UnitLibrary/TcpPendingConnection.cs:77:true. -Library may be left out: it
    is the file's first folder.

.PARAMETER Member
    Targeted mode: the member the site is in, used to find the site again when its line moved.

.PARAMETER ExcludeBaselineFailures
    Leave out the tests that already fail unmutated, instead of stopping.

.PARAMETER DrawLibraries
    Draw mode: print, as a JSON array, this many libraries drawn with System.Random(-Seed) from
    every Curl.*.UnitLibrary under -Root that has a .UnitTests twin (sorted by name, less
    -Except), and exit without mutating anything. The quality auditor mutates these beside the
    most-changed libraries, so over audits every library is reached, not only those the factory
    changed most (PD-001 and PD-003 sat in Core and Gopher while Engine, Networking and LibTest
    were mutated, audits of 2026-10 and 2026-11).

.PARAMETER Except
    Draw mode: libraries never to draw, e.g. the ones already chosen as most changed.

.PARAMETER Root
    Draw mode: the tree whose libraries are drawn. Default: the repository holding this script.

.PARAMETER SelfTest
    Check the site finder, the operators, the member finder, site resolution, the test filter,
    the baseline-failure path, the library draw, the memory limit (a stand-in whose child
    allocates past it) and the timeout stop (a stand-in that sleeps past its limit, with a kill
    step that throws and one that does nothing, BL-5593) on samples, print PASS or FAIL per
    case, and exit.

.OUTPUTS
    JSON: { library, commit, seed, baselineMs, excludedTests, mutants: [ { file, line, member,
    operator, original, mutated, outcome, ms, and reason "memory limit" on a mutant stopped at
    -MaxMemoryGB } ], killed, survived, timedOut, stillborn, score },
    and on a failed baseline also baselineError; with -Site also site, resolvedLine, outcome.

.EXAMPLE
    powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Library Curl.Original.Protocol.Dict.UnitLibrary -MaxMutants 5 -Seed 1 -OutFile $env:TEMP\dict.json
.EXAMPLE
    powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Networking/Curl.Networking.UnitLibrary/TcpPendingConnection.cs:77:true -ExcludeBaselineFailures -TimeoutSeconds 300
.EXAMPLE
    powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -DrawLibraries 3 -Seed 41 -Except Curl.Engine.UnitLibrary,Curl.Networking.UnitLibrary
#>
param(
    [string]$Library,
    [string]$Commit = 'HEAD',
    [int]$MaxMutants = 50,
    [int]$Seed = 0,
    [int]$TimeoutSeconds = 600,
    [double]$MaxMemoryGB = 8,
    [string]$OutFile,
    [string]$Site,
    [string]$Member,
    [switch]$ExcludeBaselineFailures,
    [int]$DrawLibraries = 0,
    [string[]]$Except = @(),
    [string]$Root,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

$Operators = @(
    @{ Name = '=='; Pattern = '=='; To = '!=' },
    @{ Name = '!='; Pattern = '!='; To = '==' },
    @{ Name = '<'; Pattern = ' < '; To = ' <= ' },
    @{ Name = '>'; Pattern = ' > '; To = ' >= ' },
    @{ Name = '<='; Pattern = ' <= '; To = ' < ' },
    @{ Name = '>='; Pattern = ' >= '; To = ' > ' },
    @{ Name = '&&'; Pattern = '&&'; To = '||' },
    @{ Name = '||'; Pattern = '\|\|'; To = '&&' },
    @{ Name = '+1'; Pattern = '\+ 1(?!\d)'; To = '- 1' },
    @{ Name = '-1'; Pattern = '- 1(?!\d)'; To = '+ 1' },
    @{ Name = 'true'; Pattern = '\btrue\b'; To = 'false' },
    @{ Name = 'false'; Pattern = '\bfalse\b'; To = 'true' },
    @{ Name = '!('; Pattern = '!\('; To = '(' }
)
# Literal patterns are regex-escaped once here; the rest are already regexes.
foreach ($op in $Operators) {
    if ($op.Name -in '==', '!=', '<', '>', '<=', '>=', '&&') { $op.Pattern = [regex]::Escape($op.Pattern) }
}

function Get-MaskedLine([string]$Line) {
    # The line with every string and char literal's text, and any trailing // comment,
    # replaced by spaces, so operators are only found in code. Lengths are kept, so a match
    # index in the masked line is the same column in the real one.
    $chars = $Line.ToCharArray()
    $i = 0
    while ($i -lt $chars.Length) {
        $c = $chars[$i]
        if ($c -eq '/' -and $i + 1 -lt $chars.Length -and $chars[$i + 1] -eq '/') {
            for ($j = $i; $j -lt $chars.Length; $j++) { $chars[$j] = ' ' }
            break
        }
        if ($c -eq '"') {
            $verbatim = ($i -gt 0 -and $chars[$i - 1] -eq '@') -or ($i -gt 1 -and $chars[$i - 1] -eq '$' -and $chars[$i - 2] -eq '@') -or ($i -gt 1 -and $chars[$i - 1] -eq '@' -and $chars[$i - 2] -eq '$')
            $j = $i + 1
            while ($j -lt $chars.Length) {
                if (-not $verbatim -and $chars[$j] -eq '\') { $chars[$j] = ' '; if ($j + 1 -lt $chars.Length) { $chars[$j + 1] = ' ' }; $j += 2; continue }
                if ($chars[$j] -eq '"') {
                    if ($verbatim -and $j + 1 -lt $chars.Length -and $chars[$j + 1] -eq '"') { $chars[$j] = ' '; $chars[$j + 1] = ' '; $j += 2; continue }
                    break
                }
                $chars[$j] = ' '
                $j++
            }
            $i = $j + 1
            continue
        }
        if ($c -eq "'") {
            $j = $i + 1
            while ($j -lt $chars.Length -and $chars[$j] -ne "'") {
                if ($chars[$j] -eq '\') { $chars[$j] = ' '; $j++ }
                if ($j -lt $chars.Length) { $chars[$j] = ' ' }
                $j++
            }
            $i = $j + 1
            continue
        }
        $i++
    }
    return -join $chars
}

function Test-SkippedLine([string]$Line) {
    $t = $Line.Trim()
    return ($t -eq '') -or $t.StartsWith('//') -or $t.StartsWith('/*') -or $t.StartsWith('*') -or
        $t.StartsWith('using ') -or $t.StartsWith('namespace ') -or $t.StartsWith('[') -or $t.StartsWith('#')
}

function Get-LineSites([string]$Line) {
    # One site per operator occurrence: its operator, column, the text it matched and the
    # replacement.
    if (Test-SkippedLine $Line) { return @() }
    $masked = Get-MaskedLine $Line
    # The true or false inside ConfigureAwait(...) is never a site: in a console app with no
    # synchronization context flipping it changes nothing, so no test can kill it (BL-1059).
    $equivalent = @([regex]::Matches($masked, 'ConfigureAwait\(\s*(true|false)\s*\)') | ForEach-Object { $_.Groups[1].Index })
    $sites = @()
    foreach ($op in $Operators) {
        foreach ($m in [regex]::Matches($masked, $op.Pattern)) {
            if ($op.Name -in 'true', 'false' -and $equivalent -contains $m.Index) { continue }
            $sites += [pscustomobject]@{ Operator = $op.Name; Column = $m.Index; Original = $m.Value; Mutated = $op.To }
        }
    }
    return @($sites | Sort-Object Column, Operator)
}

function Get-MutatedLine([string]$Line, $Site) {
    return $Line.Substring(0, $Site.Column) + $Site.Mutated + $Line.Substring($Site.Column + $Site.Original.Length)
}

# A member declaration: one or more C# modifiers, then a name followed by "(", "{", "=>" or "=".
# The same rule as Write-AuditFindings.ps1's Get-MemberMap.
$MemberPattern = '^\s*(?:(?:public|private|protected|internal|static|async|override|virtual|sealed|abstract|extern|unsafe|new|partial|readonly|required|file)\s+)+[^=;(){}]*?\b([A-Za-z_]\w*)\s*(?:<[^<>]*(?:<[^<>]*>[^<>]*)*>)?\s*(?:\(|\{|=>|=(?![=>]))'

function Get-MemberMap([string[]]$Lines) {
    # The member each line is in: the nearest declaration at or above it, or '-' above the first.
    $map = New-Object string[] $Lines.Length
    $current = '-'
    for ($i = 0; $i -lt $Lines.Length; $i++) {
        if ($Lines[$i] -match $MemberPattern) { $current = $Matches[1] }
        $map[$i] = $current
    }
    return , $map
}

function Resolve-Site([string[]]$Lines, [int]$Line, [string]$Operator, [string]$Member) {
    # The site -Site names: on its line when that line has one with the operator, otherwise the
    # nearest such line in the same member (lines move between commits), otherwise $null.
    $map = Get-MemberMap $Lines
    $index = $Line - 1
    $inFile = ($index -ge 0) -and ($index -lt $Lines.Length)
    $siteOn = { param([int]$i) @(Get-LineSites $Lines[$i] | Where-Object { (-not $Operator) -or ($_.Operator -ceq $Operator) })[0] }
    if ($inFile) {
        $here = & $siteOn $index
        if ($here) { return [pscustomobject]@{ Index = $index; Site = $here; Member = $map[$index] } }
    }
    $owner = if ($Member) { $Member } elseif ($inFile) { $map[$index] } else { '-' }
    if (-not $Operator -or $owner -eq '-') { return $null }
    $best = $null
    for ($i = 0; $i -lt $Lines.Length; $i++) {
        if ($map[$i] -cne $owner) { continue }
        $candidate = & $siteOn $i
        if ($candidate -and ((-not $best) -or ([math]::Abs($i - $index) -lt [math]::Abs($best.Index - $index)))) {
            $best = [pscustomobject]@{ Index = $i; Site = $candidate; Member = $owner }
        }
    }
    return $best
}

function ConvertTo-FilterValue([string]$Name) {
    # dotnet test --filter escapes these characters with a backslash.
    return [regex]::Replace($Name, '([\\()&|=!~,])', '\$1')
}

function Get-TestFilter([string[]]$Excluded) {
    $filter = 'TestCategory!=Integration'
    foreach ($name in @($Excluded | Where-Object { $_ })) { $filter += '&FullyQualifiedName!=' + (ConvertTo-FilterValue $name) }
    return $filter
}

function Get-FailedTests([string]$TrxPath) {
    # The fully qualified names of the failed tests in a trx log, once each.
    if (-not (Test-Path -LiteralPath $TrxPath)) { return @() }
    [xml]$trx = [IO.File]::ReadAllText($TrxPath)
    $names = @{}
    foreach ($test in @($trx.TestRun.TestDefinitions.UnitTest)) { if ($test) { $names[$test.id] = "$($test.TestMethod.className).$($test.TestMethod.name)" } }
    $failed = @($trx.TestRun.Results.UnitTestResult | Where-Object { $_ -and $_.outcome -eq 'Failed' } | ForEach-Object { $names[$_.testId] })
    return @($failed | Where-Object { $_ } | Sort-Object -Unique)
}

function Invoke-Git([string[]]$Arguments) {
    # Runs git and returns its exit code. Continue, not Stop: git writes progress such as
    # "Preparing worktree" to stderr, which Windows PowerShell 5.1 would otherwise turn into
    # a terminating error.
    $ErrorActionPreference = 'Continue'
    & git @Arguments 2>&1 | Out-Null
    return $LASTEXITCODE
}

function Get-ProcessRows {
    # Every process's id, parent id, start time and working set in bytes. Windows reads
    # Win32_Process, elsewhere ps (rss in KiB), so it runs under 5.1 and pwsh alike. Started is
    # $null where it is not known: always from ps, whose systems give a process whose parent
    # ended a living parent, so a parent id there is never out of date.
    if ($env:OS -eq 'Windows_NT') {
        return @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, CreationDate, WorkingSetSize -ErrorAction SilentlyContinue |
            ForEach-Object { [pscustomobject]@{ Id = [int]$_.ProcessId; Parent = [int]$_.ParentProcessId; Started = $_.CreationDate; Bytes = [double]$_.WorkingSetSize } })
    }
    return @(& ps -A -o 'pid=,ppid=,rss=' 2>$null | ForEach-Object {
            $f = "$_".Trim() -split '\s+'
            if ($f.Count -ge 3) { [pscustomobject]@{ Id = [int]$f[0]; Parent = [int]$f[1]; Started = $null; Bytes = [double]$f[2] * 1024 } } })
}

function Get-ParentRow($Row, $RowsById) {
    # The row of the process that started -Row, or $null. Windows keeps the parent id of a process
    # whose parent has ended and gives that id to new processes, so a "parent" that started after
    # its child is another process (BL-7241).
    if ($Row.Id -eq $Row.Parent -or -not $RowsById.ContainsKey($Row.Parent)) { return $null }
    $parent = $RowsById[$Row.Parent]
    if ($Row.Started -and $parent.Started -and $parent.Started -gt $Row.Started) { return $null }
    return $parent
}

function Get-RowsById($Rows) {
    $byId = @{}
    foreach ($r in $Rows) { $byId[$r.Id] = $r }
    return $byId
}

function Get-ChildRows($Rows) {
    # Each parent's id with the rows of the processes it started.
    $byId = Get-RowsById $Rows
    $children = @{}
    foreach ($r in $Rows) {
        $parent = Get-ParentRow $r $byId
        if ($parent) { if (-not $children.ContainsKey($parent.Id)) { $children[$parent.Id] = @() }; $children[$parent.Id] += $r }
    }
    return $children
}

function Get-AncestorIds([int]$Id, $Rows = (Get-ProcessRows)) {
    # -Id and the id of every process above it.
    $byId = Get-RowsById $Rows
    $ids = @($Id)
    $row = $byId[$Id]
    while ($row) {
        $row = Get-ParentRow $row $byId
        if (-not $row -or $ids -contains $row.Id) { break }
        $ids += $row.Id
    }
    return $ids
}

function Get-ProcessTreeIds([int]$RootId, $Rows = (Get-ProcessRows)) {
    # -RootId and the id of every process below it, deepest first, so stopping them in order
    # never leaves a child whose parent is already gone.
    $children = Get-ChildRows $Rows
    $order = [System.Collections.Generic.List[int]]::new()
    $queue = [System.Collections.Generic.Queue[int]]::new()
    $queue.Enqueue($RootId)
    $seen = @{}
    while ($queue.Count) {
        $id = $queue.Dequeue()
        if ($seen.ContainsKey($id)) { continue }
        $seen[$id] = $true
        $order.Add($id)
        foreach ($c in @($children[$id])) { if ($c) { $queue.Enqueue($c.Id) } }
    }
    $order.Reverse()
    return @($order)
}

function Get-ProcessTreePeakBytes([int]$RootId, $Rows = (Get-ProcessRows)) {
    # The largest working set, in bytes, of -RootId and every process below it; 0 when none is left.
    $children = Get-ChildRows $Rows
    $peak = [double]0
    $queue = [System.Collections.Generic.Queue[int]]::new()
    $queue.Enqueue($RootId)
    $seen = @{}
    foreach ($r in $Rows) { if ($r.Id -eq $RootId) { $peak = $r.Bytes } }
    while ($queue.Count) {
        $id = $queue.Dequeue()
        if ($seen.ContainsKey($id)) { continue }
        $seen[$id] = $true
        foreach ($c in @($children[$id])) { if ($c) { if ($c.Bytes -gt $peak) { $peak = $c.Bytes }; $queue.Enqueue($c.Id) } }
    }
    return $peak
}

function Stop-ProcessTree($Process, [scriptblock]$KillTree = $null, [int]$GraceMilliseconds = 30000) {
    # Stops a run that outlived its limit, and every process below it, and never waits without a
    # limit (BL-5593). The tree kill goes first - taskkill /T on Windows, Kill($true) elsewhere - and
    # its failure is never an error: in audit 20261119-163306 taskkill's stderr became a terminating
    # NativeCommandError that ended the Curl.Engine batch, and in audit 20261120-045659 a kill that did
    # not take left the old WaitForExit with no limit hanging a batch for 40 minutes. When the run still
    # lives after -GraceMilliseconds, each process of its tree is stopped deepest first and the run
    # waited for once more. Returns whether the run ended; the caller counts the mutant as timedOut
    # either way, so a run that would not die costs one grace period, not the audit.
    if (-not $KillTree) {
        $KillTree = {
            param([int]$Id)
            # Through cmd, so taskkill's stderr never reaches PowerShell as an error record.
            if ($env:OS -eq 'Windows_NT') { & cmd.exe /d /c "taskkill /PID $Id /T /F >nul 2>&1" }
            elseif ($PSVersionTable.PSVersion.Major -ge 7) { [Diagnostics.Process]::GetProcessById($Id).Kill($true) }
            else { [Diagnostics.Process]::GetProcessById($Id).Kill() }
        }
    }
    try { & $KillTree $Process.Id } catch { Write-Warning "stopping run $($Process.Id): $($_.Exception.Message)" }
    if ($Process.WaitForExit($GraceMilliseconds)) { return $true }
    # Never this process or one above it, whatever the tree says (BL-7241).
    $rows = Get-ProcessRows
    $own = @(Get-AncestorIds $PID $rows)
    foreach ($id in @(Get-ProcessTreeIds $Process.Id $rows | Where-Object { $own -notcontains $_ })) {
        try { Stop-Process -Id $id -Force -ErrorAction Stop } catch { }
    }
    try { $Process.Kill() } catch { }
    $ended = $Process.WaitForExit($GraceMilliseconds)
    if (-not $ended) { Write-Warning "run $($Process.Id) still running after two stop attempts; going on without it" }
    return $ended
}

function Invoke-Timed([string]$Exe, [string[]]$Arguments, [int]$Seconds, [string]$WorkDir, [double]$MemoryLimitGB = 0) {
    # Runs a command with its output in a temp file; returns ExitCode, TimedOut, MemoryLimited, Ms,
    # Output. With -MemoryLimitGB above 0 its process tree is read about once a second and stopped
    # once any process in it holds more than that (BL-4827: a mutant's testhost reached 80 GB in
    # about 4 minutes, long before -TimeoutSeconds).
    $out = [IO.Path]::GetTempFileName()
    $err = [IO.Path]::GetTempFileName()
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -WorkingDirectory $WorkDir -NoNewWindow -PassThru `
        -RedirectStandardOutput $out -RedirectStandardError $err
    $null = $p.Handle
    $limitBytes = $MemoryLimitGB * 1GB
    $done = $false; $memoryLimited = $false
    if ($limitBytes -le 0) { $done = $p.WaitForExit($Seconds * 1000) }
    else {
        while (-not $done -and $watch.ElapsedMilliseconds -lt $Seconds * 1000) {
            $done = $p.WaitForExit(1000)
            if (-not $done -and (Get-ProcessTreePeakBytes $p.Id) -gt $limitBytes) { $memoryLimited = $true; break }
        }
    }
    if (-not $done) { $null = Stop-ProcessTree $p }
    $watch.Stop()
    $text = "$(Get-Content $out -Raw)`n$(Get-Content $err -Raw)"
    Remove-Item $out, $err -ErrorAction SilentlyContinue
    return [pscustomobject]@{ ExitCode = $(if ($done) { $p.ExitCode } else { -1 }); TimedOut = (-not $done -and -not $memoryLimited); MemoryLimited = $memoryLimited; Ms = [int]$watch.ElapsedMilliseconds; Output = $text }
}

function Invoke-Tests([string]$TestProject, [string]$WorkDir, [int]$Seconds, [string[]]$Excluded, [string]$TrxPath) {
    # The twin's fast tests, without the excluded ones; a trx log when $TrxPath is given.
    $arguments = @('test', "`"$TestProject`"", '-c', 'Release', '--no-build', '--filter', "`"$(Get-TestFilter $Excluded)`"", '-nologo')
    if ($TrxPath) { $arguments += @('--logger', "`"trx;LogFileName=$TrxPath`"") }
    return Invoke-Timed 'dotnet' $arguments $Seconds $WorkDir $MaxMemoryGB
}

function Invoke-Baseline([string]$TestProject, [string]$WorkDir, [int]$Seconds, [switch]$Exclude) {
    # Builds and tests -TestProject unmutated. Ok, Ms, Excluded (the failing tests left out under
    # -Exclude) and, when it fails, Error.
    $build = Invoke-Timed 'dotnet' @('build', "`"$TestProject`"", '-c', 'Release', '-p:TreatWarningsAsErrors=false', '-nologo', '-v', 'q') $Seconds $WorkDir
    if ($build.TimedOut -or $build.ExitCode -ne 0) {
        return [pscustomobject]@{ Ok = $false; Ms = $build.Ms; Excluded = @(); Error = "the unmutated build failed: $((($build.Output -split "`n") | Where-Object { $_ -match 'error' } | Select-Object -First 3) -join ' | ')" }
    }
    $trx = if ($Exclude) { Join-Path ([IO.Path]::GetTempPath()) ('mutation-baseline-' + [guid]::NewGuid().ToString('N') + '.trx') } else { '' }
    $test = Invoke-Tests $TestProject $WorkDir $Seconds @() $trx
    $ms = $build.Ms + $test.Ms
    if (-not $test.TimedOut -and $test.ExitCode -eq 0) { return [pscustomobject]@{ Ok = $true; Ms = $ms; Excluded = @(); Error = '' } }
    $failing = if ($Exclude -and -not $test.TimedOut) { @(Get-FailedTests $trx) } else { @() }
    if ($trx) { Remove-Item -LiteralPath $trx -ErrorAction SilentlyContinue }
    if ($test.MemoryLimited) {
        return [pscustomobject]@{ Ok = $false; Ms = $ms; Excluded = @(); Error = "the unmutated tests passed the memory limit of $MaxMemoryGB GB" }
    }
    if (-not $failing.Count) {
        return [pscustomobject]@{ Ok = $false; Ms = $ms; Excluded = @(); Error = "the unmutated tests failed or timed out (exit $($test.ExitCode))" }
    }
    $again = Invoke-Tests $TestProject $WorkDir $Seconds $failing ''
    $ms += $again.Ms
    if ($again.TimedOut -or $again.ExitCode -ne 0) {
        return [pscustomobject]@{ Ok = $false; Ms = $ms; Excluded = $failing; Error = "the unmutated tests still failed or timed out without the $($failing.Count) failing tests (exit $($again.ExitCode))" }
    }
    return [pscustomobject]@{ Ok = $true; Ms = $ms; Excluded = $failing; Error = '' }
}

function Get-ProjectDirectories([string]$Tree) {
    # Every project folder under $Tree: at the top (a flat tree) or nested up to three folders down
    # (group/area/project, group/sub/area/project); never under Audit, Gap, Tasks and the like.
    $nonProjectRoots = 'Audit', 'Gap', 'Tasks', 'Documentation', 'DarkFactory', '.claude', '.github', '.git', 'data'
    return @(Get-ChildItem -LiteralPath $Tree -Directory | Where-Object { $_.Name -notin $nonProjectRoots } | ForEach-Object { $_; Get-ChildItem -LiteralPath $_.FullName -Directory -Recurse -Depth 2 })
}

function Get-LibraryRelativePath([string]$Tree, [string]$Library) {
    # The repository-relative, / separated folder of the library named $Library; its bare name when
    # $Tree is empty or holds no such folder.
    if (-not $Tree) { return $Library }
    $dir = @(Get-ProjectDirectories $Tree | Where-Object { $_.Name -eq $Library })
    if (-not $dir.Count) { return $Library }
    return $dir[0].FullName.Substring((Resolve-Path -LiteralPath $Tree).ProviderPath.TrimEnd('\', '/').Length + 1).Replace('\', '/')
}

function ConvertFrom-SiteArgument([string]$Text, [string]$DefaultLibrary, [string]$Tree = '') {
    # -Site <file>:<line>[:<operator>] -> Library, File (repository-relative, / separators), Line, Operator.
    # The library is the path segment ending .UnitLibrary, wherever it sits; a file named without one
    # is taken as relative to -Library, and a path starting at the library folder gets its parents from $Tree.
    if ($Text -notmatch '^(?<file>.+?\.cs):(?<line>\d+)(?::(?<op>.+))?$') { throw "-Site $Text is not <file>:<line>[:<operator>]." }
    $file = $Matches['file'] -replace '\\', '/'
    $segments = @($file -split '/')
    $at = @(0..($segments.Count - 1) | Where-Object { $segments[$_] -like '*.UnitLibrary' })
    $library = if ($at.Count) { $segments[$at[0]] } else { $DefaultLibrary }
    if (-not $library) { throw "-Site $Text names no Curl.<Area>.UnitLibrary folder; give -Library too." }
    if (-not $at.Count) { $file = "$(Get-LibraryRelativePath $Tree $library)/$file" }
    elseif ($at[0] -eq 0) { $file = (Get-LibraryRelativePath $Tree $library) + $file.Substring($library.Length) }
    return [ordered]@{ Library = $library; File = $file; Line = [int]$Matches['line']; Operator = "$($Matches['op'])" }
}

function New-SiteRecord([string]$Relative, [string]$Full, [int]$Index, $Site, [string]$MemberName) {
    return [pscustomobject]@{ File = $Relative; Full = $Full; Line = $Index + 1; Member = $MemberName; Operator = $Site.Operator; Column = $Site.Column; Original = $Site.Original; Mutated = $Site.Mutated }
}

function Get-TargetSite($Target, [string]$WorkTree, [string]$MemberName) {
    # The one site -Site names, or nothing when it is not in the file at this commit.
    $full = Join-Path $WorkTree ($Target.File -replace '/', '\')
    if (-not (Test-Path -LiteralPath $full)) { return @() }
    $resolved = Resolve-Site ([IO.File]::ReadAllLines($full)) $Target.Line $Target.Operator $MemberName
    if (-not $resolved) { return @() }
    return @(New-SiteRecord $Target.File $full $resolved.Index $resolved.Site $resolved.Member)
}

function Get-SampledSites([string]$LibraryDir, [string]$WorkTree) {
    # Every site in the library, in a stable order, shuffled with -Seed; the first -MaxMutants.
    $sites = @()
    foreach ($file in @(Get-ChildItem $LibraryDir -Recurse -File -Filter '*.cs' | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' })) {
        $relative = $file.FullName.Substring($WorkTree.Length + 1).Replace('\', '/')
        $lines = [IO.File]::ReadAllLines($file.FullName)
        $map = Get-MemberMap $lines
        for ($n = 0; $n -lt $lines.Length; $n++) {
            foreach ($s in (Get-LineSites $lines[$n])) { $sites += New-SiteRecord $relative $file.FullName $n $s $map[$n] }
        }
    }
    $ordered = [object[]]@($sites | Sort-Object @{ Expression = { $_.File }; Descending = $false }, Line, Column, Operator)
    # A stable ordinal file order, whatever the culture Sort-Object uses.
    $ordered = [object[]]@($ordered | Sort-Object -Property @{ Expression = { [string]::Join('', ($_.File.ToCharArray() | ForEach-Object { '{0:X4}' -f [int]$_ })) } }, Line, Column, Operator)
    $random = New-Object System.Random $Seed
    for ($i = $ordered.Length - 1; $i -gt 0; $i--) {
        $j = $random.Next($i + 1)
        $tmp = $ordered[$i]; $ordered[$i] = $ordered[$j]; $ordered[$j] = $tmp
    }
    $chosen = @($ordered | Select-Object -First $MaxMutants)
    Write-Host "$($sites.Count) sites in $Library; running $($chosen.Count) mutants."
    return $chosen
}

function Invoke-Mutant($SiteRecord, [string]$TestProject, [string]$WorkTree, [int]$Seconds, [string[]]$Excluded) {
    # Applies one mutant, rebuilds and tests the twin, restores the file; returns the mutant's record.
    $lines = [IO.File]::ReadAllLines($SiteRecord.Full)
    $originalLine = $lines[$SiteRecord.Line - 1]
    $lines[$SiteRecord.Line - 1] = Get-MutatedLine $originalLine $SiteRecord
    [IO.File]::WriteAllLines($SiteRecord.Full, $lines)
    $test = $null
    try {
        $build = Invoke-Timed 'dotnet' @('build', "`"$TestProject`"", '-c', 'Release', '-p:TreatWarningsAsErrors=false', '-nologo', '-v', 'q') $Seconds $WorkTree
        if ($build.TimedOut -or $build.ExitCode -ne 0) { $outcome = 'stillborn'; $ms = $build.Ms }
        else {
            $test = Invoke-Tests $TestProject $WorkTree $Seconds $Excluded ''
            $ms = $build.Ms + $test.Ms
            $outcome = Get-TestOutcome $test
        }
    }
    finally { Invoke-Git @('-C', $WorkTree, 'checkout', '--', $SiteRecord.File) | Out-Null }
    $record = [ordered]@{ file = $SiteRecord.File; line = $SiteRecord.Line; member = $SiteRecord.Member; operator = $SiteRecord.Operator; original = $originalLine.Trim(); mutated = (Get-MutatedLine $originalLine $SiteRecord).Trim(); outcome = $outcome; ms = $ms }
    if ($outcome -eq 'killed' -and $test -and $test.MemoryLimited) { $record.reason = 'memory limit' }
    return $record
}

function Get-TestOutcome($Test) {
    # A mutant's outcome from its test run: a run stopped at the memory limit is killed (BL-4827).
    if ($Test.MemoryLimited) { return 'killed' }
    if ($Test.TimedOut) { return 'timedOut' }
    if ($Test.ExitCode -ne 0) { return 'killed' }
    return 'survived'
}

function Get-DrawnLibraries([string]$Tree, [int]$Count, [int]$DrawSeed, [string[]]$Leave) {
    # -DrawLibraries: $Count libraries drawn with System.Random($DrawSeed) from every
    # Curl.*.UnitLibrary under $Tree that has a .UnitTests twin, sorted by name first and less
    # $Leave, so every library can be drawn and the same tree and seed always draw the same ones.
    $names = @(Get-ProjectDirectories $Tree | ForEach-Object { $_.Name })
    $all = @($names | Where-Object { $_ -match '^Curl(\.[A-Za-z0-9]+)+\.UnitLibrary$' -and $Leave -notcontains $_ -and $names -contains ($_ -replace '\.UnitLibrary$', '.UnitTests') } | Sort-Object)
    $random = New-Object System.Random $DrawSeed
    $drawn = @()
    $left = [System.Collections.Generic.List[string]]::new()
    foreach ($name in $all) { $left.Add($name) }
    while ($drawn.Count -lt $Count -and $left.Count) {
        $k = $random.Next($left.Count)
        $drawn += $left[$k]
        $left.RemoveAt($k)
    }
    return $drawn
}

function Get-Score([int]$Killed, [int]$TimedOut, [int]$Survived) {
    $counted = $Killed + $TimedOut + $Survived
    if ($counted -eq 0) { return $null }
    return [math]::Round(($Killed + $TimedOut) / $counted, 4)
}

if ($SelfTest) {
    $failed = 0
    function Check([string]$Name, [string]$Expected, [string]$Got) {
        if ($Expected -ceq $Got) { Write-Host "PASS ${Name}: $Got" -ForegroundColor Green }
        else { Write-Host "FAIL ${Name}: expected '$Expected', got '$Got'" -ForegroundColor Red; $script:failed++ }
    }
    $show = { param([string]$Line) (@(Get-LineSites $Line) | ForEach-Object { "$($_.Operator)@$($_.Column)" }) -join ',' }
    Check 'string literal holding ==' '' (& $show 'var s = "a == b";')
    Check 'verbatim string holding && and ""' '' (& $show 'var s = @"a && ""b"" || c";')
    Check 'escaped quote inside a string' '==@23' (& $show 'var s = "a \" == b"; x == y;')
    Check 'char literal' '' (& $show "var c = '=';")
    Check 'List<int> generic' '' (& $show 'var list = new List<int>();')
    Check '// comment line' '' (& $show '// a == b')
    Check 'trailing // comment' '==@6' (& $show 'if (a == b) // c != d')
    Check 'two operators, one mutant each' '==@6,&&@11,!=@16' (& $show 'if (a == b && c != d)')
    Check 'comparisons with spaces' '<@5,>=@14' (& $show 'if (a < b || c >= d)' | ForEach-Object { $_ -replace '\|\|@\d+,', '' })
    Check '+ 1 but not + 10' '+1@6' (& $show 'x = y + 1 + 10;')
    Check 'true, false, !(' '!(@4,true@12,false@20' (& $show 'if (!(a) && true || false)' | ForEach-Object { ($_ -split ',' | Where-Object { $_ -notmatch '^(&&|\|\|)' }) -join ',' })
    Check 'attribute line' '' (& $show '[Theory(x == 1)]')
    Check 'using line' '' (& $show 'using static System.Math;')
    Check 'ConfigureAwait(false) is not a site' '' (& $show 'await x.ReadAsync(b).ConfigureAwait(false);')
    Check 'return false is still a site' 'false@7' (& $show 'return false;')
    Check 'mutation applied' 'if (a != b && c)' (Get-MutatedLine 'if (a == b && c)' (@(Get-LineSites 'if (a == b && c)')[0]))
    Check 'score' '0.75' "$(Get-Score 2 1 1)"
    Check 'score with nothing counted' '' "$(Get-Score 0 0 0)"
    # The baseline-failure path: a scratch project that does not compile.
    $scratch = Join-Path ([IO.Path]::GetTempPath()) ('mutation-selftest-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $scratch | Out-Null
    try {
        [IO.File]::WriteAllText((Join-Path $scratch 'Broken.csproj'), '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
        [IO.File]::WriteAllText((Join-Path $scratch 'Broken.cs'), "class Broken { int }`n")
        $baseline = Invoke-Baseline (Join-Path $scratch 'Broken.csproj') $scratch 300
        Check 'a baseline that does not build stops' 'False the unmutated build failed' "$($baseline.Ok) $($baseline.Error -replace ':.*$', '')"
    }
    finally { Remove-Item -Recurse -Force $scratch -ErrorAction SilentlyContinue }
    $sample = @(
        'namespace X;',
        'internal sealed class TcpPendingConnection',
        '{',
        '    private readonly int limit = 3;',
        '    public async Task<Socket> AcceptAsync(CancellationToken token)',
        '    {',
        '        var accepted = await listener.AcceptAsync(token);',
        '        accepted.NoDelay = true;',
        '        return accepted;',
        '    }',
        '    public bool IsOpen => count < limit;',
        '    public static string Name(bool forIssuer) { return Lookup(forIssuer: false); }',
        '}')
    $map = Get-MemberMap $sample
    Check 'the member of each line' '-,-,-,limit,AcceptAsync,AcceptAsync,AcceptAsync,AcceptAsync,AcceptAsync,AcceptAsync,IsOpen,Name,Name' ($map -join ',')
    $at = { param($Line, $Operator, $Member) $r = Resolve-Site $sample $Line $Operator $Member; if ($r) { "$($r.Index + 1) $($r.Site.Operator) $($r.Member)" } else { 'none' } }
    Check 'a site on its own line' '8 true AcceptAsync' (& $at 8 'true' '')
    Check 'a site whose line moved is found in its member' '8 true AcceptAsync' (& $at 6 'true' 'AcceptAsync')
    Check 'a moved site with no -Member uses the member at the line' '8 true AcceptAsync' (& $at 9 'true' '')
    Check 'a site missing from its member is none' 'none' (& $at 8 '==' 'AcceptAsync')
    Check 'no operator takes the line''s first site' '12 false Name' (& $at 12 '' '')
    Check 'a line past the end with no member is none' 'none' (& $at 99 'true' '')
    Check 'the plain test filter' 'TestCategory!=Integration' (Get-TestFilter @())
    Check 'excluded tests join the filter, escaped' 'TestCategory!=Integration&FullyQualifiedName!=A.B.C&FullyQualifiedName!=A.B.D\(1\)' (Get-TestFilter @('A.B.C', 'A.B.D(1)'))
    $trxPath = Join-Path ([IO.Path]::GetTempPath()) ('mutation-selftest-' + [guid]::NewGuid().ToString('N') + '.trx')
    $trxText = '<?xml version="1.0"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>' +
        '<UnitTestResult testId="1" testName="A" outcome="Failed" /><UnitTestResult testId="2" testName="B" outcome="Passed" /><UnitTestResult testId="1" testName="A" outcome="Failed" /></Results>' +
        '<TestDefinitions><UnitTest id="1" name="A"><TestMethod className="Ns.EchTests" name="A" /></UnitTest><UnitTest id="2" name="B"><TestMethod className="Ns.EchTests" name="B" /></UnitTest></TestDefinitions></TestRun>'
    [IO.File]::WriteAllText($trxPath, $trxText)
    try { Check 'the failed tests of a trx log, once each' 'Ns.EchTests.A' ((Get-FailedTests $trxPath) -join ',') }
    finally { Remove-Item -LiteralPath $trxPath -ErrorAction SilentlyContinue }
    Check 'the site argument' 'Curl.Networking.UnitLibrary|Transfer/Networking/Curl.Networking.UnitLibrary/TcpPendingConnection.cs|77|true' ((ConvertFrom-SiteArgument 'Transfer/Networking/Curl.Networking.UnitLibrary\TcpPendingConnection.cs:77:true' '').Values -join '|')
    $siteTree = Join-Path ([IO.Path]::GetTempPath()) ('mutation-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        New-Item -ItemType Directory -Force (Join-Path $siteTree 'CommandLine/Cli/Curl.Cli.UnitLibrary') | Out-Null
        Check 'a site relative to its library' 'Curl.Cli.UnitLibrary|CommandLine/Cli/Curl.Cli.UnitLibrary/Parser.cs|5|' ((ConvertFrom-SiteArgument 'Parser.cs:5' 'Curl.Cli.UnitLibrary' $siteTree).Values -join '|')
        Check 'a site starting at its library folder' 'Curl.Cli.UnitLibrary|CommandLine/Cli/Curl.Cli.UnitLibrary/Parser.cs|5|' ((ConvertFrom-SiteArgument 'Curl.Cli.UnitLibrary/Parser.cs:5' '' $siteTree).Values -join '|')
        Check 'a site with its full nested path' 'Curl.Cli.UnitLibrary|CommandLine/Cli/Curl.Cli.UnitLibrary/Parser.cs|5|' ((ConvertFrom-SiteArgument 'CommandLine/Cli/Curl.Cli.UnitLibrary/Parser.cs:5' '' $siteTree).Values -join '|')
    }
    finally { Remove-Item -Recurse -Force -LiteralPath $siteTree -ErrorAction SilentlyContinue }
    # -DrawLibraries: a scratch tree of libraries, two without a twin and one left out by -Except.
    $tree = Join-Path ([IO.Path]::GetTempPath()) ('mutation-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        foreach ($area in 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H') { New-Item -ItemType Directory -Force (Join-Path $tree "Curl.$area.UnitLibrary"), (Join-Path $tree "Curl.$area.UnitTests") | Out-Null }
        New-Item -ItemType Directory -Force (Join-Path $tree 'Curl.Lonely.UnitLibrary'), (Join-Path $tree 'Curl.Console'), (Join-Path $tree 'Other.UnitLibrary') | Out-Null
        $first = @(Get-DrawnLibraries $tree 3 7 @('Curl.A.UnitLibrary'))
        $again = @(Get-DrawnLibraries $tree 3 7 @('Curl.A.UnitLibrary'))
        Check 'a draw takes the asked number of twinned libraries, never one left out' '3 True' "$($first.Count) $(-not @($first | Where-Object { $_ -notmatch '^Curl\.[B-H]\.UnitLibrary$' }).Count)"
        Check 'the same seed draws the same libraries' ($first -join ',') ($again -join ',')
        $seen = @(foreach ($s in 0..40) { Get-DrawnLibraries $tree 3 $s @('Curl.A.UnitLibrary') }) | Sort-Object -Unique
        Check 'over seeds every twinned library is drawn, and no other' 'Curl.B.UnitLibrary,Curl.C.UnitLibrary,Curl.D.UnitLibrary,Curl.E.UnitLibrary,Curl.F.UnitLibrary,Curl.G.UnitLibrary,Curl.H.UnitLibrary' ($seen -join ',')
        Check 'asking for more than there are draws them all' '7' "$(@(Get-DrawnLibraries $tree 50 1 @('Curl.A.UnitLibrary')).Count)"
    }
    finally { Remove-Item -Recurse -Force -LiteralPath $tree -ErrorAction SilentlyContinue }
    # BL-4827: a stand-in test run whose child process allocates past the memory limit is stopped,
    # its whole tree with it, long before its timeout, and the mutant counts as killed.
    # The running shell's own executable, found under $PSHOME: pwsh installed as a dotnet tool
    # runs inside dotnet.exe, so the current process's file is not a shell.
    $shellName = if ($PSVersionTable.PSVersion.Major -ge 7) { 'pwsh' } else { 'powershell' }
    if ($env:OS -eq 'Windows_NT') { $shellName += '.exe' }
    $shell = Join-Path $PSHOME $shellName
    if (-not (Test-Path -LiteralPath $shell)) { $shell = (Get-Command $shellName -CommandType Application | Select-Object -First 1).Source }
    $grow = '$k = New-Object System.Collections.ArrayList; while ($true) { $b = New-Object byte[] 33554432; for ($i = 0; $i -lt $b.Length; $i += 4096) { $b[$i] = 1 }; [void]$k.Add($b) }'
    $growEncoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($grow))
    $parent = "& '$($shell -replace "'", "''")' -NoProfile -NonInteractive -EncodedCommand $growEncoded"
    $parentEncoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($parent))
    $grower = Invoke-Timed $shell @('-NoProfile', '-NonInteractive', '-EncodedCommand', $parentEncoded) 120 ([IO.Path]::GetTempPath()) 1
    Check 'a run whose child passes the memory limit is stopped before its timeout (BL-4827)' 'True False -1 True' "$($grower.MemoryLimited) $($grower.TimedOut) $($grower.ExitCode) $($grower.Ms -lt 60000)"
    Check 'a run stopped at the memory limit is a killed mutant (BL-4827)' 'killed' (Get-TestOutcome $grower)
    $quiet = Invoke-Timed $shell @('-NoProfile', '-NonInteractive', '-Command', 'exit 0') 120 ([IO.Path]::GetTempPath()) 1
    Check 'a run under the memory limit ends on its own (BL-4827)' 'False False 0 survived' "$($quiet.MemoryLimited) $($quiet.TimedOut) $($quiet.ExitCode) $(Get-TestOutcome $quiet)"
    if ($env:OS -eq 'Windows_NT') { $orphans = @(Get-CimInstance Win32_Process | Where-Object { "$($_.CommandLine)" -match [regex]::Escape($growEncoded) }) }
    else { $orphans = @(& ps -A -o 'args=' 2>$null | Where-Object { "$_" -match [regex]::Escape($growEncoded.Substring(0, 40)) }) }
    Check 'the stopped run leaves no process of its tree behind (BL-4827)' '0' "$($orphans.Count)"
    # BL-7241: 20 is a new process given the id of the ended parent of 30, which is this run's console.
    $start = [datetime]'2026-12-23T12:00:00'
    $row = { param([int]$Id, [int]$Parent, $Minute, [double]$Bytes) [pscustomobject]@{ Id = $Id; Parent = $Parent; Started = $(if ($null -ne $Minute) { $start.AddMinutes($Minute) }); Bytes = $Bytes } }
    $reused = @((& $row 10 1 0 5), (& $row 20 10 9 6), (& $row 21 20 10 7), (& $row 22 21 11 8), (& $row 30 20 1 99), (& $row 31 30 2 99))
    Check 'a process older than the one its parent id names is not in the tree (BL-7241)' '22,21,20' ((Get-ProcessTreeIds 20 $reused) -join ',')
    Check 'nor does its memory count (BL-7241)' '8' "$(Get-ProcessTreePeakBytes 20 $reused)"
    Check 'the processes above one stop at a reused id (BL-7241)' '31,30' ((Get-AncestorIds 31 $reused) -join ',')
    Check 'the processes above one (BL-7241)' '22,21,20,10' ((Get-AncestorIds 22 $reused) -join ',')
    $undated = @((& $row 20 10 $null 6), (& $row 21 20 $null 7))
    Check 'without start times the parent id decides (BL-7241)' '21,20' ((Get-ProcessTreeIds 20 $undated) -join ',')
    # BL-5593: a run that ignores its timeout is stopped and reported timed out, whatever the kill
    # step does. A sleeper stands in for the hung testhost of audit 20261120-045659.
    $sleepMark = 'mutation-selftest-sleep-' + [guid]::NewGuid().ToString('N')
    $sleeper = "`$null = '$sleepMark'; Start-Sleep -Seconds 600"
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $hung = Invoke-Timed $shell @('-NoProfile', '-NonInteractive', '-Command', $sleeper) 2 ([IO.Path]::GetTempPath())
    Check 'a run that ignores its 2-second limit comes back timed out within 60 seconds (BL-5593)' 'True -1 True timedOut' "$($hung.TimedOut) $($hung.ExitCode) $($watch.ElapsedMilliseconds -lt 60000) $(Get-TestOutcome $hung)"
    $startSleeper = { Start-Process $shell -ArgumentList @('-NoProfile', '-NonInteractive', '-Command', "`"$sleeper`"") -PassThru -WindowStyle Hidden }
    if ($env:OS -ne 'Windows_NT') { $startSleeper = { Start-Process $shell -ArgumentList @('-NoProfile', '-NonInteractive', '-Command', $sleeper) -PassThru } }
    $victim = & $startSleeper
    Start-Sleep -Milliseconds 500
    $watch.Restart()
    $threw = $false
    $ended = $false
    try { $ended = Stop-ProcessTree $victim -GraceMilliseconds 2000 -KillTree { param($Id) [Console]::Error.WriteLine('ERROR: The process cannot be terminated.'); throw 'taskkill exited 1' } 3>$null }
    catch { $threw = $true }
    Check 'a kill step that fails and throws is not an error, and the fallback stops the run (BL-5593)' 'False True True True' "$threw $ended $($victim.HasExited) $($watch.ElapsedMilliseconds -lt 30000)"
    $victim = & $startSleeper
    Start-Sleep -Milliseconds 500
    $watch.Restart()
    $ended = Stop-ProcessTree $victim -GraceMilliseconds 2000 -KillTree { param($Id) } 3>$null
    Check 'a kill step that does nothing still ends the run within the grace periods (BL-5593)' 'True True True' "$ended $($victim.HasExited) $($watch.ElapsedMilliseconds -lt 30000)"
    if ($env:OS -eq 'Windows_NT') { $sleepers = @(Get-CimInstance Win32_Process | Where-Object { "$($_.CommandLine)" -match $sleepMark }) }
    else { $sleepers = @(& ps -A -o 'args=' 2>$null | Where-Object { "$_" -match $sleepMark }) }
    Check 'no stand-in sleeper is left running (BL-5593)' '0' "$($sleepers.Count)"
    $unbounded = @(Select-String -LiteralPath $PSCommandPath -Pattern 'WaitForExit\(\)' -SimpleMatch:$false | Where-Object { $_.Line -notmatch "Pattern 'WaitForExit" })
    Check 'no WaitForExit without a time limit is left in this script (BL-5593)' '0' "$($unbounded.Count)"
    exit $(if ($failed) { 1 } else { 0 })
}

if ($DrawLibraries -gt 0) {
    $tree = if ($Root) { (Resolve-Path $Root).Path } else { "$(git -C $PSScriptRoot rev-parse --show-toplevel)".Trim() }
    Write-Output (ConvertTo-Json -InputObject @(Get-DrawnLibraries $tree $DrawLibraries $Seed $Except) -Compress)
    exit 0
}

$repo = "$(git -C $PSScriptRoot rev-parse --show-toplevel)".Trim()
if ($Site) {
    $target = ConvertFrom-SiteArgument $Site $Library $repo
    $Library = $target.Library
}
if (-not $Library) { throw 'Give the library to mutate with -Library, e.g. -Library Curl.Original.Protocol.Dict.UnitLibrary, or a -Site.' }
if ($Library -notmatch '^Curl(\.[A-Za-z0-9]+)+\.UnitLibrary$') { throw "$Library is not a Curl.<Area>.UnitLibrary name." }
$twin = $Library -replace '\.UnitLibrary$', '.UnitTests'
if (-not $repo) { throw "cannot find the repository that holds $PSScriptRoot" }
$sha = "$(git -C $repo rev-parse --verify "$Commit^{commit}" 2>$null)".Trim()
if (-not $sha) { throw "$Commit is not a commit in $repo." }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$workRoot = "$repo.audit"
$worktree = Join-Path $workRoot "mutation-$stamp"
New-Item -ItemType Directory -Force $workRoot | Out-Null

$result = [ordered]@{ library = $Library; commit = $sha; seed = $Seed; baselineMs = $null; excludedTests = @(); mutants = @(); killed = 0; survived = 0; timedOut = 0; stillborn = 0; score = $null }
if ($Site) { $result.site = $Site; $result.resolvedLine = $null; $result.outcome = $null }
$exitCode = 0
try {
    if ((Invoke-Git @('-C', $repo, 'worktree', 'add', '--detach', $worktree, $sha)) -ne 0) { throw "git worktree add failed for $worktree" }
    $libraryDir = Join-Path $worktree (Get-LibraryRelativePath $worktree $Library)
    $testProject = Join-Path (Join-Path $worktree (Get-LibraryRelativePath $worktree $twin)) "$twin.csproj"
    if (-not (Test-Path $libraryDir)) { throw "$Library does not exist at $sha." }
    if (-not (Test-Path $testProject)) { throw "$twin\$twin.csproj does not exist at $sha." }

    Write-Host "baseline: building and testing $twin unmutated ..."
    $baseline = Invoke-Baseline $testProject $worktree $TimeoutSeconds -Exclude:$ExcludeBaselineFailures
    $result.baselineMs = $baseline.Ms
    $result.excludedTests = @($baseline.Excluded)
    if ($baseline.Excluded.Count) { Write-Host "left out $($baseline.Excluded.Count) tests that fail unmutated: $($baseline.Excluded -join ', ')" }
    if (-not $baseline.Ok) {
        $result.baselineError = $baseline.Error
        Write-Host "Stopped: $($baseline.Error). No mutants were run." -ForegroundColor Red
        $exitCode = 2
    }
    else {
        # @() around the if: Windows PowerShell 5.1 unrolls one site to a PSCustomObject with no Count.
        $chosen = @(if ($Site) { Get-TargetSite $target $worktree $Member } else { Get-SampledSites $libraryDir $worktree })
        if ($Site -and -not $chosen.Count) { $result.outcome = 'site-missing'; Write-Host "site-missing $Site" }
        foreach ($s in $chosen) {
            $mutant = Invoke-Mutant $s $testProject $worktree $TimeoutSeconds @($baseline.Excluded)
            $result.mutants += $mutant
            $result[$mutant.outcome]++
            Write-Host ("{0,-9} {1}:{2} {3}" -f $mutant.outcome, $s.File, $s.Line, $s.Operator)
        }
        if ($Site -and $chosen.Count) { $result.resolvedLine = $chosen[0].Line; $result.outcome = $result.mutants[0].outcome }
        $result.score = Get-Score $result.killed $result.timedOut $result.survived
    }
}
finally {
    Invoke-Git @('-C', $repo, 'worktree', 'remove', '--force', $worktree) | Out-Null
    if (Test-Path $worktree) { Remove-Item -Recurse -Force $worktree -ErrorAction SilentlyContinue; Invoke-Git @('-C', $repo, 'worktree', 'prune') | Out-Null }
}

$json = [pscustomobject]$result | ConvertTo-Json -Depth 5
if ($OutFile) { [IO.File]::WriteAllText($OutFile, $json) }
Write-Output $json
exit $exitCode

