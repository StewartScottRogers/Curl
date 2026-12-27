namespace Curl.Extension.OAuth2.Wire;

/// <summary>The characters a token may hold (RFC 6749 appendix A.12 and A.17): <c>VSCHAR</c>, space to tilde.</summary>
internal static class OAuth2TokenCharacters
{
    /// <summary>Returns whether every character of <paramref name="token" /> is a <c>VSCHAR</c>.</summary>
    /// <param name="token">An access or refresh token.</param>
    /// <returns>Whether a request may carry it.</returns>
    public static bool AreAllVisible(string token) => token.All(character => character is >= ' ' and <= '~');
}
