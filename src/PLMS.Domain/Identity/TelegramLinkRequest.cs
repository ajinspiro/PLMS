using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

public readonly record struct TelegramLinkRequestId
{
    private TelegramLinkRequestId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<TelegramLinkRequestId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<TelegramLinkRequestId>.Failure(Guard.EmptyKey(nameof(TelegramLinkRequestId)))
            : Result<TelegramLinkRequestId>.Success(new TelegramLinkRequestId(value));

    public static TelegramLinkRequestId New() => new(Guid.CreateVersion7());
}

/// <summary>A pending Telegram identity waiting for an authenticated user to confirm the link.</summary>
public sealed class TelegramLinkRequest : Entity<TelegramLinkRequestId>
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private TelegramLinkRequest(TelegramLinkRequestId id, long telegramUserId, string tokenHash, DateTimeOffset createdAt)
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

    public static Result<TelegramLinkRequest> Create(long telegramUserId, string? tokenHash, DateTimeOffset now)
    {
        if (!Guard.TryNotBlank(tokenHash, out var normalizedTokenHash))
        {
            return Result<TelegramLinkRequest>.Failure(Guard.Blank(nameof(tokenHash)));
        }

        return Result<TelegramLinkRequest>.Success(
            new TelegramLinkRequest(TelegramLinkRequestId.New(), telegramUserId, normalizedTokenHash, now));
    }

    /// <summary>Consumes the token and returns the Telegram user ID to link.</summary>
    public Result<long> Consume(string? token, DateTimeOffset now)
    {
        if (ConsumedAt is not null)
        {
            return Result<long>.Failure(Guard.Rule("telegram_link.already_used", "The linking token was already used."));
        }

        if (now >= ExpiresAt)
        {
            return Result<long>.Failure(Guard.Rule("telegram_link.expired", "The linking token has expired."));
        }

        if (!Guard.TryNotBlank(token, out var normalizedToken)
            || !SecureToken.Matches(normalizedToken, TokenHash))
        {
            return Result<long>.Failure(Guard.Rule("telegram_link.invalid_token", "The linking token is not valid."));
        }

        ConsumedAt = now;
        return Result<long>.Success(TelegramUserId);
    }
}
