namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Ends an SMTP transfer when doubling a line-starting <c>.</c> would grow an upload whose size is
/// <see cref="long.MaxValue" /> past what the size can hold: curl 8.24.0 fails it with exit 120
/// and sends no <c>QUIT</c> (<c>smtp: avoid signed overflow in dot-stuffing</c>, BL-6772).
/// </summary>
internal sealed class SmtpUploadTooLargeException() : Exception(SmtpSessionMessages.UploadTooLarge);
