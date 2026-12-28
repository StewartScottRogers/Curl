using Curl.Api.Options.Proxy;
using Curl.Core;
using Curl.Protocol.Abstractions;
using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

internal static partial class EngineComposition
{
    /// <summary>
    /// The <c>-v</c> info line curl writes when a proxy comes from the environment (BL-3740, CGR-211):
    /// <c>Uses proxy env variable &lt;name&gt; == '&lt;value&gt;'</c>. Nothing when <c>-x</c> or
    /// <c>--preproxy</c> was given, or the transfer goes direct.
    /// </summary>
    /// <param name="selector">The selector that read the environment.</param>
    /// <param name="proxyOptions">The handle's proxy options.</param>
    /// <param name="scheme">The transfer URL's scheme.</param>
    /// <param name="chosen">The proxy the selection chose, or <see langword="null" /> for a direct connection.</param>
    /// <param name="reportInfo">Writes one <c>-v</c> info line.</param>
    internal static void ReportEnvironmentProxy(ProxySelector selector, EasyProxyOptions proxyOptions, string scheme, ProxyEndpoint? chosen, Action<string> reportInfo)
    {
        if (EnvironmentProxyInfoLine(selector, proxyOptions, scheme, chosen) is { } line)
        {
            reportInfo(line);
        }
    }

    /// <summary>The line <see cref="ReportEnvironmentProxy" /> writes, or <see langword="null" /> when none is.</summary>
    /// <param name="selector">The selector that read the environment.</param>
    /// <param name="proxyOptions">The handle's proxy options.</param>
    /// <param name="scheme">The transfer URL's scheme.</param>
    /// <param name="chosen">The proxy the selection chose, or <see langword="null" /> for a direct connection.</param>
    /// <returns>The line, or <see langword="null" />.</returns>
    internal static string? EnvironmentProxyInfoLine(ProxySelector selector, EasyProxyOptions proxyOptions, string scheme, ProxyEndpoint? chosen) =>
        chosen is null ? null : EnvironmentProxyInfoLine(selector, proxyOptions, scheme);

    /// <summary>
    /// Writes with <paramref name="reportInfo" /> what curl 8.24.0's <c>-v</c> says before a transfer whose proxy it
    /// refuses: the <c>Uses proxy env variable</c> line when the text came from the environment, then the refusal
    /// itself, except for a name IDNA cannot convert, whose refusal only the closing line gives (BL-7407).
    /// A refused <c>-U</c> writes nothing: curl reads it before it looks for a proxy.
    /// </summary>
    /// <param name="selector">The selector that read the environment.</param>
    /// <param name="proxyOptions">The handle's proxy options.</param>
    /// <param name="scheme">The transfer URL's scheme.</param>
    /// <param name="refusal">Why the proxy was refused.</param>
    /// <param name="reportInfo">Writes one <c>* </c> line.</param>
    internal static void ReportRefusedProxy(ProxySelector selector, EasyProxyOptions proxyOptions, string scheme, TransferResult refusal, Action<string> reportInfo)
    {
        if (ReferenceEquals(refusal, TransferProxySelection.NulInProxyUserFailure))
        {
            return;
        }

        if (EnvironmentProxyInfoLine(selector, proxyOptions, scheme) is { } line)
        {
            reportInfo(line);
        }

        if (refusal.ExitCode != CurlExitCode.UrlMalformat)
        {
            reportInfo(refusal.ErrorMessage!);
        }
    }

    /// <summary>The line naming the environment variable that gave the proxy text; <see langword="null" /> when an option did or no variable is set.</summary>
    private static string? EnvironmentProxyInfoLine(ProxySelector selector, EasyProxyOptions proxyOptions, string scheme) =>
        proxyOptions.Proxy is null
        && string.IsNullOrEmpty(proxyOptions.PreProxy)
        && selector.TryFindProxyVariable(scheme, out string? name, out string? value)
            ? $"Uses proxy env variable {name} == '{value}'"
            : null;

