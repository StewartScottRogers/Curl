namespace Curl.Console;

/// <summary>
/// Pins STD-406 (BL-6636): <c>COM</c> and <c>LPT</c> followed by the superscript digits
/// U+00B9, U+00B2 or U+00B3 are reserved device names on Windows, so a remote name is renamed
/// like <c>COM1</c>. Pure string work, so it runs on every OS.
/// </summary>
[TestClass]
public sealed class FitnessStd406Tests
{
    [TestMethod]
    [DataRow("COM¹", "_COM¹", DisplayName = "SanitizeRemoteName_ComSuperscriptOne_GetsAnUnderscoreFirst")]
    [DataRow("COM²", "_COM²", DisplayName = "SanitizeRemoteName_ComSuperscriptTwo_GetsAnUnderscoreFirst")]
    [DataRow("COM³", "_COM³", DisplayName = "SanitizeRemoteName_ComSuperscriptThree_GetsAnUnderscoreFirst")]
    [DataRow("LPT¹", "_LPT¹", DisplayName = "SanitizeRemoteName_LptSuperscriptOne_GetsAnUnderscoreFirst")]
    [DataRow("lpt³.txt", "lpt³_txt", DisplayName = "SanitizeRemoteName_LptSuperscriptThreeWithExtension_LosesTheDot")]
    [DataRow("com¹.log", "com¹_log", DisplayName = "SanitizeRemoteName_ComSuperscriptOneWithExtension_LosesTheDot")]
    [DataRow("COM¹ .txt", "COM¹ _txt", DisplayName = "SanitizeRemoteName_ComSuperscriptOneSpaceExtension_LosesTheDot")]
    [DataRow("COM⁴", "COM⁴", DisplayName = "SanitizeRemoteName_ComSuperscriptFour_IsKept")]
    public void SanitizeRemoteName_SuperscriptDeviceName_IsRenamedAsCurlDoes(string fileName, string expected)
    {
        Assert.AreEqual(expected, WindowsOutputFileNameSanitizer.SanitizeRemoteName(fileName));
    }
}
