using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Loads the <c>--cert</c> client certificate, with its private key, in the formats
/// ADR-0009 gives each build: PKCS#12 for the Schannel build; PEM, DER or PKCS#12 by
/// <c>--cert-type</c>, with a PEM or DER key by <c>--key-type</c>, for the OpenSSL build. A
/// certificate that cannot be loaded is the failure the build's curl reports, measured
/// 2026-09-26.
/// </summary>
internal static class ClientCertificateLoader
{
    private const string EncryptedPrivateKeyBegin = "-----BEGIN ENCRYPTED PRIVATE KEY-----";

    // A traditional OpenSSL PEM key encrypted with its own DEK-Info header.
    private const string LegacyEncryptedPemHeader = "Proc-Type: 4,ENCRYPTED";

    private const string MemoryBlobName = "(memory blob)";

    private const string PrivateKeyLabel = "PRIVATE KEY";

    private const string EncryptedPrivateKeyLabel = "ENCRYPTED PRIVATE KEY";

    // How a PKCS#12 key is stored. It is loaded exportable: on Windows the default refuses to export its private
    // parameters, and TLS 1.0 and 1.1 sign their MD5 and SHA-1 block with them (BL-946). The key goes in the user's key set even
    // when the file asks for the local machine's, which a user without administrator rights cannot write (BL-7375).
    // Without EphemeralKeySet Windows keeps the key as a file in the user's key folder until the certificate is disposed, and for good
    // when the process is stopped first; curl imports with PKCS12_NO_PERSIST_KEY (ADR-2034). macOS refuses the flag.
    private static readonly X509KeyStorageFlags Pkcs12KeyStorage = Pkcs12KeyStorageOn(OperatingSystem.IsWindows());

    internal static X509KeyStorageFlags Pkcs12KeyStorageOn(bool isWindows) =>
        X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet | (isWindows ? X509KeyStorageFlags.EphemeralKeySet : X509KeyStorageFlags.DefaultKeySet);

    private static readonly Pkcs12LoaderLimits CertificatesAlone = new() { IgnorePrivateKeys = true };

    private const string OpenSslPkcs12WrongFinalBlockLength =
        "could not parse PKCS12 file, check password, OpenSSL error error:1C80006B:Provider routines::wrong final block length";

    // Has the BCL check a PKCS#12 file's MAC and decrypt nothing. curl holds the MAC's iterations to no limit (BL-7373).
    private static readonly Pkcs12LoaderLimits MacAlone = new() { IgnorePrivateKeys = true, IgnoreEncryptedAuthSafes = true, MacIterationLimit = null };

    private static readonly string[] DerPrivateKeyLabels = ["PRIVATE KEY", "RSA PRIVATE KEY", "EC PRIVATE KEY"];

    /// <summary>
    /// Tells a client certificate whose key comes from a file or from memory from one the Windows certificate store holds. Windows'
    /// TLS signs only with a key it keeps itself, so the first kind is presented by the hand-built client (ADR-2034).
    /// </summary>
    /// <param name="options">The handshake's settings.</param>
    /// <param name="matchesSchannelBuild">Whether to load as curl's Schannel build does, which alone reads store paths.</param>
    /// <returns>Whether the options name a certificate, and it is not one of a store.</returns>
    internal static bool LoadsKeyFromFileOrMemory(TlsClientOptions options, bool matchesSchannelBuild) =>
        options.ClientCertificateBlob is not null
        || (options.ClientCertificate is { } path && !(matchesSchannelBuild && ClientCertificateStorePath.Parse(path) is not null));

    /// <summary>
    /// Loads the <see cref="TlsClientOptions.ClientCertificate" /> the options name, as the
    /// build's curl does. The Schannel build reads the certificate and its key from a Windows
    /// certificate store or a PKCS#12 file and ignores <c>--key</c> and <c>--key-type</c>. The
    /// path and its pass phrase arrive already split from <c>--cert</c>, <c>--pass</c> outranking
    /// the value's own, only the Windows build keeping a drive letter's colon (ADR-0514).
    /// Without <c>--cert</c>, <c>--ssl-auto-client-cert</c> chooses one from the user's
    /// personal store through <see cref="AutomaticClientCertificate" /> (ADR-0191).
    /// </summary>
    /// <param name="options">The handshake's settings.</param>
    /// <param name="matchesSchannelBuild">Whether to load as curl's Schannel build does.</param>
    /// <param name="certificateStore">Opens the store a Schannel store path names, and the personal store.</param>
    /// <param name="now">The time an automatically chosen certificate must be valid at.</param>
    /// <returns>
    /// Without <c>--cert</c>, the automatically chosen certificate or none, and no failure;
    /// otherwise the certificate with its key, or the build's exit 58 or exit 43 failure.
    /// </returns>
    public static (X509Certificate2? Certificate, ConnectResult? Failure) Load(
        TlsClientOptions options,
        bool matchesSchannelBuild,
        IClientCertificateStore certificateStore,
        DateTimeOffset now) =>
        options.ClientCertificate is null && options.ClientCertificateBlob is null && options.AutoClientCertificate
            ? (AutomaticClientCertificate.Choose(certificateStore, now), null)
            : Load(options, matchesSchannelBuild, certificateStore);

    /// <summary>
    /// Loads the <see cref="TlsClientOptions.ClientCertificate" /> as the four-argument
    /// <see cref="Load(TlsClientOptions, bool, IClientCertificateStore, DateTimeOffset)" /> does,
    /// without <c>--ssl-auto-client-cert</c>'s choice.
    /// </summary>
    /// <param name="options">The handshake's settings.</param>
    /// <param name="matchesSchannelBuild">Whether to load as curl's Schannel build does.</param>
    /// <param name="certificateStore">Opens the store a Schannel store path names.</param>
    /// <returns>
    /// No certificate and no failure without <c>--cert</c>; otherwise the certificate with its
    /// key, or the build's exit 58 or exit 43 failure.
    /// </returns>
    public static (X509Certificate2? Certificate, ConnectResult? Failure) Load(
        TlsClientOptions options,
        bool matchesSchannelBuild,
        IClientCertificateStore certificateStore) =>
        options.ClientCertificate is not { } path || options.ClientCertificateBlob is not null || !matchesSchannelBuild
            ? LoadAsOpenSslBuild(
                options,
                matchesSchannelBuild ? 0 : OpenSslSecurityLevel.Of(options),
                matchesSchannelBuild ? ClientCertificateLibrary.Schannel : ClientCertificateLibrary.OpenSsl)
            : LoadAsSchannelBuild(path, options.Passphrase, options.CertificateType, certificateStore);

