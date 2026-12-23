using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Ends the commands of an SMTP session with no message when the output refuses a reply, which
/// curl 8.24.0 fails with exit 23, sending no <c>QUIT</c> (STD-547).
/// </summary>
/// <param name="passed">The bytes passed to the output.</param>
/// <param name="failure">What the output threw.</param>
internal sealed class SmtpOutputWriteFailedException(int passed, IOException failure)
    : Exception(string.Create(
        CultureInfo.InvariantCulture,
        $"Failure writing output to destination, passed {passed} returned {(failure is OutputWriteFailedException failed ? failed.BytesAccepted : 0)}"));
