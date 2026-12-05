using System.Text.Json;

namespace Curl.Console;

/// <summary>
/// Pins the thread-pool option this host's runtime configuration carries (BL-6299, ADR-1539): a multi-driven
/// transfer's pool thread blocks on a task until a perform runs its callback, and the pool adds a thread for such a
/// wait at any memory load only with <c>System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage</c> set.
/// </summary>
[TestClass]
public sealed class HostRuntimeConfigTests
{
    [TestMethod]
    public void RuntimeConfig_Built_LetsThePoolAddThreadsForBlockedWaitsAtAnyMemoryLoad()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "curl.runtimeconfig.json");
        using JsonDocument config = JsonDocument.Parse(File.ReadAllText(path));

        JsonElement options = config.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");

        Assert.IsTrue(options.GetProperty("System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage").GetBoolean());
    }
}
