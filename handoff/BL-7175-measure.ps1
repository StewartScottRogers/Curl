param([string]$Curl, [int]$Port = 18175)
$rec = 'Z:\repos\Curl.lanes\lane-5\Record-CurlExchange.ps1'
$work = Join-Path $env:TEMP 'work'; New-Item -ItemType Directory -Force $work | Out-Null
$u = "http://127.0.0.1:$Port/e"
$resp = 'HTTP/1.1 200 OK\r\nETag: "n"\r\nSet-Cookie: a=1\r\nContent-Length: 4\r\n\r\nbody'
foreach ($case in 'D','etag-save','o','c','stderr','trace','trace-ascii','libcurl','w-output','w-append','D-readonly') {
  $h = Join-Path $work "h-$case"
  if (Test-Path -LiteralPath $h) { attrib -h -r $h; Remove-Item -LiteralPath $h -Force }
  [IO.File]::WriteAllText($h, "old-old-old-old`n")
  if ($case -eq 'D-readonly') { attrib +r $h } else { attrib +h $h }
  $a = switch ($case) {
    'w-output' { @('-sS','-o','NUL','-w',"%output{$($h.Replace('\','/'))}NEW") }
    'w-append' { @('-sS','-o','NUL','-w',"%output{>>$($h.Replace('\','/'))}NEW") }
    'D-readonly' { @('-sS','-D',$h) }
    { $_ -in 'D','c','o' } { @('-sS',"-$case",$h) }
    default { @('-sS',"--$case",$h) }
  }
  $dir = Join-Path $work "rec-$case"
  & $rec -Port $Port -Response $resp -Curl $Curl -CurlArgs ($a + $u) -OutDirectory $dir | Out-Null
  $it = Get-Item -LiteralPath $h -Force
  "=== $case exit=$(Get-Content -Raw "$dir\exitcode.txt") req=$((Get-Item "$dir\request.bin").Length) attrs=$($it.Attributes)"
  "file: " + ((Get-Content -LiteralPath $h -Raw) -replace "`r",'\r' -replace "`n",'\n' | ForEach-Object { if ($_.Length -gt 160) { $_.Substring(0,160) } else { $_ } })
  "err: " + (Get-Content -Raw "$dir\stderr.txt")
}
