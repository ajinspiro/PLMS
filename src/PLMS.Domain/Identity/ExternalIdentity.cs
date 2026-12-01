using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

/// <summary>The OIDC issuer and subject. Email is never the identity key.</summary>
public sealed record ExternalIdentity
{
    public ExternalIdentity(string issuer, string subject)
    {
        Issuer = Guard.NotBlank(issuer, nameof(issuer));
        Subject = Guard.NotBlank(subject, nameof(subject));
    }

    public string Issuer { get; }

    public string Subject { get; }
}
