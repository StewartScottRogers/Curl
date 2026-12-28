$ErrorActionPreference = 'Stop'
$root = 'Z:\repos\Curl.lanes\lane-6\Extended\Protocols\OciRegistry'
$lib = 'Curl.Extended.Protocol.OciRegistry.UnitLibrary'
function Read-Source($file) { [IO.File]::ReadAllText((Join-Path $root $file)) }
function Edit-Text($file, $old, $new) {
    $t = Read-Source $file
    $nl = if ($t.Contains("`r`n")) { "`r`n" } else { "`n" }
    $old = $old.Replace("`r", '').Replace("`n", $nl); $new = $new.Replace("`r", '').Replace("`n", $nl)
    if (-not $t.Contains($old)) { throw "missing in $file : $old" }
    [IO.File]::WriteAllText((Join-Path $root $file), $t.Replace($old, $new))
}
$push = "$lib\Push\OciPushFlow.cs"
Edit-Text $push '/// later request to the registry carries; a <c>Location</c> on another host gets no token.' '/// later request to the registry carries; a <c>Location</c> on another host gets no token. A redirected <c>HEAD</c>, as a
/// registry keeping its blobs in object storage answers it, is followed (ADR-1097).'
Edit-Text $push 'internal sealed class OciPushFlow(OciRegistrySession session, Uri registry, string repository)' 'internal sealed class OciPushFlow(OciRegistrySession session, Uri registry, string repository, OciRedirectFollower redirects)'
Edit-Text $push '/// <param name="repository">The repository name, such as <c>library/alpine</c>.</param>' '/// <param name="repository">The repository name, such as <c>library/alpine</c>.</param>
/// <param name="redirects">Follows the redirects of the <c>HEAD</c>.</param>'
Edit-Text $push '        var existing = await SendAsync("HEAD", new Uri(registry, $"/v2/{repository}/blobs/{digest}"), null, null, cancellationToken);
' '        var existing = await CheckBlobAsync(new Uri(registry, $"/v2/{repository}/blobs/{digest}"), cancellationToken);
'
Edit-Text $push '    /// <summary>Pushes a manifest under a tag or digest.</summary>' '    private async Task<OciHttpResponse> CheckBlobAsync(Uri url, CancellationToken cancellationToken)
    {
        var response = await SendAsync("HEAD", url, null, null, cancellationToken);
        return await redirects.FollowAsync(response, new OciHttpRequest("HEAD", url, [], null), authorization, cancellationToken);
    }

    /// <summary>Pushes a manifest under a tag or digest.</summary>'
$h = "$lib\Client\OciRegistryProtocolHandler.cs"
Edit-Text $h 'new OciPushFlow(session, RegistryUrl(context, "/"), reference.Repository);' 'new OciPushFlow(
            session, RegistryUrl(context, "/"), reference.Repository, new OciRedirectFollower(session, context.Http ?? new HttpRequestOptions()));'

$pull = "$lib\Client\OciPullFlow.cs"
$t = Read-Source $pull
$nl = if ($t.Contains("`r`n")) { "`r`n" } else { "`n" }
$a = $t.IndexOf('    private async Task<OciHttpResponse> FollowRedirectsAsync(')
$b = $t.IndexOf('    private Task<OciHttpResponse> SendAsync(')
if ($a -lt 0 -or $b -lt $a) { throw 'pull redirect block not found' }
[IO.File]::WriteAllText((Join-Path $root $pull), $t.Substring(0, $a) + $t.Substring($b))
Edit-Text $pull '        return await FollowRedirectsAsync(response, url, accept, authorization, cancellationToken);' '        return await new OciRedirectFollower(session, redirectOptions).FollowAsync(response, Request(url, accept, null), authorization, cancellationToken);'
Edit-Text $pull '    private Task<OciHttpResponse> SendAsync(Uri url, string accept, string? authorization, CancellationToken cancellationToken)
    {
        List<KeyValuePair<string, string>> headers' '    private Task<OciHttpResponse> SendAsync(Uri url, string accept, string? authorization, CancellationToken cancellationToken) =>
        session.ReceiveAsync(Request(url, accept, authorization), cancellationToken);

    private static OciHttpRequest Request(Uri url, string accept, string? authorization)
    {
        List<KeyValuePair<string, string>> headers'
Edit-Text $pull '        return session.ReceiveAsync(new OciHttpRequest("GET", url, headers, null), cancellationToken);' '        return new OciHttpRequest("GET", url, headers, null);'
Edit-Text $pull '/// Pulls one manifest or blob' '/// Pulls one manifest or blob' 
Edit-Text $pull 'and a redirect, which a registry may answer a blob with,
/// is followed with the token only while it stays on the registry''s origin (scheme, host and port), since any other
/// leads to storage that did not issue it.' 'and a redirect, which a registry may answer a blob with,
/// is followed (<see cref="OciRedirectFollower" />).'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'OciRedirectFollower.cs') (Join-Path $root "$lib\Client")
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'FitnessExt284Tests.cs') (Join-Path $root 'Curl.Extended.Protocol.OciRegistry.UnitTests')
