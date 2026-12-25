using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// Tells whether an issuing certificate's name constraints (RFC 5280 section 4.2.1.10) let it vouch for a server. It
/// fails closed (ADR-1821): only <c>dNSName</c> and <c>iPAddress</c> constraints are evaluated, and an issuer with any other
/// form, a <c>minimum</c> or <c>maximum</c>, or a constraint or name that does not read as one vouches for none.
/// </summary>
/// <param name="serverName">
/// The DNS name of the server connected to. The constraints must allow it beside the certificate's own names, since a
/// certificate that names the server only in its common name has no other name they would apply to.
/// </param>
/// <param name="serverCertificate">The server's certificate as DER.</param>
internal sealed class IssuerNameConstraints(string serverName, byte[] serverCertificate)
{
    private const string NameConstraintsOid = "2.5.29.30";
    private const string SubjectAlternativeNameOid = "2.5.29.17";

    private static readonly Asn1Tag DnsName = new(TagClass.ContextSpecific, 2);
    private static readonly Asn1Tag IpAddress = new(TagClass.ContextSpecific, 7);
    private static readonly Asn1Tag PermittedSubtrees = new(TagClass.ContextSpecific, 0, true);
    private static readonly Asn1Tag ExcludedSubtrees = new(TagClass.ContextSpecific, 1, true);

    /// <summary>Tells whether <paramref name="issuer" /> has no name constraints, or only ones that allow the server's names.</summary>
    /// <param name="issuer">The issuing certificate.</param>
    /// <returns><see langword="true" /> when every constraint was evaluated and allows every name.</returns>
    /// <exception cref="AsnContentException">A constraint is not one Curl evaluates, or a certificate's names do not read.</exception>
    public bool Allow(X509Certificate2 issuer) =>
        ExtensionsOf(issuer, NameConstraintsOid).All(extension => Allow(extension.RawData));

    private bool Allow(byte[] nameConstraints)
    {
        AsnReader constraints = new AsnReader(nameConstraints, AsnEncodingRules.DER).ReadSequence();
        List<Name> permitted = ReadSubtrees(constraints, PermittedSubtrees);
        List<Name> excluded = ReadSubtrees(constraints, ExcludedSubtrees);
        constraints.ThrowIfNotEmpty();

        List<Name> names = [new Name(DnsName, Encoding.ASCII.GetBytes(serverName.TrimEnd('.'))), .. NamesOfServerCertificate()];
        return names.All(name => IsPermitted(name, permitted) && !excluded.Exists(subtree => IsExcluded(name, subtree)));
    }

    private static IEnumerable<X509Extension> ExtensionsOf(X509Certificate2 certificate, string oid) =>
        certificate.Extensions.Where(extension => extension.Oid!.Value == oid);

    private List<Name> NamesOfServerCertificate()
    {
        using X509Certificate2 certificate = X509CertificateLoader.LoadCertificate(serverCertificate);
        List<Name> names = [];
        foreach (X509Extension extension in ExtensionsOf(certificate, SubjectAlternativeNameOid))
        {
            AsnReader alternatives = new AsnReader(extension.RawData, AsnEncodingRules.DER).ReadSequence();
            while (alternatives.HasData)
            {
                ReadAlternativeName(alternatives, names);
            }
        }

        return names;
    }

    // Names of other kinds say nothing about the server, and an issuer that constrains them is refused anyway.
    private static void ReadAlternativeName(AsnReader alternatives, List<Name> names)
    {
        Asn1Tag tag = alternatives.PeekTag();
        if (tag == DnsName || tag == IpAddress)
        {
            names.Add(new Name(tag, alternatives.ReadOctetString(tag)));
        }
        else
        {
            alternatives.ReadEncodedValue();
        }
    }

    private static List<Name> ReadSubtrees(AsnReader constraints, Asn1Tag kind)
    {
        List<Name> subtrees = [];
        if (!constraints.HasData || constraints.PeekTag() != kind)
        {
            return subtrees;
        }

        AsnReader encoded = constraints.ReadSequence(kind);
        while (encoded.HasData)
        {
            subtrees.Add(ReadSubtree(encoded.ReadSequence()));
        }

        return subtrees;
    }

