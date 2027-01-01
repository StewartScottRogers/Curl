using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.ConnectOnly;
using Curl.Api.EngineContracts.Headers;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Api.Info;
using Curl.Api.Options;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Proxy;
using Curl.Core;
using Curl.Core.Hsts;
using Curl.Core.Multipart;
using Curl.Original.Protocol.Http;
using Curl.Original.Protocol.Ws;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

// The handle's lifecycle: duplicate, reset, pause and dispose.
internal sealed partial class ManagedEasyTransfer
{
    /// <inheritdoc />
    public IEasyTransfer Duplicate() => new ManagedEasyTransfer(createDispatcher, shared.DuplicatedWithOwnCaches()) { cookieListItemsApplied = cookieListItemsApplied, Options = Options, ToolSettings = ToolSettings, Host = Host, TraceComponents = TraceComponents, CreateFormBoundary = CreateFormBoundary, CreateConnectOnlyConnector = CreateConnectOnlyConnector, WebSocketRandomSource = WebSocketRandomSource };

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="Info" /> starts again as a fresh handle's, keeping only the <see cref="TransferInfo.TransferId" /> and
    /// <see cref="TransferInfo.CookieList" />, as curl 8.22.0's <c>curl_easy_reset</c> calls <c>Curl_initinfo</c> (response
    /// code 0, file time -1) and keeps the handle's id and cookies (upstream tests 1532 and 1534).
    /// </remarks>
    public void Reset()
    {
        if (IsAddedToMulti)
        {
            return;
        }

        headers.Clear();
        keptAuthentication = KeptHttpAuthentication.None;
        Options = new EasyOptions();
        Info = new TransferInfo { TransferId = Info.TransferId, CookieList = Info.CookieList };
        ToolSettings = null;
        ToolInputs = null;
        ToolOutputs = null;
        ToolEvents = null;
        ToolProgress = null;
        ToolDispatch = null;
        rtspSession.ForgetSessionId();
    }

    /// <inheritdoc />
    public bool IsAddedToMulti => shared.MultiOwners.ContainsKey(this);

    /// <summary>
    /// <c>curl_easy_pause</c>: records the directions to leave paused, and a transfer waiting on a callback's
    /// pause in a direction now clear hands the callback its data again (ADR-0573). A handle with no perform running has no
    /// connection to pause, which libcurl refuses (CGR-246).
    /// </summary>
    /// <param name="directions">The directions to leave paused.</param>
    /// <returns><see cref="CurlCode.Ok" />, or <see cref="CurlCode.BadFunctionArgument" /> when no perform is running.</returns>
    public CurlCode Pause(CurlPause directions)
    {
        if (!ConnectOnly.PerformRunning)
        {
            return CurlCode.BadFunctionArgument;
        }

        pauseGate.Set(directions);
        return CurlCode.Ok;
    }

    /// <summary>
    /// <c>curl_easy_upkeep</c>: the engine's pooled connections need no keep-alive frames of their own
    /// (no HTTP/2 PING is sent on idle connections yet), so there is nothing to do.
    /// </summary>
    /// <param name="cancellationToken">Stops the upkeep.</param>
    /// <returns><see cref="CurlCode.Ok" />.</returns>
    public ValueTask<CurlCode> UpkeepAsync(CancellationToken cancellationToken) => ValueTask.FromResult(CurlCode.Ok);

    private ManagedMultiTransfer? removedFrom;

    private Task removedPerform = Task.CompletedTask;

    /// <summary>
    /// Keeps the perform <paramref name="multi" /> cancelled when it removed the handle, for <see cref="DisposeAsync" />
    /// to wait on: <c>curl_multi_remove_handle</c> is done with the transfer's connection when it returns, and this
    /// engine's cancelled perform may still be closing it, or returning it to the pool, on another thread (BL-7698).
    /// </summary>
    /// <param name="multi">The multi handle that removed this one.</param>
    /// <param name="perform">The cancelled perform, or <see langword="null" /> when it never started.</param>
    internal void KeepRemovedPerform(ManagedMultiTransfer multi, Task? perform)
    {
        removedFrom = multi;
        removedPerform = perform ?? Task.CompletedTask;
    }

    // Not from inside one of that multi handle's transfers, where the perform waited for may be the one calling.
    private async Task RemovedPerformToEndAsync()
    {
        if (removedFrom is { IsInTransferCallback: false })
        {
            await removedPerform.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>
    /// <c>curl_easy_cleanup</c>: removes the handle from the multi handle it is still in, cancelling its perform, as
    /// libcurl's <c>curl_easy_cleanup</c> calls <c>curl_multi_remove_handle</c> (upstream test753, BL-2636), waits for a
    /// perform a removal cancelled to end (<see cref="KeepRemovedPerform" />), hands the HSTS
    /// cache to <c>CURLOPT_HSTSWRITEFUNCTION</c> (<see cref="SaveHstsToCallback" />),
    /// writes the handle's alt-svc cache to its <c>CURLOPT_ALTSVC</c> file (<see cref="SaveAltSvcAsync" />) and the cookies of the last HTTP perform to its
    /// <c>CURLOPT_COOKIEJAR</c> file (<see cref="SaveCookieJarAsync" />),
    /// takes the attached share handle's cookie lock for libcurl's cookie flush and detaches from it, then closes the
    /// connection a connect-only perform left open or upgraded, if any, the handle's WebSocket connection, if any, and the handle's own idle pooled connections
    /// (<see cref="OwnTheConnectionsOpened" />), as libcurl closes the handle's connection cache,
    /// and last the <c>--doh-url</c> connections kept in the handle's own cache; those kept in a multi handle's or a
    /// share handle's cache stay until it is cleaned up (ADR-1458).
    /// </summary>
    /// <returns>A task that completes once they are closed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (shared.MultiOwners.TryGetValue(this, out ManagedMultiTransfer? multi))
        {
            _ = multi.Remove(this);
        }

        await RemovedPerformToEndAsync().ConfigureAwait(false);
        SaveHstsToCallback();
        await SaveAltSvcAsync().ConfigureAwait(false);
        await SaveCookieJarAsync().ConfigureAwait(false);
        optionShare?.LockCookies(this, 1);
        optionShare = ManagedShareHandle.Reattach(optionShare, named: null, this);
        await (connectOnly?.CloseAsync() ?? ValueTask.CompletedTask).ConfigureAwait(false);
        await (webSocket?.CloseAsync() ?? ValueTask.CompletedTask).ConfigureAwait(false);
        await (ToolSettings is not null ? shared.EngineWide : shared).Connections.CloseIdleOwnedByAsync(this).ConfigureAwait(false);
        await shared.DohResolver.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Writes the cookies of the last HTTP perform to its <c>CURLOPT_COOKIEJAR</c> file, as libcurl does at cleanup (CGR-258, BL-3787); nothing when no perform had a jar.</summary>
    /// <returns>A task that completes once the file is written.</returns>
    private Task SaveCookieJarAsync() => handleCookieJar?.WriteCookieJarAsync(Host.FileSystem, Host.JarPrintTarget(), shared.TimeProvider.GetUtcNow()) ?? Task.CompletedTask;

    /// <summary>Writes the handle's alt-svc cache to its <c>CURLOPT_ALTSVC</c> file, as libcurl does at cleanup (BL-2671); nothing when no perform opened one.</summary>
    /// <returns>A task that completes once the file is written.</returns>
    private Task SaveAltSvcAsync() => handleAltSvc?.WriteAsync(Host.FileSystem) ?? Task.CompletedTask;
}
