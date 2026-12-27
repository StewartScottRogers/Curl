namespace Curl.Original.Protocol.Http;

[TestClass]
public sealed class ZzStressTemp
{
    [TestMethod]
    public async Task Stress()
    {
        foreach (var width in new[] { 1, 32, 128 })
        {
            var failures = 0;
            var runs = 0;
            var first = string.Empty;
            while (runs < 640)
            {
                await Task.WhenAll(Enumerable.Range(0, width).Select(_ => Task.Run(async () =>
                {
                    try
                    {
                        await new Http2ContinueWaitStatusTests().ExecuteAsync_ASendFailsAfterA200WhileTheBodyWaitedForWindow_DeliversTheResponseThenFailsWith55();
                    }
                    catch (Exception exception)
                    {
                        Interlocked.Increment(ref failures);
                        first = exception.Message;
                    }
                })));
                runs += width;
            }

            Console.WriteLine($"stress width {width}: {runs} runs, {failures} failures {first}");
        }
    }
}