    private static Name ReadSubtree(AsnReader subtree)
    {
        Asn1Tag tag = subtree.PeekTag();
        if (tag != DnsName && tag != IpAddress)
        {
            throw new AsnContentException("The name constraint is of a form Curl does not evaluate.");
        }

        Name constraint = new(tag, subtree.ReadOctetString(tag));
        subtree.ThrowIfNotEmpty();
        return IsDomainOrNetwork(constraint)
            ? constraint
            : throw new AsnContentException("The address constraint is not an address and a mask.");
    }

    private static bool IsDomainOrNetwork(Name constraint) =>
        constraint.Kind == DnsName || constraint.Value.Length == 8 || constraint.Value.Length == 32;

    // A name of a kind no permitted subtree is of is not constrained (RFC 5280 section 4.2.1.10).
    private static bool IsPermitted(Name name, List<Name> permitted)
    {
        List<Name> ofItsKind = permitted.FindAll(subtree => subtree.Kind == name.Kind);
        return ofItsKind.Count == 0 || ofItsKind.Exists(subtree => IsWithin(name, subtree));
    }

    private static bool IsWithin(Name name, Name subtree) =>
        name.Kind == DnsName ? IsWithinDomain(DomainOf(name), subtree) : IsWithinNetwork(name.Value, subtree.Value);

    private static bool IsExcluded(Name name, Name subtree) =>
        name.Kind == subtree.Kind && (name.Kind == DnsName ? TouchesDomain(DomainOf(name), subtree) : IsWithinNetwork(name.Value, subtree.Value));

    // A subtree is a domain and all below it; one written with a leading dot, as OpenSSL reads it, only what is below it.
    private static bool IsWithinDomain(string name, Name subtree)
    {
        string text = Encoding.ASCII.GetString(subtree.Value);
        string domain = CheckedDomain(text.StartsWith('.') ? text[1..] : text);
        return text.Length == 0
            || IsBelow(name, domain)
            || (text[0] != '.' && name.Equals(domain, StringComparison.OrdinalIgnoreCase));
    }

    // Excluding is read as widely as it can be: a leading dot excludes the domain itself too, and a wildcard name that
    // would cover something excluded is excluded.
    private static bool TouchesDomain(string name, Name subtree)
    {
        string domain = CheckedDomain(Encoding.ASCII.GetString(subtree.Value).TrimStart('.'));
        string covered = name.StartsWith("*.", StringComparison.Ordinal) ? name[2..] : name;
        return domain.Length == 0
            || covered.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || IsBelow(covered, domain)
            || (covered.Length < name.Length && IsBelow(domain, covered));
    }

    private static bool IsBelow(string name, string domain) => name.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    // A server's name: a domain, or a wildcard for the names one label below it.
    private static string DomainOf(Name name)
    {
        string text = Encoding.ASCII.GetString(name.Value);
        string domain = CheckedDomain(text.StartsWith("*.", StringComparison.Ordinal) ? text[2..] : text);
        return domain.Length > 0 ? text : throw new AsnContentException("The DNS name is empty.");
    }

    // Anything but dot-separated labels of letters, digits, '-' and '_' could be read otherwise elsewhere.
    private static string CheckedDomain(string text) =>
        text.Length == 0 || text.Split('.').All(label => label.Length > 0 && label.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
            ? text
            : throw new AsnContentException("The DNS name is not one Curl compares.");

    // The constraint is an address and its mask, of the same family as the name (RFC 5280 section 4.2.1.10).
    private static bool IsWithinNetwork(byte[] address, byte[] network) =>
        network.Length == address.Length * 2
        && !address.Where((value, index) => ((value ^ network[index]) & network[address.Length + index]) != 0).Any();

    /// <summary>A name, or the constraint on names of its kind: the DNS name's characters, or the address's octets and its mask's.</summary>
    /// <param name="Kind">The <c>GeneralName</c> tag.</param>
    /// <param name="Value">The content octets.</param>
    private sealed record Name(Asn1Tag Kind, byte[] Value);
}
