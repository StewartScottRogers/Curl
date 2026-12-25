using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="RsaPssVerification.Verify" /> to selected tests of C2SP/wycheproof, with the salt length each file
/// names and with none, which takes any (BL-7134).
/// </summary>
[TestClass]
public sealed class RsaPssWycheproofTests
{
    private const string VectorFile = "KnownAnswers.wycheproof-rsa-pss-2048-sha256-mgf1-selected.txt";

    [TestMethod]
    public void Verify_EveryVector_GivesThePublishedResult()
    {
        var verified = 0;
        RSAParameters key = new() { Exponent = [1, 0, 1] };
        var saltLength = 0;
        foreach (var fields in VectorLines())
        {
            switch (fields[0])
            {
                case "modulus":
                    key.Modulus = Convert.FromHexString(fields[1]);
                    break;
                case "salt":
                    saltLength = int.Parse(fields[1], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                default:
                    var test = $"salt {saltLength}, tcId {fields[0]}";
                    Assert.AreEqual(fields[1] == "valid", Verifies(key, fields, saltLength), test);
                    Assert.AreEqual(fields[1] is "valid" or "othersalt", Verifies(key, fields, null), $"{test}, any salt");
                    verified++;
                    break;
            }
        }

        Assert.AreEqual(97, verified);
    }

    private static bool Verifies(RSAParameters key, string[] fields, int? saltLength) =>
        RsaPssVerification.Verify(key, Bytes(fields[2]), Bytes(fields[3]), HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, saltLength);

    private static byte[] Bytes(string field) => field == "-" ? [] : Convert.FromHexString(field);

    private static IEnumerable<string[]> VectorLines()
    {
        using var stream = typeof(RsaPssWycheproofTests).Assembly.GetManifestResourceStream(VectorFile)!;
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (!line.StartsWith('#'))
            {
                yield return line.Split(' ');
            }
        }
    }
}