    /// <summary>
    /// Loads the <see cref="TlsClientOptions.ClientCertificate" /> as a build on the OpenSSL
    /// API does: the OpenSSL build, and curl.se's LibreSSL build, which dials QUIC on Windows
    /// (ADR-0290). The path and its pass phrase arrive already split from <c>--cert</c> (ADR-0514).
    /// </summary>
    /// <param name="options">The handshake's settings.</param>
    /// <param name="securityLevel">The OpenSSL security level the certificates' keys must reach (ADR-1734), 0 for none.</param>
    /// <param name="library">The library to match where they tell key types apart (ADR-1892) or read PKCS#12 files (ADR-1893) differently.</param>
    /// <returns>
    /// No certificate and no failure without <c>--cert</c>; otherwise the certificate with its
    /// key, or the exit 58 or exit 43 failure <see cref="LoadAsOpenSslBuild(string, string?, string?, string?, string?, IPemPassPhrasePrompt?, int, ClientCertificateLibrary)" /> reports.
    /// </returns>
    public static (X509Certificate2? Certificate, ConnectResult? Failure) LoadAsOpenSslBuild(
        TlsClientOptions options,
        int securityLevel = OpenSslSecurityLevel.Default,
        ClientCertificateLibrary library = ClientCertificateLibrary.OpenSsl) =>
        options.ClientCertificateBlob is not null
            ? LoadFromBlobsAsOpenSslBuild(options, securityLevel, library)
            : options.ClientCertificate is { } path
            ? LoadAsOpenSslBuild(path, options.Passphrase, options.PrivateKey, options.CertificateType, options.PrivateKeyType, options.PemPassPhrasePrompt, securityLevel, library)
            : (null, null);

    /// <summary>
    /// Loads the certificate as curl's Schannel build does: from a Windows certificate store
    /// when the path is a store path (<see cref="ClientCertificateStorePath" />), otherwise
    /// from a PKCS#12 file. <c>--key</c> and <c>--key-type</c> are not read: the key is the
    /// one in the store or the file. A store path ignores <c>--cert-type</c> and the passphrase.
    /// </summary>
    /// <param name="path">The store path or certificate file, as split from the <c>--cert</c> value.</param>
    /// <param name="passphrase">The <c>--pass</c> or <c>--cert</c> passphrase, or <see langword="null" />.</param>
    /// <param name="certificateType">
    /// The <c>--cert-type</c> value, or <see langword="null" />; any type but <c>P12</c> is
    /// refused once the file is found.
    /// </param>
    /// <param name="certificateStore">Opens the store a store path names.</param>
    /// <returns>The certificate from a store or a PKCS#12 file with its key, or the exit 58 failure.</returns>
    public static (X509Certificate2? Certificate, ConnectResult? Failure) LoadAsSchannelBuild(
        string path,
        string? passphrase,
        string? certificateType,
        IClientCertificateStore certificateStore)
    {
        var storePath = ClientCertificateStorePath.Parse(path);
        return storePath is null
            ? LoadPkcs12AsSchannelBuild(path, passphrase, certificateType)
            : LoadFromStoreAsSchannelBuild(storePath, certificateStore);
    }

