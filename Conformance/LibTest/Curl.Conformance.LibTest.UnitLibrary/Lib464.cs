using System.Net.Sockets;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib464.c</c>: binds a UDP socket on the loopback address as the DNS server, then performs the case's URL, verbose
/// and without certificate checks, with a <c>CURLOPT_RESOLVER_START_FUNCTION</c> that lets the plain address lookup
/// (resolver state 0) go on and vetoes the <c>HTTPS</c> record lookup (a resolver state). The transfer must end
/// <c>CURLE_COULDNT_CONNECT</c>, the callback must have seen the <c>HTTPS</c> lookup and have run twice, and no datagram
/// may have reached the socket within 200 ms. Each broken expectation is written on stderr. Upstream also puts the socket's
/// address in <c>CURL_DNS_SERVER</c>; a libcurl handle here has no such variable to read, so the process's environment is
/// left alone.
/// </summary>
/// <param name="openDnsServerSocket">Opens the program's UDP socket.</param>
public sealed class Lib464(Func<ILib464DnsServerSocket> openDnsServerSocket) : ILibTest
{
    private const int DatagramWaitMicroseconds = 200000;

    private readonly Func<ILib464DnsServerSocket> openDnsServerSocket = openDnsServerSocket ?? throw new ArgumentNullException(nameof(openDnsServerSocket));

    /// <inheritdoc/>
    public string ProgramName => "lib464";

    /// <inheritdoc/>
    public async Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ILib464DnsServerSocket? dnsServer = TryOpen(context.StandardError);
        if (dnsServer is null)
        {
            return LibTestResult.FromCurlCode(LibTestErrorCodes.MajorBad);
        }

        using (dnsServer)
        {
            return await LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, dnsServer, cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <summary>The program's body after <c>curl_global_init</c>, with its socket bound.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="dnsServer">The program's bound socket.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches its cleanup.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, ILib464DnsServerSocket dnsServer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(dnsServer);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            var announces = new ResolverAnnounces();
            _ = steps.EasySetOptions(
                easy,
                [
                    (CurlOption.Url, context.Url),
                    (CurlOption.Verbose, 1L),
                    (CurlOption.SslVerifypeer, 0L),
                    (CurlOption.SslVerifyhost, 0L),
                    (CurlOption.ResolverStartFunction, (ResolverStartCallback)announces.Announce),
                ]);
            steps.Result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
            steps.Result = CheckPerformed(context.StandardError, steps.Result, announces, dnsServer);
        }
    }

    private static CurlCode CheckPerformed(TextWriter error, CurlCode performed, ResolverAnnounces announces, ILib464DnsServerSocket dnsServer)
    {
        if (performed != CurlCode.CouldntConnect)
        {
            error.Write($"curl_easy_perform should have returned CURLE_COULDNT_CONNECT but instead returned error {(int)performed}\n");
            return performed == CurlCode.Ok ? LibTestErrorCodes.Failure : performed;
        }

        if (!announces.SawResolverState)
        {
            error.Write("the HTTPS RR resolver-start announce never happened, this test needs asyn-rr support\n");
            return LibTestErrorCodes.Failure;
        }

        if (announces.Count != 2)
        {
            error.Write($"Unexpected number of callbacks: {announces.Count}\n");
            return LibTestErrorCodes.Failure;
        }

        if (dnsServer.DatagramArrivesWithin(DatagramWaitMicroseconds))
        {
            error.Write("the HTTPS RR query was sent on the wire before the resolver-start callback could veto it\n");
            return LibTestErrorCodes.Failure;
        }

        return CurlCode.Ok;
    }

    // dnssock = socket(); bind(); getsockname(): each failure is MAJOR_BAD with its own line, and ends the program.
    private ILib464DnsServerSocket? TryOpen(TextWriter error)
    {
        ILib464DnsServerSocket socket;
        try
        {
            socket = openDnsServerSocket();
        }
        catch (SocketException)
        {
            error.Write("socket creation error\n");
            return null;
        }

        string? failure = Bind(socket);
        if (failure is null)
        {
            return socket;
        }

        error.Write(failure);
        socket.Dispose();
        return null;
    }

    private static string? Bind(ILib464DnsServerSocket socket)
    {
        try
        {
            socket.BindToLoopback();
        }
        catch (SocketException)
        {
            return "bind() failed\n";
        }

        try
        {
            _ = socket.LocalPort;
        }
        catch (SocketException)
        {
            return "getsockname() failed\n";
        }

        return null;
    }

    // t464_resolver_start_cb: counts each announce, vetoes the one that carries a resolver state (the HTTPS RR side-channel).
    private sealed class ResolverAnnounces
    {
        public int Count { get; private set; }

        public bool SawResolverState { get; private set; }

        public int Announce(nint resolverState)
        {
            Count++;
            SawResolverState |= resolverState != 0;
            return resolverState != 0 ? 1 : 0;
        }
    }
}
