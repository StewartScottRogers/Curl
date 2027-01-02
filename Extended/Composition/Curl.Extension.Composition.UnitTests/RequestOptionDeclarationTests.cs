using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>
/// Every extended scheme names the request options it understands, and any other is refused with exit 4 before anything
/// is connected (EXT-312, EXT-324, ADR-2006, ADR-2058). The services are <see langword="null" />, so a handler that ran would fail.
/// </summary>
[TestClass]
public sealed class RequestOptionDeclarationTests
{
    private const RequestOptions Authorized = RequestOptions.Credentials | RequestOptions.BearerToken;

    private const RequestOptions Sent = RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Credentials;

    private const RequestOptions Headed = Sent | Authorized | RequestOptions.Header | RequestOptions.Cookie;

    private const RequestOptions Storage = Headed | RequestOptions.Form | RequestOptions.Head | RequestOptions.Method | RequestOptions.TimeCondition | RequestOptions.Append;

    // A new scheme fails this table until it says here, and in its handler, which options it understands.
    private static readonly Dictionary<string, RequestOptions> UnderstoodByScheme = new(StringComparer.Ordinal)
    {
        ["amqp"] = Sent,
        ["amqp1"] = Sent,
        ["az"] = Storage,
        ["coap"] = Sent | Authorized | RequestOptions.Method,
        ["dns"] = RequestOptions.None,
        ["gs"] = Storage,
        ["grpc"] = Sent | RequestOptions.Header,
        ["kafka"] = Sent | Authorized,
        ["mcp"] = Authorized | RequestOptions.Data | RequestOptions.Header,
        ["memcached"] = Sent,
        ["mqtt5"] = Headed,
        ["nats"] = Sent,
        ["oci"] = Storage,
        ["redis"] = Sent,
        ["s3"] = Storage,
        ["signalr"] = Headed,
        ["smb"] = RequestOptions.Credentials | RequestOptions.UploadFile | RequestOptions.Head | RequestOptions.Append,
        ["socketio"] = Headed,
        ["stomp"] = Sent | RequestOptions.Header,
        ["syslog"] = Sent,
        ["webtransport"] = Headed,
        ["xmpp"] = Sent,
        [string.Empty] = Headed, // the curl-proto helper, whose schemes are those of the programs found
    };

    [TestMethod]
    public void EveryCatalogueHandler_DeclaresTheOptionsTheTableGivesItsScheme()
    {
        foreach (IProtocolHandler handler in Handlers())
        {
            string scheme = handler.SupportedSchemes.FirstOrDefault() ?? string.Empty;
            Assert.IsInstanceOfType<IDeclaresRequestOptions>(handler, $"{scheme} declares no request options");
            Assert.IsTrue(UnderstoodByScheme.TryGetValue(scheme, out RequestOptions expected), $"add {scheme} to the table");
            Assert.AreEqual(expected, ((IDeclaresRequestOptions)handler).UnderstoodRequestOptions, scheme);
        }
    }

    [TestMethod]
    public async Task Create_EveryOptionAHandlerDoesNotUnderstand_IsRefusedWithExit4BeforeAnythingIsConnected()
    {
        foreach (IProtocolHandler handler in ExtendedProtocolHandlers.Create(new(null!, null!, null!, null!)))
        {
            // The table, not the handler, says what is understood: a declaration composition cannot see fails here.
            RequestOptions understood = UnderstoodByScheme[handler.SupportedSchemes.FirstOrDefault() ?? string.Empty];
            foreach (string scheme in handler.SupportedSchemes.DefaultIfEmpty("helper"))
            {
                foreach ((RequestOptions option, TransferContext context) in Carrying(CurlUrl.Parse($"{scheme}://host/x")))
                {
                    if (understood.HasFlag(option))
                    {
                        continue;
                    }

                    TransferResult result = await handler.ExecuteAsync(context);

                    Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode, $"{scheme} {option}: {result.ErrorMessage}");
                    StringAssert.StartsWith(result.ErrorMessage, $"{scheme}:// does not support -");
                }
            }
        }
    }

    private static IEnumerable<IProtocolHandler> Handlers() =>
        ExtendedProtocolHandlers.Create(new(null!, null!, null!, null!)).Select(Built);

    private static IProtocolHandler Built(IProtocolHandler composed)
    {
        IProtocolHandler inner = ((ControlCharacterEscapingProtocolHandler)composed).ExtensionHandler;
        return (inner as StartLengthUploadProtocolHandler)?.ExtensionHandler ?? inner;
    }

    private static IEnumerable<(RequestOptions, TransferContext)> Carrying(CurlUrl url)
    {
        yield return (RequestOptions.Form, new() { Url = url, Output = Stream.Null, Http = new() { Body = new BytesBody("a"u8.ToArray(), "text/plain") } });
        yield return (RequestOptions.TimeCondition, new() { Url = url, Output = Stream.Null, TimeCondition = new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince) });
        yield return (RequestOptions.Data, new() { Url = url, Output = Stream.Null, PostData = "a"u8.ToArray() });
        yield return (RequestOptions.UploadFile, new() { Url = url, Output = Stream.Null, Upload = Stream.Null });
        yield return (RequestOptions.Head, new() { Url = url, Output = Stream.Null, NoBody = true });
        yield return (RequestOptions.Method, new() { Url = url, Output = Stream.Null, Http = new() { CustomMethod = "DELETE" } });
        yield return (RequestOptions.Header, new() { Url = url, Output = Stream.Null, Http = new() { Headers = ["X-A: b"] } });
        yield return (RequestOptions.Cookie, new() { Url = url, Output = Stream.Null, Http = new() { CookieStrings = "c=d" } });
        yield return (RequestOptions.Credentials, new() { Url = url, Output = Stream.Null, Credentials = new System.Net.NetworkCredential("u", "p") });
        yield return (RequestOptions.BearerToken, new() { Url = url, Output = Stream.Null, Http = new() { BearerToken = "t" } });
        yield return (RequestOptions.Quote, new() { Url = url, Output = Stream.Null, QuoteCommands = ["noop"] });
    }
}
