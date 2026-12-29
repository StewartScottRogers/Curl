namespace Curl.Networking;

/// <summary>
/// Runs a test only where the base class library's <c>SslStream</c> offers TLS 1.3 as a client: Linux, and Windows from Windows 11
/// and Windows Server 2022 on. Earlier Windows versions have no TLS 1.3 in Schannel, and on macOS <c>SslStream</c> offers it only by
/// an opt-in. Elsewhere the test is reported as skipped; where it runs, a TLS 1.3 handshake that fails, fails the test (BL-7565).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class RunsOnlyWhereSslStreamOffersTls13Attribute : ConditionBaseAttribute
{
    private const int WindowsServer2022Build = 20348;

    /// <summary>Initializes the attribute so the test runs only where <c>SslStream</c> offers TLS 1.3.</summary>
    public RunsOnlyWhereSslStreamOffersTls13Attribute()
        : base(ConditionMode.Include)
    {
        IgnoreMessage = "SslStream offers no TLS 1.3 on this operating system.";
    }

    /// <summary>Gets whether <c>SslStream</c> offers TLS 1.3 on this operating system.</summary>
    public override bool IsConditionMet => OperatingSystem.IsLinux() || OperatingSystem.IsWindowsVersionAtLeast(10, 0, WindowsServer2022Build);

    /// <summary>Gets the group condition attributes of this kind are combined in, apart from <c>OSCondition</c>'s.</summary>
    public override string GroupName => nameof(RunsOnlyWhereSslStreamOffersTls13Attribute);
}
