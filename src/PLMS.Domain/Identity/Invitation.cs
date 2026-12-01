using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

public readonly record struct InvitationId
{
    private InvitationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<InvitationId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<InvitationId>.Failure(Guard.EmptyKey(nameof(InvitationId)))
            : Result<InvitationId>.Success(new InvitationId(value));

    public static InvitationId New() => new(Guid.CreateVersion7());
}

public enum InvitationStatus
{
    Pending,
    Consumed,
    Revoked,
}

public sealed class Invitation : Entity<InvitationId>
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    private Invitation(
        InvitationId id,
        UserId createdByAdministratorId,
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

    public UserId CreatedByAdministratorId { get; }

    public string Email { get; }

    public string TokenHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public InvitationStatus Status { get; private set; } = InvitationStatus.Pending;

    public DateTimeOffset? ConsumedAt { get; private set; }

    public UserId? ConsumedByUserId { get; private set; }

    public static Result<Invitation> Create(
        UserId administratorId,
        string? email,
        string? tokenHash,
        DateTimeOffset now)
    {
        if (!Guard.IsValid(administratorId))
        {
            return Result<Invitation>.Failure(Guard.EmptyKey(nameof(administratorId)));
        }

        if (!Guard.TryNotBlank(email, out var normalizedEmail))
        {
            return Result<Invitation>.Failure(Guard.Blank(nameof(email)));
        }

        if (!Guard.TryNotBlank(tokenHash, out var normalizedTokenHash))
        {
            return Result<Invitation>.Failure(Guard.Blank(nameof(tokenHash)));
        }

        return Result<Invitation>.Success(new Invitation(
            InvitationId.New(),
            administratorId,
            normalizedEmail,
            normalizedTokenHash,
            now));
    }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Revocation applies only to unused invitations.</summary>
    public Result<Unit> Revoke()
    {
        if (Status != InvitationStatus.Pending)
        {
            return Result<Unit>.Failure(
                Guard.Rule("invitation.not_pending", "Only an unused invitation can be revoked."));
        }

        Status = InvitationStatus.Revoked;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Accept(string? token, string? authenticatedEmail, UserId userId, DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending)
        {
            return Result<Unit>.Failure(
                Guard.Rule("invitation.not_pending", "The invitation was already used or revoked."));
        }

        if (IsExpired(now))
        {
            return Result<Unit>.Failure(Guard.Rule("invitation.expired", "The invitation has expired."));
        }

        if (!Guard.TryNotBlank(token, out var normalizedToken)
            || !SecureToken.Matches(normalizedToken, TokenHash))
        {
            return Result<Unit>.Failure(Guard.Rule("invitation.invalid_token", "The invitation token is not valid."));
        }

        if (string.IsNullOrWhiteSpace(authenticatedEmail)
            || !string.Equals(Email, authenticatedEmail.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result<Unit>.Failure(
                Guard.Rule("invitation.email_mismatch", "The authenticated email does not match the invitation."));
        }

        if (!Guard.IsValid(userId))
        {
            return Result<Unit>.Failure(Guard.EmptyKey(nameof(userId)));
        }

        Status = InvitationStatus.Consumed;
        ConsumedAt = now;
        ConsumedByUserId = userId;
        return Result<Unit>.Success(new Unit());
    }
}