    /// <summary>
    /// Whether <c>--trace-config</c> turned on curl's <c>[DNS]</c> lines: <c>dns</c>, <c>network</c>
    /// (measured, BL-1103 Notes) and <c>all</c> do; <c>doh</c> alone writes none (curl 8.24.0, BL-7437).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesDns(EngineTraceComponents traces) =>
        traces.Components.Contains("dns") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether the resolver's lines have to reach the resolving transfer: under <see cref="TracesDns" />, and under
    /// <c>doh</c> alone for the DoH resolver's own lines.
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the resolver is given the transfer's events.</returns>
    internal static bool TracesResolver(EngineTraceComponents traces) =>
        TracesDns(traces) || traces.Components.Contains("doh");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SETUP]</c> lines are written: <c>setup</c> or <c>all</c> is among the
    /// trace components, which <c>-vv</c> and up put there too (measured, BL-1103 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSetup(EngineTraceComponents traces) =>
        traces.Components.Contains("setup") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[HAPROXY]</c> lines are written: <c>haproxy</c>, <c>proxy</c> or
    /// <c>all</c> is among the trace components, which <c>-vvvv</c> puts there too; <c>network</c>
    /// does not turn them on (measured, BL-1160 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHaproxy(EngineTraceComponents traces) =>
        traces.Components.Contains("haproxy") || traces.Components.Contains("proxy") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SOCKS]</c> lines are written: <c>socks</c>, <c>proxy</c> or a
    /// <c>--trace-config all</c> is among the trace components; neither <c>network</c> nor the
    /// <c>all</c> that <c>-vvvv</c> puts there turns them on (measured, BL-1191 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSocks(EngineTraceComponents traces) =>
        traces.Components.Contains("socks")
        || traces.Components.Contains("proxy")
        || (traces.Components.Contains("all") && !traces.VerbosityComponents.Contains("all"));

    /// <summary>
    /// Whether curl 8.21.0's <c>[HTTP-PROXY]</c> lines are written: <c>http-proxy</c>, <c>proxy</c> or
    /// a <c>--trace-config all</c> is among the trace components; neither <c>network</c> nor the
    /// <c>all</c> that <c>-vvvv</c> puts there turns them on (measured, BL-1193 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHttpProxy(EngineTraceComponents traces) => TracesProxyComponent(traces, "http-proxy");

    /// <summary>
    /// Whether curl 8.21.0's <c>[H1-PROXY]</c> lines are written: <c>h1-proxy</c>, <c>proxy</c> or a
    /// <c>--trace-config all</c> is among the trace components; neither <c>network</c> nor the
    /// <c>all</c> that <c>-vvvv</c> puts there turns them on (measured, BL-1193 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesH1Proxy(EngineTraceComponents traces) => TracesProxyComponent(traces, "h1-proxy");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SSL]</c> lines are written around an origin's TLS handshake:
    /// <c>ssl</c>, <c>network</c> or <c>all</c> is among the trace components, which <c>-vvvv</c> puts
    /// there too; <c>proxy</c> and <c>tls</c> do not (measured, BL-1287 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSsl(EngineTraceComponents traces) =>
        traces.Components.Contains("ssl") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SSL-PROXY]</c> lines are written around an HTTPS proxy's TLS handshake:
    /// <c>proxy</c> or a <c>--trace-config all</c> is among the trace components; neither <c>ssl</c>,
    /// <c>network</c> nor the <c>all</c> that <c>-vvvv</c> puts there turns them on (measured, BL-1287 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSslProxy(EngineTraceComponents traces) =>
        traces.Components.Contains("proxy")
        || (traces.Components.Contains("all") && !traces.VerbosityComponents.Contains("all"));

    private static bool TracesProxyComponent(EngineTraceComponents traces, string component) =>
        traces.Components.Contains(component)
        || traces.Components.Contains("proxy")
        || (traces.Components.Contains("all") && !traces.VerbosityComponents.Contains("all"));

    /// <summary>
    /// Whether curl 8.21.0's <c>[HAPPY-EYEBALLS]</c> lines are written: <c>happy-eyeballs</c>,
    /// <c>network</c> or <c>all</c> is among the trace components, which <c>-vvvv</c> puts there too
    /// (measured, BL-1161 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHappyEyeballs(EngineTraceComponents traces) =>
        traces.Components.Contains("happy-eyeballs") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[TCP]</c> lines are written: <c>tcp</c>, <c>network</c> or <c>all</c> is
    /// among the trace components, which <c>-vvvv</c> puts there too (measured, BL-1161 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesTcp(EngineTraceComponents traces) =>
        traces.Components.Contains("tcp") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[TIMER]</c> lines are written: <c>timer</c>, <c>network</c> or <c>all</c>
    /// is among the trace components, which <c>-vvvv</c> puts there too (measured, BL-1186 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesTimer(EngineTraceComponents traces) =>
        traces.Components.Contains("timer") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[HTTPS-CONNECT]</c> lines are written: <c>https-connect</c> or <c>all</c>
    /// is among the trace components, which <c>-vvvv</c> puts there too; neither <c>network</c> nor
    /// <c>proxy</c> turns them on (measured, BL-1192 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHttpsConnect(EngineTraceComponents traces) =>
        traces.Components.Contains("https-connect") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// The HTTP version curl 8.21.0's <c>[HTTPS-CONNECT]</c> filter names for its first attempt:
    /// <c>h1</c> under <c>--http1.0</c> and <c>--http1.1</c>, <c>h3</c> under <c>--http3</c> and
    /// <c>--http3-only</c>, else <c>h2</c> (measured for none and <c>--http1.1</c>, BL-1192 Notes).
    /// </summary>
    /// <param name="version">The option group's HTTP version, <see cref="HttpVersion.None" /> when no version option was given.</param>
    /// <returns>The version's name.</returns>
    internal static string HttpsConnectFirstAttemptVersionOf(HttpVersion version) =>
        version switch
        {
            HttpVersion.Http10 or HttpVersion.Http11 => "h1",
            HttpVersion.Http3 or HttpVersion.Http3Only => "h3",
            _ => "h2",
        };

    /// <summary>
    /// Whether curl 8.21.0's <c>[READ]</c> lines are written: <c>read</c> or <c>all</c> is among the
    /// trace components, which <c>-vvv</c> and up put there too; <c>network</c> does not turn them on
    /// (measured, BL-1103 and BL-1159 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesRead(EngineTraceComponents traces) =>
        traces.Components.Contains("read") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[MULTI]</c> transfer engine lines are written: <c>multi</c>, <c>network</c>
    /// or <c>all</c> is among the trace components, which <c>-vvvv</c> puts there too (measured, BL-1103
    /// and BL-1188 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesMulti(EngineTraceComponents traces) =>
        traces.Components.Contains("multi") || traces.Components.Contains("network") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[WRITE]</c> client writer lines are written: <c>write</c> or <c>all</c> is
    /// among the trace components, which <c>-vvv</c> and up put there too; <c>network</c> does not turn them
    /// on (measured, BL-1103 and BL-1187 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesWrite(EngineTraceComponents traces) =>
        traces.Components.Contains("write") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[FTP]</c> lines are written: <c>ftp</c>, <c>protocol</c> or
    /// <c>all</c> is among the trace components, which <c>-vv</c> and up put there too (measured,
    /// BL-1162 Notes).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesFtp(EngineTraceComponents traces) =>
        traces.Components.Contains("ftp") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SMTP]</c> lines are written: <c>smtp</c>, <c>protocol</c> or
    /// <c>all</c> is among the trace components, which <c>-vv</c> and up put there too (BL-1163).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSmtp(EngineTraceComponents traces) =>
        traces.Components.Contains("smtp") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[WS]</c> lines are written: <c>ws</c>, <c>protocol</c> or <c>all</c>
    /// is among the trace components, which <c>-vv</c> and up put there too (BL-1164).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesWs(EngineTraceComponents traces) =>
        traces.Components.Contains("ws") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[SSH]</c> lines are written: <c>ssh</c>, <c>protocol</c> or <c>all</c>
    /// is among the trace components, which <c>-vv</c> and up put there too (BL-1166).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesSsh(EngineTraceComponents traces) =>
        traces.Components.Contains("ssh") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[HTTP/2]</c> frame lines are written: <c>http/2</c>, <c>protocol</c> or
    /// <c>all</c> is among the trace components, which <c>-vv</c> and up put there too (BL-1167).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHttp2(EngineTraceComponents traces) =>
        traces.Components.Contains("http/2") || traces.Components.Contains("protocol") || traces.Components.Contains("all");

    /// <summary>
    /// Whether curl 8.21.0's <c>[HTTP/3]</c> stream lines are written: <c>http/3</c>, <c>protocol</c> or
    /// <c>all</c> is among the trace components, which <c>-vv</c> and up put there too (BL-1168).
    /// </summary>
    /// <param name="traces">The run's <c>--trace-config</c> components.</param>
    /// <returns><see langword="true" /> when the lines are written.</returns>
    internal static bool TracesHttp3(EngineTraceComponents traces) =>
        traces.Components.Contains("http/3") || traces.Components.Contains("protocol") || traces.Components.Contains("all");
}
