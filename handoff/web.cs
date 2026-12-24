#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;

// usage: web <port> <log file> <h1|h2> [user file]
var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o => o.ListenLocalhost(int.Parse(args[0]), l => l.Protocols = args[2] == "h2" ? HttpProtocols.Http2 : HttpProtocols.Http1));
var app = builder.Build();
app.Run(async context =>
{
    var request = context.Request;
    File.AppendAllText(args[1], $"{request.Method} {request.Path}\n" + string.Concat(request.Headers.Select(h => $"  {h.Key}: {h.Value}\n")));
    var connect = context.Features.Get<IHttpExtendedConnectFeature>();
    if (connect is { IsExtendedConnect: true })
    {
        var stream = await connect.AcceptAsync();
        await stream.WriteAsync(new byte[] { 0x81, 2, (byte)'h', (byte)'i', 0x88, 2, 3, 232 });
        await stream.FlushAsync();
        await Task.Delay(1000);
        return;
    }

    if (request.Path == "/login")
    {
        context.Response.Headers.SetCookie = $"sid={File.ReadAllText(args[3]).Trim()}; path=/";
        await context.Response.WriteAsync("logged in\n");
    }
    else if (request.Path == "/me")
    {
        context.Response.Headers.CacheControl = "private,max-age=600";
        await context.Response.WriteAsync($"ck={request.Headers.Cookie}\n");
    }
    else
    {
        await context.Response.WriteAsync("the page\n");
    }
});
app.Run();
