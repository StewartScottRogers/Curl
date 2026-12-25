param([string]$Curl, [string]$Out, [int]$Port = 18174)
$rec = 'Z:\repos\Curl.lanes\lane-5\Record-CurlExchange.ps1'
$u = "http://127.0.0.1:$Port/file"
$ok = 'HTTP/1.1 200 OK\r\nContent-Length: 10\r\n\r\n0123456789'
$part = 'HTTP/1.1 206 Partial Content\r\nContent-Range: bytes 3-9/10\r\nContent-Length: 7\r\n\r\n3456789'
$big = 'HTTP/1.1 416 No\r\nContent-Range: bytes */10\r\nContent-Length: 4\r\n\r\nnope'
$dig = 'HTTP/1.1 401 No\r\nWWW-Authenticate: Digest realm="r", nonce="n"\r\nContent-Length: 0\r\n\r\n'
$te = @('-H', 'Transfer-Encoding: chunked')
$cases = [ordered]@{
  resume206   = @($part, (@('-sS','-C','3') + $te))
  resume200   = @($ok,   (@('-sS','-C','3') + $te))
  resumePut   = @($ok,   (@('-sS','-C','3','-X','PUT') + $te))
  range       = @($part, (@('-sS','-r','3-9') + $te))
  f416        = @($big,  (@('-sS','-f','-C','10') + $te))
  resume416   = @($big,  (@('-sS','-C','10') + $te))
  mismatch416 = @($big,  (@('-sS','-C','3') + $te))
  digPut200   = @($ok,   (@('-sS','--digest','-u','a:b','-X','PUT') + $te))
  digGet401   = @($dig,  (@('-sS','--digest','-u','a:b') + $te))
  digProxy    = @($ok,   (@('-sS','--proxy-digest','-U','a:b','-x',"http://127.0.0.1:$Port") + $te))
  ntlm        = @($ok,   (@('-sS','--ntlm','-u','a:b') + $te))
  sigv4       = @($ok,   (@('-sS','--aws-sigv4','aws:amz:r:s3','-u','a:b') + $te))
}
foreach ($name in $cases.Keys) {
  $response, $curlArgs = $cases[$name]
  $dir = Join-Path $Out $name
  $conns = if ($name -like 'dig*') { 2 } else { 1 }
  & $rec -Port $Port -Response $response -Connections $conns -HoldOpenMilliseconds 0 -Curl $Curl -CurlArgs ($curlArgs + $u) -OutDirectory $dir | Out-Null
  "=== $name exit=$(Get-Content -Raw "$dir\exitcode.txt")"
  ([Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes("$dir\request.bin"))) -replace "`r",'\r'
  "--- out: " + [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes("$dir\stdout.bin"))
  "--- err: " + (Get-Content -Raw "$dir\stderr.txt")
}
