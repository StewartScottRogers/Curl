# win.ps1: runs one curl over a case file, against a server it starts, and prints a row for each case
param([string]$Mode,[string]$Cases,[string]$Curl,[int]$Port)
$file=Join-Path $PSScriptRoot $Cases; $big=Join-Path $PSScriptRoot 'big'
if(-not (Test-Path $big)){ [IO.File]::WriteAllBytes($big,[byte[]]::new(64MB)) }
$psi=[Diagnostics.ProcessStartInfo]::new('pwsh'); foreach($a in '-NoProfile','-File',(Join-Path $PSScriptRoot 'srv.ps1'),"$Port",$file){ $psi.ArgumentList.Add($a) }; $psi.RedirectStandardOutput=$true
$server=[Diagnostics.Process]::Start($psi); while($server.StandardOutput.ReadLine() -ne 'ready'){}; $rest=$server.StandardOutput.ReadToEndAsync()
$lines=@(Get-Content $file | Where-Object { $_ -like 'h1*' }); $all=@(Get-Content $file | Where-Object { $_.Trim() })
$runs=foreach($line in $lines){ $n=[Array]::IndexOf($all,$line)
 $p=[Diagnostics.ProcessStartInfo]::new($Curl); $p.RedirectStandardOutput=$true; $p.RedirectStandardError=$true; $p.RedirectStandardInput=($Mode -eq 'S')
 $u=switch($Mode){ 'D' {'--data-binary',"@$big"} 'S' {'-T','-'} default {'-T',$big} }
 foreach($a in @('-q','-sSv','-m','25','--http1.1') + $(if($Mode -ne 'E'){'-HExpect:'}) + @('-w','[%{http_code} up=%{size_upload} down=%{size_download} conns=%{num_connects}]') + $u + "http://127.0.0.1:$($Port+$n)/"){ $p.ArgumentList.Add($a) }
 $x=[Diagnostics.Process]::Start($p); [pscustomobject]@{Line=$line;P=$x;O=$x.StandardOutput.ReadToEndAsync();E=$x.StandardError.ReadToEndAsync();In=$(if($Mode -eq 'S'){ $s=[IO.File]::OpenRead($big); $x.StandardInput.BaseStream | Out-Null; $copy=$s.CopyToAsync($x.StandardInput.BaseStream,65536); [void]$copy.ContinueWith([Action[Threading.Tasks.Task]]{ }) ; ,@($copy,$x) })} }
foreach($r in $runs){ if($Mode -eq 'S'){ try{ [void]$r.In[0].Wait(30000) }catch{}; try{ $r.P.StandardInput.Close() }catch{} }
 $r.P.WaitForExit(); $v=($r.E.Result -split "`r?`n" | Where-Object { $_ -match '^\*|^curl' -and $_ -notmatch 'Trying|Established|using HTTP' }) -join ' '
 "$($r.Line) | $($r.P.ExitCode) | $($r.O.Result -replace "`n",' ') | $($v.Substring(0,[Math]::Min(330,$v.Length))) | $([int]($r.P.ExitTime-$r.P.StartTime).TotalSeconds)s" }
$server.Kill($true); '--- server'; $rest.Result -split "`r?`n" | Where-Object { $_ -match 'drained|rror' } | Sort-Object
