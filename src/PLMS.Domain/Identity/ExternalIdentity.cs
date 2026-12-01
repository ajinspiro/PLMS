using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

/// <summary>The OIDC issuer and subject. Email is never the identity key.</summary>
public sealed record ExternalIdentity
{
    private ExternalIdentity(string issuer, string subject)
    {
        Issuer = issuer;
        Subject = subject;
    }

    public string Issuer { get; }

    public string Subject { get; }

    public static Result<ExternalIdentity> Create(string? issuer, string? subject)
    {
        if (!Guard.TryNotBlank(issuer, out var normalizedIssuer))
        {
            return Result<ExternalIdentity>.Failure(Guard.Blank(nameof(issuer)));
        }

        if (!Guard.TryNotBlank(subject, out var normalizedSubject))
        {
            return Result<ExternalIdentity>.Failure(Guard.Blank(nameof(subject)));
        }

        return Result<ExternalIdentity>.Success(new ExternalIdentity(normalizedIssuer, normalizedSubject));
    }
}