    // The store is opened before the thumbprint is decoded; a thumbprint that is not hex
    // fails with no message of its own, so curl prints its text for exit 58.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadFromStoreAsSchannelBuild(
        ClientCertificateStorePath storePath,
        IClientCertificateStore certificateStore)
    {
        var certificates = certificateStore.OpenCertificates(storePath.Location, storePath.StoreName);
        if (certificates is null)
        {
            return Failed(TlsFailureMessages.SchannelCertificateStoreNotOpened((int)storePath.Location, storePath.StoreName));
        }

        if (!storePath.Thumbprint.All(char.IsAsciiHexDigit))
        {
            return Failed(TlsFailureMessages.SslCertProblem);
        }

        var found = certificates.Find(X509FindType.FindByThumbprint, storePath.Thumbprint, validOnly: false);
        return found.Count == 0
            ? Failed(TlsFailureMessages.SchannelClientCertificateNotInStore)
            : (found[0], null);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12AsSchannelBuild(
        string path,
        string? passphrase,
        string? certificateType)
    {
        if (ReadFileOrNothing(path) is not { } contents)
        {
            return Failed(TlsFailureMessages.SchannelClientCertificateNotFound(path));
        }

        return (SchannelPkcs12FormatRefusal(path, contents, certificateType) ?? SchannelPkcs12ImportRefusal(path, contents, passphrase)) is { } refusal
            ? Failed(refusal)
            : LoadPkcs12WithEveryUsableKey(path, contents, passphrase);
    }

    private static string? SchannelPkcs12FormatRefusal(string path, byte[] contents, string? certificateType) =>
        ClientCertificateFileTypeName.Parse(certificateType ?? "P12") != ClientCertificateFileType.Pkcs12 ? TlsFailureMessages.SchannelClientCertificateTypeIncompatible(path)
        : contents.Length == 0 ? TlsFailureMessages.SchannelClientCertificateNotRead(path)
        : IsPkcs12(contents) ? null
        : TlsFailureMessages.SchannelClientCertificateNotImported(path);

    // Curl decrypts ciphers Windows' import does not, so it refuses them itself, as the curl.exe of Windows does (ADR-1975).
    private static string? SchannelPkcs12ImportRefusal(string path, byte[] contents, string? passphrase) =>
        OpenSslPkcs12MacRefusal(contents, passphrase) is not null ? TlsFailureMessages.SchannelClientCertificatePasswordBad(path)
        : Pkcs12EncryptionSchemes.ErrorOfWindowsImport(contents) is { } error ? $"schannel: Failed to import cert file {path}, last error is {error}"
        : null;

    // Schannel curl imports the file and presents its certificate and key (ADR-1240, measured with curl 8.22.0 Schannel on 2026-11-11).
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12WithEveryUsableKey(string path, byte[] contents, string? passphrase)
    {
        byte[] decrypted = [];
        try
        {
            // Windows' own import gets only keys already decrypted: it ends the process for some that do not decrypt (ADR-1933).
            decrypted = Pkcs12Decryption.WithEveryUsableKey(contents, passphrase ?? string.Empty);
            var certificate = X509CertificateLoader.LoadPkcs12(decrypted, null, Pkcs12KeyStorage);
            if (certificate.HasPrivateKey)
            {
                return (certificate, null);
            }

            // Windows' import takes such a file, and curl then finds no certificate with a key in it (BL-7372).
            certificate.Dispose();
            return Failed(TlsFailureMessages.SchannelClientCertificateNotInFile(path));
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return Failed(TlsFailureMessages.SchannelClientCertificateNotInFile(path));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(decrypted);
        }
    }

    // The file's bytes, or null when it cannot be read: missing, a directory, refused, or a
    // path the platform does not accept.
    private static byte[]? ReadFileOrNothing(string path)
    {
        try
        {
            return PathAsGivenFiles.ForProcess.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Loads the certificate and its private key as curl's OpenSSL build does. A PEM or DER
    /// certificate takes its key from <c>--key</c> or, without it, from the certificate file,
    /// read as <c>--key-type</c> says; an encrypted PKCS#8 PEM key is decrypted with the
    /// passphrase. A PKCS#12 file holds its own key, and <c>--key</c> and <c>--key-type</c>
    /// are not read. The other certificates of a PEM or PKCS#12 file are kept with it, in a
    /// <see cref="ClientCertificateWithChain" /> (STD-518). A certificate whose key is below the security level is refused
    /// before the private key is read; one beside a PKCS#12 file's own is refused only once the server asks (ADR-1734).
    /// </summary>
    /// <param name="path">The certificate file, as split from the <c>--cert</c> value.</param>
    /// <param name="passphrase">The <c>--pass</c> or <c>--cert</c> passphrase, or <see langword="null" />.</param>
    /// <param name="privateKeyPath">The <c>--key</c> file, or <see langword="null" />.</param>
    /// <param name="certificateType">The <c>--cert-type</c> value, or <see langword="null" /> for PEM.</param>
    /// <param name="privateKeyType">The <c>--key-type</c> value, or <see langword="null" /> for PEM.</param>
    /// <param name="passPhrasePrompt">
    /// Asks for the pass phrase of an encrypted PEM key given without one, as OpenSSL's default
    /// callback does (ADR-0948): once when a line is read, twice at the end of the input; or
    /// <see langword="null" /> to ask nothing.
    /// </param>
    /// <param name="securityLevel">The OpenSSL security level the certificates' keys must reach, 0 for none.</param>
    /// <param name="library">The library to match where they tell key types apart (ADR-1892) or read PKCS#12 files (ADR-1893) differently.</param>
    /// <returns>
    /// The certificate with its key, or the exit 58 or exit 43
    /// (<see cref="CurlExitCode.BadFunctionArgument" />) failure curl's OpenSSL build reports.
    /// </returns>
    public static (X509Certificate2? Certificate, ConnectResult? Failure) LoadAsOpenSslBuild(
        string path,
        string? passphrase,
        string? privateKeyPath,
        string? certificateType,
        string? privateKeyType,
        IPemPassPhrasePrompt? passPhrasePrompt = null,
        int securityLevel = OpenSslSecurityLevel.Default,
        ClientCertificateLibrary library = ClientCertificateLibrary.OpenSsl)
    {
        var certificateFileType = ClientCertificateFileTypeName.Parse(certificateType);
        if (certificateFileType == ClientCertificateFileType.Pkcs12)
        {
            return LoadPkcs12AsOpenSslBuild(path, passphrase, securityLevel, library);
        }

        var (certificatePem, failure) = CertificateFileAsOpenSslBuild(path, certificateFileType, certificateType, securityLevel, library);
        return certificatePem is null
            ? (null, failure)
            : CombineWithPrivateKeyFile(certificatePem, privateKeyPath ?? path, privateKeyType, passphrase ?? AskedPassPhrase(privateKeyPath ?? path, privateKeyType, passPhrasePrompt), library);
    }

    // The certificate of a --cert file that is not PKCS#12, as PEM, or the failure to load it or to take its type.
    private static (string? CertificatePem, ConnectResult? Failure) CertificateFileAsOpenSslBuild(
        string path,
        ClientCertificateFileType certificateFileType,
        string? certificateType,
        int securityLevel,
        ClientCertificateLibrary library) =>
        certificateFileType switch
        {
            ClientCertificateFileType.Pem => PemCertificate(path, ReadPemCertificatesAs(library, path, securityLevel), library),
            ClientCertificateFileType.Der => DerCertificate(path, DerCertificateFile.Read(path), securityLevel, library),
            _ => (null, LibreSslFileTypeRefused(certificateFileType, "certificate", library) ?? OpenSslCertificateTypeRefused(certificateFileType, certificateType!, path)),
        };

    // CURLOPT_SSLCERT_BLOB and CURLOPT_SSLKEY_BLOB (BL-6300): the certificate and its key from memory, in the format
    // --cert-type and --key-type name, the key taken from the certificate's own bytes when no key blob is given.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadFromBlobsAsOpenSslBuild(TlsClientOptions options, int securityLevel, ClientCertificateLibrary library)
    {
        byte[] certificate = options.ClientCertificateBlob!.Value.ToArray();
        var certificateFileType = ClientCertificateFileTypeName.Parse(options.CertificateType);
        if (certificateFileType == ClientCertificateFileType.Pkcs12)
        {
            return LoadPkcs12Contents(MemoryBlobName, certificate, options.Passphrase, securityLevel, library);
        }

        var (certificatePem, failure) = certificateFileType switch
        {
            ClientCertificateFileType.Pem => PemCertificate(MemoryBlobName, PemClientCertificateChain.Read(Encoding.UTF8.GetString(certificate), securityLevel), library),
            ClientCertificateFileType.Der => DerCertificate(MemoryBlobName, DerCertificateFile.Read(certificate), securityLevel, library),
            _ => (null, OpenSslCertificateTypeRefused(certificateFileType, options.CertificateType!, MemoryBlobName)),
        };
        byte[] key = options.PrivateKeyBlob is { } keyBlob ? keyBlob.ToArray() : certificate;
        return certificatePem is null
            ? (null, failure)
            : CombineWithPrivateKey(certificatePem, MemoryBlobName, () => key, options.PrivateKeyType, options.Passphrase, library);
    }

    // The certificates read from a PEM file or blob, or the exit 58 failure: they did not load, or one is too weak.
    // Signatures are not judged: curl 8.24.0 (OpenSSL 4.1.1) sends a SHA-1 or MD5 one (measured, ADR-1734).
    private static (string? CertificatePem, ConnectResult? Failure) PemCertificate(string name, (string? CertificatePem, string? OpenSslError) read, ClientCertificateLibrary library) =>
        read.OpenSslError is { } openSslError ? (null, SslCertProblem(LibreSslCertificateFileError.Of(library, openSslError) is { } fileError
            ? TlsFailureMessages.LibreSslClientCertificateNotLoaded(name, fileError)
            : TlsFailureMessages.OpenSslClientCertificateNotLoaded(name, openSslError)))
        : LibreSslKeyTypeError(read.CertificatePem!, library) is { } libreSslError ? (null, SslCertProblem(TlsFailureMessages.LibreSslClientCertificateNotLoaded(name, libreSslError)))
        : (read.CertificatePem, null);

    private static (string? CertificatePem, ConnectResult? Failure) DerCertificate(string name, (string? CertificatePem, string? OpenSslError) read, int securityLevel, ClientCertificateLibrary library) =>
        (read.OpenSslError ?? ClientKeyBelowSecurityLevelError(read.CertificatePem!, securityLevel)) is { } openSslError
            ? (null, SslCertProblem(LibreSslCertificateFileError.Of(library, openSslError) is { } fileError
                ? TlsFailureMessages.LibreSslDerClientCertificateNotLoaded(name, fileError)
                : TlsFailureMessages.OpenSslDerClientCertificateNotLoaded(name, openSslError)))
        : LibreSslKeyTypeError(read.CertificatePem!, library) is { } libreSslError ? (null, SslCertProblem(TlsFailureMessages.LibreSslDerClientCertificateNotLoaded(name, libreSslError)))
        : (read.CertificatePem, null);

    // The certificates of a file are judged in turn, the client's first (measured, ADR-1914).
    private static string? LibreSslKeyTypeError(string certificatePem, ClientCertificateLibrary library)
    {
        if (library != ClientCertificateLibrary.LibreSsl)
        {
            return null;
        }

        var certificates = new X509Certificate2Collection();
        certificates.ImportFromPem(certificatePem);
        try
        {
            return LibreSslClientCertificateKeyType.ErrorFor([.. certificates.Select(certificate => certificate.GetKeyAlgorithm())]);
        }
        finally
        {
            SslStreamTlsProvider.DisposeAll(certificates);
        }
    }

    private static string? ClientKeyBelowSecurityLevelError(string certificatePem, int securityLevel)
    {
        using var certificate = X509Certificate2.CreateFromPem(certificatePem);
        return CertificateSecurityLevel.OfKey(certificate) < securityLevel ? TlsFailureMessages.OpenSslClientKeyTooSmall : null;
    }

    // curl 8.18.0's OpenSSL build asks once when a line is read and again at the end of the
    // input, then fails as a key the pass phrase does not open (measured, ADR-0948).
    private static string? AskedPassPhrase(string keyPath, string? privateKeyType, IPemPassPhrasePrompt? passPhrasePrompt) =>
        passPhrasePrompt is not null
        && ClientCertificateFileTypeName.Parse(privateKeyType) == ClientCertificateFileType.Pem
        && HoldsEncryptedPemKey(keyPath)
            ? passPhrasePrompt.AskPassPhrase() ?? passPhrasePrompt.AskPassPhrase()
            : null;

    private static bool HoldsEncryptedPemKey(string keyPath)
    {
        try
        {
            var keyPem = PathAsGivenFiles.ForProcess.ReadAllText(keyPath);
            return keyPem.Contains(EncryptedPrivateKeyBegin, StringComparison.Ordinal)
                || keyPem.Contains(LegacyEncryptedPemHeader, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }


    // LibreSSL has no engine or provider to hold a key outside a file, a pkcs11: URI included, and says so (BL-7367).
    private static ConnectResult? LibreSslFileTypeRefused(ClientCertificateFileType type, string loaded, ClientCertificateLibrary library) =>
        library == ClientCertificateLibrary.LibreSsl && type is ClientCertificateFileType.Engine or ClientCertificateFileType.Provider
            ? SslCertProblem($"SSL_FILETYPE_{(type == ClientCertificateFileType.Engine ? "ENGINE" : "PROVIDER")} not supported for {loaded}")
            : null;

    // LibreSSL on Windows is refused a directory, where the OpenSSL build reads nothing from one (BL-7367).
    private static (string? CertificatePem, string? OpenSslError) ReadPemCertificatesAs(ClientCertificateLibrary library, string path, int securityLevel) =>
        library == ClientCertificateLibrary.LibreSsl && PathAsGivenFiles.ForProcess.DirectoryExists(path)
            ? (null, TlsFailureMessages.OpenSslPermissionDenied)
            : ReadPemCertificates(path, securityLevel);

    // ENG and PROV name keys held outside a file, which this build has no engine or
    // provider for; any other unknown type is a bad argument. A pkcs11: URI of either type
    // makes OpenSSL 3 try the pkcs11 provider, which no system here has (BL-2349).
    private static ConnectResult OpenSslCertificateTypeRefused(ClientCertificateFileType type, string certificateType, string path) =>
        LoadsThroughPkcs11Provider(type, path)
            ? SslCertProblem(TlsFailureMessages.OpenSslPkcs11ProviderNotLoaded)
            : type switch
            {
                ClientCertificateFileType.Engine => SslCertProblem(TlsFailureMessages.OpenSslClientCertificateEngineNotSet),
                ClientCertificateFileType.Provider => SslCertProblem(TlsFailureMessages.OpenSslClientCertificateProviderNotSet),
                _ => ConnectResult.Failed(CurlExitCode.BadFunctionArgument, TlsFailureMessages.OpenSslClientCertificateTypeUnsupported(certificateType)),
            };

    private static ConnectResult? OpenSslPrivateKeyTypeRefused(ClientCertificateFileType type, string keyPath) =>
        LoadsThroughPkcs11Provider(type, keyPath)
            ? SslCertProblem(TlsFailureMessages.OpenSslPkcs11ProviderNotLoaded)
            : type switch
            {
                ClientCertificateFileType.Pem or ClientCertificateFileType.Der => null,
                ClientCertificateFileType.Engine => SslCertProblem(TlsFailureMessages.OpenSslPrivateKeyEngineNotSet),
                ClientCertificateFileType.Provider => SslCertProblem(TlsFailureMessages.OpenSslPrivateKeyProviderNotSet),
                ClientCertificateFileType.Pkcs12 => SslCertProblem(TlsFailureMessages.OpenSslPrivateKeyTypePkcs12Refused),
                _ => ConnectResult.Failed(CurlExitCode.BadFunctionArgument, TlsFailureMessages.OpenSslPrivateKeyTypeUnsupported),
            };

    private static bool LoadsThroughPkcs11Provider(ClientCertificateFileType type, string path) =>
        type is ClientCertificateFileType.Engine or ClientCertificateFileType.Provider && ClientCertificateArgument.IsPkcs11Uri(path);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) CombineWithPrivateKeyFile(
        string certificatePem,
        string keyPath,
        string? privateKeyType,
        string? passphrase,
        ClientCertificateLibrary library) =>
        CombineWithPrivateKey(certificatePem, keyPath, () => PathAsGivenFiles.ForProcess.ReadAllBytes(keyPath), privateKeyType, passphrase, library);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) CombineWithPrivateKey(
        string certificatePem,
        string keyPath,
        Func<byte[]> readKey,
        string? privateKeyType,
        string? passphrase,
        ClientCertificateLibrary library)
    {
        var keyFileType = ClientCertificateFileTypeName.Parse(privateKeyType);
        var refusal = LibreSslFileTypeRefused(keyFileType, "private key", library) ?? OpenSslPrivateKeyTypeRefused(keyFileType, keyPath);
        if (refusal is not null)
        {
            return (null, refusal);
        }

        try
        {
            var key = readKey();
            var isDer = keyFileType == ClientCertificateFileType.Der;

            // Before the BCL pairs them: it would take an id-RSASSA-PSS key for an RSA certificate with the same modulus.
            using var certificate = X509Certificate2.CreateFromPem(certificatePem);
            return ClientPrivateKeyAlgorithm.IsAnotherThan(certificate.GetKeyAlgorithm(), key, isDer, passphrase, library)
                ? (null, SslCertProblem(TlsFailureMessages.OpenSslPrivateKeyOfAnotherType))
                : (LoadWithPrivateKey(certificatePem, key, isDer, passphrase, library), null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            return (null, ConnectResult.Failed(
                CurlExitCode.BadFunctionArgument,
                TlsFailureMessages.OpenSslPrivateKeyUnusable(keyPath, privateKeyType ?? "PEM")));
        }
    }

    // A directory is opened and then cannot be read; anything else that cannot be read is
    // not opened.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12AsOpenSslBuild(string path, string? passphrase, int securityLevel, ClientCertificateLibrary library)
    {
        byte[] contents;
        try
        {
            contents = PathAsGivenFiles.ForProcess.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // LibreSSL on Windows cannot open a directory at all, where OpenSSL opens it and cannot read it.
            return Failed(library != ClientCertificateLibrary.LibreSsl && PathAsGivenFiles.ForProcess.DirectoryExists(path)
                ? TlsFailureMessages.OpenSslPkcs12NotRead(path)
                : TlsFailureMessages.OpenSslPkcs12NotOpened(path));
        }

        return LoadPkcs12Contents(path, contents, passphrase, securityLevel, library);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12Contents(
        string name,
        byte[] contents,
        string? passphrase,
        int securityLevel,
        ClientCertificateLibrary library)
    {
        if (contents.Length == 0 || !IsPkcs12(contents))
        {
            return Failed(TlsFailureMessages.OpenSslPkcs12NotRead(name));
        }

        return library switch
        {
            ClientCertificateLibrary.OpenSsl => LoadPkcs12AsOpenSsl(name, contents, passphrase, securityLevel),
            ClientCertificateLibrary.LibreSsl => LoadPkcs12AsLibreSsl(contents, passphrase),
            _ => LoadPkcs12DecryptedByHand(contents, passphrase, securityLevel, withLegacySchemes: true),
        };
    }

    // The BCL refuses a PBMAC1, so it gets the file without one once the MAC is checked.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12AsOpenSsl(string name, byte[] contents, string? passphrase, int securityLevel)
    {
        if (Pkcs12Pbmac1.FindIn(contents) is not { } pbmac1)
        {
            return LoadPkcs12WithoutPbmac1(contents, passphrase, securityLevel);
        }

        return pbmac1.Refusal(name, passphrase) is { } refusal
            ? Failed(refusal)
            : LoadPkcs12WithoutPbmac1(Pkcs12Structure.WithoutMac(contents), passphrase, securityLevel);
    }

    // LibreSSL needs a MAC, has no PBMAC1, and opens what OpenSSL keeps in its legacy provider (measured, ADR-1932). Once the MAC is right
    // and the encryption one it has, only a file without the certificate and its key is refused.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12AsLibreSsl(byte[] contents, string? passphrase)
    {
        if (LibreSslPkcs12Refusal(contents, passphrase) is { } refusal)
        {
            return Failed(refusal);
        }

        var (certificate, _) = LoadPkcs12DecryptedByHand(contents, passphrase, securityLevel: 0, withLegacySchemes: true);
        return certificate is not null ? JudgedByLibreSsl(certificate)
            : Failed(LibreSslPkcs12KeyTypeError(contents, passphrase) is { } libreSslError
                ? TlsFailureMessages.LibreSslPkcs12ClientCertificateRefused(libreSslError)
                : TlsFailureMessages.LibreSslPkcs12ClientCertificateMissing);
    }

    private static string? LibreSslPkcs12Refusal(byte[] contents, string? passphrase) =>
        Pkcs12Structure.HasNoMac(contents) ? TlsFailureMessages.LibreSslPkcs12MacAbsent
        : Pkcs12Pbmac1.FindIn(contents) is not null ? TlsFailureMessages.LibreSslPkcs12MacUnknown
        : BaseClassLibraryPkcs12MacRefusal(contents, passphrase) is not null ? TlsFailureMessages.LibreSslPkcs12PassphraseBad
        : Pkcs12EncryptionSchemes.RefusalByLibreSsl(contents);

    // The BCL does not load every key that LibreSSL reads but has no certificate type for, such as a DSA one (ADR-1914).
    private static string? LibreSslPkcs12KeyTypeError(byte[] contents, string? passphrase)
    {
        try
        {
            return Pkcs12FirstPrivateKey.Read(contents, passphrase ?? string.Empty, withLegacySchemes: true) is { } privateKeyInfo
                ? LibreSslClientCertificateKeyType.ErrorFor([HandBuiltPrivateKeyReader.AlgorithmOf(privateKeyInfo)])
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    // A certificate beside the client's own is not judged, unlike in a PEM file (measured, ADR-1914).
    private static (X509Certificate2? Certificate, ConnectResult? Failure) JudgedByLibreSsl(X509Certificate2 pkcs12Certificate)
    {
        if (LibreSslClientCertificateKeyType.ErrorFor([pkcs12Certificate.GetKeyAlgorithm()]) is not { } libreSslError)
        {
            return (pkcs12Certificate, null);
        }

        pkcs12Certificate.Dispose();
        return Failed(TlsFailureMessages.LibreSslPkcs12ClientCertificateRefused(libreSslError));
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12WithoutPbmac1(byte[] contents, string? passphrase, int securityLevel) =>
        Pkcs12EncryptionSchemes.IncludeOneOpenSslRefuses(contents) ? Failed(OpenSslPkcs12MacRefusal(contents, passphrase) ?? TlsFailureMessages.OpenSslPkcs12EncryptionUnsupported)
        : LoadPkcs12DecryptedByHand(contents, passphrase, securityLevel);

    // OpenSSL checks the MAC before it decrypts, so a wrong passphrase is reported as one (ADR-1893). A file without a MAC has none to
    // refuse. The BCL refuses the right passphrase when it holds a character outside the basic multilingual plane, so that MAC is checked
    // by hand, as OpenSSL and Windows check it (BL-7374).
    private static string? OpenSslPkcs12MacRefusal(byte[] contents, string? passphrase) =>
        passphrase is not null && passphrase.Any(char.IsSurrogate) && Pkcs12MacCheck.Verifies(contents, passphrase)
            ? null
            : BaseClassLibraryPkcs12MacRefusal(contents, passphrase);

    // LibreSSL refuses a passphrase outside the basic multilingual plane, as the BCL does, so it asks the BCL alone.
    private static string? BaseClassLibraryPkcs12MacRefusal(byte[] contents, string? passphrase)
    {
        try
        {
            SslStreamTlsProvider.DisposeAll(X509CertificateLoader.LoadPkcs12Collection(contents, passphrase, loaderLimits: MacAlone));
            return null;
        }
        catch (CryptographicException)
        {
            return TlsFailureMessages.OpenSslPkcs12PassphraseBad;
        }
    }

    // The BCL gets the file decrypted, once the MAC is checked: it does not have every cipher (ADR-1915), and Windows' own import, which
    // it calls, ends the process for some keys that do not decrypt (ADR-1933).
    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadPkcs12DecryptedByHand(byte[] contents, string? passphrase, int securityLevel, bool withLegacySchemes = false)
    {
        if (OpenSslPkcs12MacRefusal(contents, passphrase) is { } refusal)
        {
            return Failed(refusal);
        }

        byte[] decrypted = [];
        try
        {
            decrypted = Pkcs12Decryption.WithFirstKeyAlone(contents, passphrase ?? string.Empty, withLegacySchemes, out var signsWrongly);
            var loaded = LoadDecryptedPkcs12(decrypted, securityLevel);
            return signsWrongly && loaded.Certificate is { } certificate ? (WithSpoiledSignatures(certificate), null) : loaded;
        }
        catch (CipherFinalBlockLengthException)
        {
            return Failed(OpenSslPkcs12WrongFinalBlockLength);
        }
        catch (AsnContentException)
        {
            // A cipher without padding decrypts to anything, and only then is it found to be no safe or key.
            return Failed(TlsFailureMessages.OpenSslPkcs12ContentsMalformed);
        }
        catch (CryptographicException)
        {
            return Failed(TlsFailureMessages.OpenSslPkcs12NotDecrypted);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(decrypted);
        }
    }

    // The certificate with a key that signs what the server refuses, as curl's OpenSSL build signs with a key whose private
    // exponent and CRT parts are all wrong (BL-7378). The loaded key is the one recomputed from the primes, which only RSA has.
    private static HandBuiltKeyCertificate WithSpoiledSignatures(X509Certificate2 certificate)
    {
        using (certificate)
        {
            var withChain = certificate as ClientCertificateWithChain;
            SpoiledSignatureTlsSigningKey signingKey = new(new RsaTlsSigningKey(certificate.GetRSAPrivateKey()!));
            return new(certificate, withChain?.FurtherCertificates ?? [], signingKey)
            {
                HasFurtherKeyBelowSecurityLevel = withChain?.HasFurtherKeyBelowSecurityLevel ?? false,
            };
        }
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadDecryptedPkcs12(byte[] contents, int securityLevel)
    {
        X509Certificate2Collection certificates = [];
        try
        {
            // .NET lists the file's last certificate first, the order curl's OpenSSL build sends them in (measured with curl 8.24.0, ADR-1676).
            certificates = X509CertificateLoader.LoadPkcs12Collection(contents, null, loaderLimits: CertificatesAlone);
            return certificates.Count == 0 ? Failed(TlsFailureMessages.OpenSslPkcs12ClientCertificateMissing)
                : Pkcs12HandBuiltPrivateKeyInfo(certificates, contents) is { } privateKeyInfo
                ? WithHandBuiltPkcs12Key(certificates, privateKeyInfo, securityLevel)
                : WithBaseClassLibraryPkcs12Key(certificates, contents, securityLevel);
        }
        finally
        {
            SslStreamTlsProvider.DisposeAll(certificates);
        }
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) WithBaseClassLibraryPkcs12Key(
        X509Certificate2Collection certificates,
        byte[] contents,
        int securityLevel)
    {
        // Without a certificate that has its private key in the file, the BCL gives one without a key. It pairs the two by their
        // localKeyID alone, where OpenSSL takes a certificate only when the key is its own (BL-7378).
        var (certificate, failure) = ImportedPkcs12Key(() => X509CertificateLoader.LoadPkcs12(contents, null, Pkcs12KeyStorage));
        if (certificate is null)
        {
            return WithEcKeyTheSystemRefused(certificates, contents, securityLevel, (null, failure));
        }

        if (!certificate.HasPrivateKey || !IsKeyOfItsCertificate(certificate))
        {
            certificate.Dispose();
            return Failed(TlsFailureMessages.OpenSslPkcs12ClientCertificateMissing);
        }

        if (CertificateSecurityLevel.OfKey(certificate) < securityLevel)
        {
            certificate.Dispose();
            return Failed(TlsFailureMessages.OpenSslPkcs12ClientKeyTooSmall);
        }

        return (WithFurtherCertificates(certificate, CertificatesBeside(certificate, certificates), securityLevel), null);
    }

    /// <summary>
    /// Imports the key of a file that is already decrypted, so a failure is the system refusing the key, never a wrong passphrase (BL-7573).
    /// </summary>
    /// <param name="import">The system's import.</param>
    /// <returns>The certificate with its key, or the exit 58 failure naming the system's error.</returns>
    internal static (X509Certificate2? Certificate, ConnectResult? Failure) ImportedPkcs12Key(Func<X509Certificate2> import)
    {
        try
        {
            return (import(), null);
        }
        catch (CryptographicException exception)
        {
            return Failed(TlsFailureMessages.Pkcs12PrivateKeyNotImported(exception.HResult));
        }
    }

    // Whether what the RSA or EC private key signs verifies with the certificate's public key. Other algorithms are left unchecked.
    private static bool IsKeyOfItsCertificate(X509Certificate2 certificate)
    {
        byte[] signed = [1];
        using var rsa = certificate.GetRSAPrivateKey();
        if (rsa is not null)
        {
            using var publicKey = certificate.GetRSAPublicKey()!;
            return publicKey.VerifyData(signed, rsa.SignData(signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }

        using var ecdsa = certificate.GetECDsaPrivateKey();
        if (ecdsa is null)
        {
            return true;
        }

        using var ecPublicKey = certificate.GetECDsaPublicKey()!;
        return ecPublicKey.VerifyData(signed, ecdsa.SignData(signed, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256);
    }

    // The PKCS#12 file's key when it is one HandBuiltPrivateKeyReader reads, which the BCL's loader refuses (BL-7257), or null.
    // OpenSSL uses the first key alone. Without a certificate of such an algorithm there is none to find, and no time spent on it.
    private static byte[]? Pkcs12HandBuiltPrivateKeyInfo(X509Certificate2Collection certificates, byte[] contents) =>
        certificates.Any(certificate => HandBuiltPrivateKeyReader.Reads(certificate.PublicKey.Oid.Value))
        && Pkcs12FirstPrivateKey.Read(contents, string.Empty) is { } privateKeyInfo
        && HandBuiltPrivateKeyReader.Reads(HandBuiltPrivateKeyReader.AlgorithmOf(privateKeyInfo))
            ? privateKeyInfo
            : null;

    // OpenSSL takes the last certificate in the file that the key belongs to, and the rest are sent after it.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) WithHandBuiltPkcs12Key(
        X509Certificate2Collection certificates,
        byte[] privateKeyInfo,
        int securityLevel) =>
        WithSigningKey(
            certificates,
            certificate => HandBuiltSigningKeyFor(certificate, privateKeyInfo),
            securityLevel,
            Failed(TlsFailureMessages.OpenSslPkcs12ClientCertificateMissing));

    /// <summary>
    /// macOS imports no key for a certificate whose public key spells out its curve's parameters, so an EC key the system refuses
    /// is kept here and signed with, as a key <see cref="HandBuiltPrivateKeyReader" /> reads is (BL-7693).
    /// </summary>
    /// <param name="certificates">The file's certificates, without their keys.</param>
    /// <param name="contents">The decrypted file.</param>
    /// <param name="securityLevel">The level the certificate's key must reach.</param>
    /// <param name="refusal">The failure of the system's import.</param>
    /// <returns>The certificate with its key, or <paramref name="refusal" /> when no certificate's EC key is the file's first.</returns>
    internal static (X509Certificate2? Certificate, ConnectResult? Failure) WithEcKeyTheSystemRefused(
        X509Certificate2Collection certificates,
        byte[] contents,
        int securityLevel,
        (X509Certificate2? Certificate, ConnectResult? Failure) refusal) =>
        Pkcs12FirstPrivateKey.Read(contents, string.Empty) is { } privateKeyInfo && EcKeyOf(privateKeyInfo) is { } key
            ? WithSigningKey(certificates, certificate => IsPublicKeyOf(certificate, key) ? new EcdsaTlsSigningKey(key) : null, securityLevel, refusal)
            : refusal;

    private static ECDsa? EcKeyOf(byte[] privateKeyInfo)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportPkcs8PrivateKey(privateKeyInfo, out _);
            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            return null;
        }
    }

    // The certificate's public key is the key's point, uncompressed.
    private static bool IsPublicKeyOf(X509Certificate2 certificate, ECDsa key)
    {
        var point = key.ExportParameters(includePrivateParameters: false).Q;
        return certificate.PublicKey.EncodedKeyValue.RawData.AsSpan().SequenceEqual((byte[])[4, .. point.X!, .. point.Y!]);
    }

    // The first certificate a signing key is given for, carrying the others.
    private static (X509Certificate2? Certificate, ConnectResult? Failure) WithSigningKey(
        X509Certificate2Collection certificates,
        Func<X509Certificate2, TlsSigningKey?> signingKeyFor,
        int securityLevel,
        (X509Certificate2? Certificate, ConnectResult? Failure) noneFits)
    {
        foreach (var certificate in certificates)
        {
            if (signingKeyFor(certificate) is { } signingKey)
            {
                byte[][] further = CertificatesBeside(certificate, certificates);
                return CertificateSecurityLevel.OfKey(certificate) < securityLevel
                    ? Failed(TlsFailureMessages.OpenSslPkcs12ClientKeyTooSmall)
                    : (new HandBuiltKeyCertificate(certificate, further, signingKey) { HasFurtherKeyBelowSecurityLevel = further.Any(der => IsKeyBelow(der, securityLevel)) }, null);
            }
        }

        return noneFits;
    }

    private static TlsSigningKey? HandBuiltSigningKeyFor(X509Certificate2 certificate, byte[] privateKeyInfo)
    {
        try
        {
            return HandBuiltPrivateKeyReader.Read(privateKeyInfo, certificate.PublicKey.Oid.Value!, certificate.PublicKey.EncodedKeyValue.RawData);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static byte[][] CertificatesBeside(X509Certificate2 clientCertificate, X509Certificate2Collection certificates) =>
        [.. certificates.Select(certificate => certificate.RawData).Where(der => !der.AsSpan().SequenceEqual(clientCertificate.RawDataMemory.Span))];

    // The certificates after the first of a PEM text.
    private static byte[][] FurtherPemCertificates(string certificatePem)
    {
        var certificates = new X509Certificate2Collection();
        certificates.ImportFromPem(certificatePem);
        byte[][] further = [.. certificates.Skip(1).Select(certificate => certificate.RawData)];
        SslStreamTlsProvider.DisposeAll(certificates);
        return further;
    }

    private static bool IsKeyBelow(byte[] certificateDer, int securityLevel)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(certificateDer);
        return CertificateSecurityLevel.OfKey(certificate) < securityLevel;
    }

    // The certificate carrying those sent after it; one that stands alone is returned as it is. A PEM file's were judged
    // when it was read, so its level here is 0.
    private static X509Certificate2 WithFurtherCertificates(X509Certificate2 certificate, byte[][] furtherCertificates, int securityLevel)
    {
        if (furtherCertificates.Length == 0)
        {
            return certificate;
        }

        using (certificate)
        {
            return new ClientCertificateWithChain(certificate, furtherCertificates)
            {
                HasFurtherKeyBelowSecurityLevel = furtherCertificates.Any(der => IsKeyBelow(der, securityLevel)),
            };
        }
    }

    // A missing file is OpenSSL's "No such file or directory"; a directory, an unreadable
    // file or one with no PEM certificate in it, its "no start line".
    private static (string? CertificatePem, string? OpenSslError) ReadPemCertificates(string path, int securityLevel)
    {
        string text;
        try
        {
            text = PathAsGivenFiles.ForProcess.ReadAllText(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or ArgumentException)
        {
            return (null, TlsFailureMessages.OpenSslNoSuchFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            text = string.Empty;
        }

        return PemClientCertificateChain.Read(text, securityLevel);
    }

    // GetCertContentType throws for bytes that are no certificate format at all.
    private static bool IsPkcs12(byte[] contents)
    {
        try
        {
            return X509Certificate2.GetCertContentType(contents) == X509ContentType.Pkcs12;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    // An Ed25519, Ed448, ML-DSA or id-RSASSA-PSS certificate's key is read by hand, since the BCL holds
    // none of them on every platform (ADR-0301, STD-597); any other goes to the BCL.
    private static X509Certificate2 LoadWithPrivateKey(string certificatePem, byte[] key, bool isDer, string? passphrase, ClientCertificateLibrary library)
    {
        using var certificate = X509Certificate2.CreateFromPem(certificatePem);
        var keyAlgorithm = certificate.PublicKey.Oid.Value;
        if (HandBuiltPrivateKeyReader.Reads(keyAlgorithm))
        {
            var privateKeyInfo = isDer ? key : PemPrivateKeyInfo(Encoding.UTF8.GetString(key), passphrase, library);
            var signingKey = HandBuiltPrivateKeyReader.Read(privateKeyInfo, keyAlgorithm!, certificate.PublicKey.EncodedKeyValue.RawData);
            return new HandBuiltKeyCertificate(certificate, FurtherPemCertificates(certificatePem), signingKey);
        }

        using var withKey = isDer
            ? CombineWithDerKey(certificatePem, key)
            : CombineWithKey(certificatePem, Encoding.UTF8.GetString(key), passphrase, library);
        return WithFurtherCertificates(Reimport(withKey), FurtherPemCertificates(certificatePem), securityLevel: 0);
    }

    // The first PKCS#8 block in the file: an unencrypted one, or with a passphrase an
    // encrypted one, decrypted by hand (ADR-0354).
    private static byte[] PemPrivateKeyInfo(string keyPem, string? passphrase, ClientCertificateLibrary library)
    {
        var remaining = keyPem.AsSpan();
        while (PemEncoding.TryFind(remaining, out var fields))
        {
            var label = remaining[fields.Label];
            if (label.SequenceEqual(PrivateKeyLabel))
            {
                return Convert.FromBase64String(remaining[fields.Base64Data].ToString());
            }

            if (passphrase is not null && label.SequenceEqual(EncryptedPrivateKeyLabel))
            {
                return EncryptedPrivateKeyInfoDecryption.DecryptAs(library, Convert.FromBase64String(remaining[fields.Base64Data].ToString()), passphrase);
            }

            remaining = remaining[fields.Location.End..];
        }

        throw new CryptographicException("The key file holds no PEM PRIVATE KEY.");
    }

    // OpenSSL reads a DER key as PKCS#8, PKCS#1 RSA or SEC 1 EC, whichever it parses as; it
    // never decrypts one.
    private static X509Certificate2 CombineWithDerKey(string certificatePem, byte[] key)
    {
        foreach (var label in DerPrivateKeyLabels)
        {
            try
            {
                return X509Certificate2.CreateFromPem(certificatePem, PemEncoding.WriteString(label, key));
            }
            catch (CryptographicException)
            {
                // Not this encoding, or not this certificate's key; try the next.
            }
        }

        throw new CryptographicException();
    }

    // An encrypted key is decrypted by hand: a traditional one (Proc-Type 4,ENCRYPTED), which the BCL does not read (BL-3980), and
    // PKCS#8's ENCRYPTED PRIVATE KEY, of which the BCL takes other ciphers than the library matched (ADR-1934).
    private static X509Certificate2 CombineWithKey(string certificatePem, string keyPem, string? passphrase, ClientCertificateLibrary library) =>
        passphrase is null ? X509Certificate2.CreateFromPem(certificatePem, keyPem)
        : keyPem.Contains(EncryptedPrivateKeyBegin, StringComparison.Ordinal) ? X509Certificate2.CreateFromPem(certificatePem, PemEncoding.WriteString(PrivateKeyLabel, PemPrivateKeyInfo(keyPem, passphrase, library)))
        : keyPem.Contains(LegacyEncryptedPemHeader, StringComparison.Ordinal) ? X509Certificate2.CreateFromPem(certificatePem, TraditionalPemKeyDecryptor.Decrypt(keyPem, passphrase))
        : X509Certificate2.CreateFromPem(certificatePem, keyPem);

    // A round trip through PKCS#12 holds a key from PEM as one from a PKCS#12 file is held.
    private static X509Certificate2 Reimport(X509Certificate2 certificate) =>
        X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pkcs12), null, Pkcs12KeyStorage);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Failed(string message) =>
        (null, SslCertProblem(message));

    private static ConnectResult SslCertProblem(string message) =>
        ConnectResult.Failed(CurlExitCode.SslCertProblem, message);
}
