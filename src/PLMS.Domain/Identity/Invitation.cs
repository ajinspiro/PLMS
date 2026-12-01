using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

public enum InvitationStatus
{
    Pending,
    Consumed,
    Revoked,
}

public sealed class Invitation : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    private Invitation(
        Guid id,
        Guid createdByAdministratorId,
        string email,
        string tokenHash,
        DateTimeOffset createdAt) : base(id)
    {
        CreatedByAdministratorId = createdByAdministratorId;
        Email = email;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = createdAt + Lifetime;
    }

    public Guid CreatedByAdministratorId { get; }

    public string Email { get; }

    public string TokenHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public InvitationStatus Status { get; private set; } = InvitationStatus.Pending;

    public DateTimeOffset? ConsumedAt { get; private set; }

    public Guid? ConsumedByUserId { get; private set; }

    public static Invitation Create(
        Guid administratorId,
        string email,
        string tokenHash,
        DateTimeOffset now) =>
        new(
            Guid.CreateVersion7(),
            Guard.NotEmpty(administratorId, nameof(administratorId)),
            Guard.NotBlank(email, nameof(email)),
            Guard.NotBlank(tokenHash, nameof(tokenHash)),
            now);

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Revocation applies only to unused invitations.</summary>
    public void Revoke()
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new DomainException("Only an unused invitation can be revoked.");
        }

        Status = InvitationStatus.Revoked;
    }

    public void Accept(string token, string authenticatedEmail, Guid userId, DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new DomainException("The invitation was already used or revoked.");
        }

        if (IsExpired(now))
        {
            throw new DomainException("The invitation has expired.");
        }

        if (!SecureToken.Matches(Guard.NotBlank(token, nameof(token)), TokenHash))
        {
            throw new DomainException("The invitation token is not valid.");
        }

        if (!string.Equals(Email, authenticatedEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("The authenticated email does not match the invitation.");
        }

        Status = InvitationStatus.Consumed;
        ConsumedAt = now;
        ConsumedByUserId = Guard.NotEmpty(userId, nameof(userId));
    }
}
