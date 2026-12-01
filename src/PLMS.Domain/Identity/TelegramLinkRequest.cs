using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

/// <summary>A pending Telegram identity waiting for an authenticated user to confirm the link.</summary>
public sealed class TelegramLinkRequest : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private TelegramLinkRequest(Guid id, long telegramUserId, string tokenHash, DateTimeOffset createdAt)
        : base(id)
    {
        TelegramUserId = telegramUserId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = createdAt + Lifetime;
    }

    public long TelegramUserId { get; }

    public string TokenHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public static TelegramLinkRequest Create(long telegramUserId, string tokenHash, DateTimeOffset now) =>
        new(Guid.CreateVersion7(), telegramUserId, Guard.NotBlank(tokenHash, nameof(tokenHash)), now);

    /// <summary>Consumes the token and returns the Telegram user ID to link.</summary>
    public long Consume(string token, DateTimeOffset now)
    {
        if (ConsumedAt is not null)
        {
            throw new DomainException("The linking token was already used.");
        }

        if (now >= ExpiresAt)
        {
            throw new DomainException("The linking token has expired.");
        }

        if (!SecureToken.Matches(Guard.NotBlank(token, nameof(token)), TokenHash))
        {
            throw new DomainException("The linking token is not valid.");
        }

        ConsumedAt = now;
        return TelegramUserId;
    }
}
