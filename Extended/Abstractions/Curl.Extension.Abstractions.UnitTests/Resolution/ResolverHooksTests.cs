using System.Net;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Resolution;

[TestClass]
public sealed class ResolverHooksTests
{
    private static readonly ExtensionOption Dot = new("example-dot", ExtensionOptionArgument.Value, "Resolve over DNS-over-TLS");

    private static readonly ExtensionOption Odoh = new("example-odoh", ExtensionOptionArgument.Value, "Resolve over Oblivious DoH");

    [TestMethod]
    public void ActivatedBy_WithNoExtensionOptionGiven_GivesCurlsResolverBack()
    {
        NamedResolver curls = new();

        ResolverHooks hooks = ResolverHooks.ActivatedBy(ExtensionOptionValues.None, [ExampleHook.ActivatedBy(Dot, new ExampleHook(Dot))], dohUrlGiven: false);

        Assert.IsNull(hooks.Hook);
        Assert.AreSame(curls, hooks.ResolverOver(curls));
        Assert.IsNull(ResolverHooks.None.Hook);
        Assert.AreSame(curls, ResolverHooks.None.ResolverOver(curls));
    }

    [TestMethod]
    public void ActivatedBy_WithOnlyDohUrlGiven_GivesCurlsResolverBack()
    {
        NamedResolver curls = new();

        ResolverHooks hooks = ResolverHooks.ActivatedBy(ExtensionOptionValues.None, [ExampleHook.ActivatedBy(Dot, new ExampleHook(Dot))], dohUrlGiven: true);

        Assert.IsNull(hooks.Hook);
        Assert.AreSame(curls, hooks.ResolverOver(curls));
    }

    [TestMethod]
    public void ActivatedBy_WithItsOptionGiven_GivesTheHooksResolverOverCurls()
    {
        NamedResolver curls = new();
        ExampleHook hook = new(Dot);

        ResolverHooks hooks = ResolverHooks.ActivatedBy(ValuesOf(Dot), [ExampleHook.ActivatedBy(Dot, hook), ExampleHook.ActivatedBy(Odoh, new ExampleHook(Odoh))], dohUrlGiven: false);

        Assert.AreSame(hook, hooks.Hook);
        Assert.AreSame(hook.Resolver, hooks.ResolverOver(curls));
        Assert.AreSame(curls, hook.GivenResolver);
    }

    [TestMethod]
    public void ActivatedBy_WithAnExtensionResolverAndDohUrl_FailsNamingBoth()
    {
        ExtensionHookConflictException failure = Assert.ThrowsExactly<ExtensionHookConflictException>(() => ResolverHooks.ActivatedBy(
            ValuesOf(Dot),
            [ExampleHook.ActivatedBy(Dot, new ExampleHook(Dot))],
            dohUrlGiven: true));

        StringAssert.StartsWith(failure.Message, "the options --example-dot and --doh-url each supply the resolver a transfer looks host names up with; give only one of them");
    }

    [TestMethod]
    public void ActivatedBy_WithTwoExtensionsClaimingTheResolver_FailsNamingBothOptions()
    {
        ExtensionHookConflictException failure = Assert.ThrowsExactly<ExtensionHookConflictException>(() => ResolverHooks.ActivatedBy(
            ValuesOf(Dot, Odoh),
            [ExampleHook.ActivatedBy(Dot, new ExampleHook(Dot)), ExampleHook.ActivatedBy(Odoh, new ExampleHook(Odoh))],
            dohUrlGiven: false));

        StringAssert.StartsWith(failure.Message, "the options --example-dot and --example-odoh each supply the resolver a transfer looks host names up with; give only one of them");
    }

    [TestMethod]
    public void CheckedBy_AHookThatTakesTheCertificateChecks_IsHandedThem()
    {
        NamedResolver curls = new();
        CertificateCheckHooks checks = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, []);
        CheckTakingHook hook = new();

        IDnsResolver resolver = ResolverHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook], dohUrlGiven: false).CheckedBy(checks).ResolverOver(curls);

        Assert.AreSame(curls, resolver);
        Assert.AreSame(checks, hook.GivenChecks);
    }

    [TestMethod]
    public void Through_ASelector_IsHandedToTheHookBesideTheCertificateChecks()
    {
        CertificateCheckHooks checks = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, []);
        EndpointProxySelector selector = EndpointProxySelection.Always(null);
        CheckTakingHook hook = new();
        ResolverHooks hooks = ResolverHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook], dohUrlGiven: false);

        _ = hooks.CheckedBy(checks).Through(selector).ResolverOver(new NamedResolver());
        Assert.AreSame(checks, hook.GivenChecks);
        Assert.AreSame(selector, hook.GivenSelector);

        _ = hooks.Through(selector).CheckedBy(checks).ResolverOver(new NamedResolver());
        Assert.AreSame(checks, hook.GivenChecks);
        Assert.AreSame(selector, hook.GivenSelector);
    }

    [TestMethod]
    public void ResolverOver_AHookLentNothing_IsHandedADirectConnectionAndNoCheck()
    {
        CheckTakingHook hook = new();

        _ = ResolverHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook], dohUrlGiven: false).ResolverOver(new NamedResolver());

        Assert.IsEmpty(hook.GivenChecks!.Hooks);
        Assert.IsTrue(hook.GivenSelector!(new Uri("https://resolver.example/"), out ProxyEndpoint? proxy, out _));
        Assert.IsNull(proxy);
    }

    [TestMethod]
    public void CheckedBy_AHookThatIgnoresTheCertificateChecks_StillGivesItsResolver()
    {
        ExampleHook hook = new(Dot);

        ResolverHooks hooks = ResolverHooks.ActivatedBy(ValuesOf(Dot), [ExampleHook.ActivatedBy(Dot, hook)], dohUrlGiven: false).CheckedBy(CertificateCheckHooks.None);

        Assert.AreSame(hook, hooks.Hook);
        Assert.AreSame(hook.Resolver, hooks.ResolverOver(new NamedResolver()));
    }

    private static ExtensionOptionValues ValuesOf(params ExtensionOption[] options) =>
        new(options.ToDictionary(option => option.Name, _ => ""));

    private sealed class ExampleHook(ExtensionOption option) : IResolverHook
    {
        public ExtensionOption Option => option;

        public NamedResolver Resolver { get; } = new();

        public IDnsResolver? GivenResolver { get; private set; }

        public static Func<ExtensionOptionValues, IResolverHook?> ActivatedBy(ExtensionOption option, ExampleHook hook) =>
            values => values.IsGiven(option) ? hook : null;

        public IDnsResolver ResolverOver(IDnsResolver curlResolver)
        {
            GivenResolver = curlResolver;
            return Resolver;
        }
    }

    private sealed class CheckTakingHook : IResolverHook
    {
        public ExtensionOption Option => Dot;

        public CertificateCheckHooks? GivenChecks { get; private set; }

        public EndpointProxySelector? GivenSelector { get; private set; }

        public IDnsResolver ResolverOver(IDnsResolver curlResolver) => throw new AssertFailedException("the checks were dropped");

        public IDnsResolver ResolverOver(IDnsResolver curlResolver, ResolverHookServices services)
        {
            GivenChecks = services.CertificateChecks;
            GivenSelector = services.SelectProxy;
            return curlResolver;
        }
    }

    private sealed class NamedResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never resolves");
    }
}
