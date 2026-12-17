using System.Runtime.CompilerServices;

namespace Curl.Conformance;

internal static partial class UpstreamPerlCommandScripts
{
    [ModuleInitializer]
    internal static void RegisterTest3772Script() =>
        Register(UpstreamTest3772Script.ScriptName, new UpstreamTest3772Script(TimeProvider.System).RunAsync);
}
