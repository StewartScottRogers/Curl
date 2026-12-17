using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Authentication;
using Libcurl.Options;

namespace Libcurl.UnitTests.Options.Authentication;

// Reads and flips the process-wide EasyAuthenticationOptionSetters.NtlmIsBuiltIn in other classes, so it must not run beside them (ADR-1644).
[TestClass]
[DoNotParallelize]
public sealed class EasyNtlmBuildOptionTests
{
    private const long NtlmBit = 1L << 3;

    private const long BasicBit = 1L << 0;

    [TestMethod]
    [DataRow(CurlOption.Httpauth)]
    [DataRow(CurlOption.Proxyauth)]
    public void SetOptionAsNtlmBuild_NtlmAlone_KeepsTheBitWithoutChangingAnyProcessWideState(CurlOption option)
    {
        bool before = EasyAuthenticationOptionSetters.NtlmIsBuiltIn;
        EasyOptions options = new();

        CurlCode code = EasyOptionDispatch.Default.SetOptionAsNtlmBuild(ref options, option, NtlmBit, ntlmIsBuiltIn: true);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual(HttpAuthenticationMethods.Ntlm, option == CurlOption.Httpauth ? options.Authentication.HttpAuthentication : options.Authentication.ProxyAuthentication);
        Assert.AreEqual(before, EasyAuthenticationOptionSetters.NtlmIsBuiltIn);
    }

    [TestMethod]
    public void SetOptionAsNtlmBuild_NtlmWithBasic_KeepsBoth()
    {
        EasyOptions options = new();

        CurlCode code = EasyOptionDispatch.Default.SetOptionAsNtlmBuild(ref options, CurlOption.Httpauth, NtlmBit | BasicBit, ntlmIsBuiltIn: true);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual(HttpAuthenticationMethods.Ntlm | HttpAuthenticationMethods.Basic, options.Authentication.HttpAuthentication);
    }

    [TestMethod]
    public void SetOptionAsNtlmBuild_AnOptionOtherThanTheTwoMethodMasks_IsSetAsEver()
    {
        EasyOptions options = new();

        CurlCode code = EasyOptionDispatch.Default.SetOptionAsNtlmBuild(ref options, CurlOption.Userpwd, "u:p", ntlmIsBuiltIn: true);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual("u:p", options.Authentication.UserPassword);
    }

    [TestMethod]
    public void SetOptionAsNtlmBuild_AValueOfTheWrongType_IsStillRefused()
    {
        EasyOptions options = new();

        CurlCode code = EasyOptionDispatch.Default.SetOptionAsNtlmBuild(ref options, CurlOption.Httpauth, "ntlm", ntlmIsBuiltIn: true);

        Assert.AreEqual(CurlCode.BadFunctionArgument, code);
    }

    [TestMethod]
    public void SetOptionAsNtlmBuild_NotAnNtlmBuild_SetsLikeSetOption()
    {
        EasyOptions options = new();

        CurlCode code = EasyOptionDispatch.Default.SetOptionAsNtlmBuild(ref options, CurlOption.Userpwd, "u:p", ntlmIsBuiltIn: false);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual("u:p", options.Authentication.UserPassword);
    }
}
