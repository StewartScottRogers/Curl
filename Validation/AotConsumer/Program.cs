using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Api;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

// BL-6870: does a real loopback transfer through the packed Surly.Curl.Api and through the packed
// Surly.Libcurl, and exits 0 only when both got the body the loopback server sent.
const string ExpectedBody = "hello from the aot consumer";

using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(60));
using TcpListener listener = new(IPAddress.Loopback, 0);
listener.Start();
int port = ((IPEndPoint)listener.LocalEndpoint).Port;
string url = $"http://127.0.0.1:{port}/aot";

Task server = ServeTwoRequestsAsync(listener, timeout.Token);

string apiBody = await FetchThroughApiAsync(url, timeout.Token);
Console.WriteLine($"Curl.Api got: {apiBody}");

string libcurlBody = await FetchThroughLibcurlAsync(url, timeout.Token);
Console.WriteLine($"Libcurl got: {libcurlBody}");

await server;

if (apiBody != ExpectedBody || libcurlBody != ExpectedBody)
{
    Console.Error.WriteLine("A transfer did not return the expected body.");
    return 1;
}

Console.WriteLine("AOT consumer: both transfers succeeded.");
return 0;

static async Task<string> FetchThroughApiAsync(string url, CancellationToken cancellationToken)
{
    await using CurlClient client = CurlClient.Create();
    CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, url), cancellationToken);
    await using Stream body = response.Body;
    using StreamReader reader = new(body, Encoding.UTF8);
    return await reader.ReadToEndAsync(cancellationToken);
}

static async Task<string> FetchThroughLibcurlAsync(string url, CancellationToken cancellationToken)
{
    StringBuilder received = new();
    WriteCallback onBody = data =>
    {
        received.Append(Encoding.UTF8.GetString(data));
        return data.Length;
    };

    await using CurlLibrary library = CurlGlobal.Init();
    using CurlEasy easy = library.EasyInit();
    easy.SetOption(CurlOption.Url, url);
    easy.SetOption(CurlOption.Writefunction, onBody);
    CurlCode code = await easy.PerformAsync(cancellationToken);
    return code == CurlCode.Ok ? received.ToString() : $"Libcurl failed with {code}";
}

static async Task ServeTwoRequestsAsync(TcpListener listener, CancellationToken cancellationToken)
{
    byte[] response = Encoding.ASCII.GetBytes(
        $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {ExpectedBody.Length}\r\nConnection: close\r\n\r\n{ExpectedBody}");
    for (int served = 0; served < 2; served++)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken);
        NetworkStream stream = client.GetStream();
        byte[] request = new byte[8192];
        int total = 0;
        while (total < request.Length && !Encoding.ASCII.GetString(request, 0, total).Contains("\r\n\r\n", StringComparison.Ordinal))
        {
            int read = await stream.ReadAsync(request.AsMemory(total), cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        await stream.WriteAsync(response, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }
}
