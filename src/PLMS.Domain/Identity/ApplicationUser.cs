using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

public readonly record struct UserId
{
    private UserId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<UserId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<UserId>.Failure(Guard.EmptyKey(nameof(UserId)))
            : Result<UserId>.Success(new UserId(value));

    public static UserId New() => new(Guid.CreateVersion7());
}

public enum UserStatus
{
    Active,
    Disabled,
}

public sealed class ApplicationUser : Entity<UserId>
{
    private ApplicationUser(
        UserId id,
        ExternalIdentity identity,
        string email,
        bool isAdministrator,
        DateTimeOffset createdAt) : base(id)
    {
        Identity = identity;
        Email = email;
        IsAdministrator = isAdministrator;
        CreatedAt = createdAt;
    }

    public ExternalIdentity Identity { get; }

    public string Email { get; }

    public bool IsAdministrator { get; }

    public UserStatus Status { get; private set; } = UserStatus.Active;

    public long? TelegramUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public static Result<ApplicationUser> Register(
        ExternalIdentity? identity,
        string? email,
        bool isAdministrator,
        DateTimeOffset now)
    {
        if (identity is null)
        {
            return Result<ApplicationUser>.Failure(
                Guard.Rule("identity.missing", "An external identity is required."));
        }

        if (!Guard.TryNotBlank(email, out var normalizedEmail))
        {
            return Result<ApplicationUser>.Failure(Guard.Blank(nameof(email)));
        }

        return Result<ApplicationUser>.Success(new ApplicationUser(
            UserId.New(),
            identity,
            normalizedEmail,
            isAdministrator,
            now));
    }

    public void Disable() => Status = UserStatus.Disabled;

    public void Enable() => Status = UserStatus.Active;

    // The rule that one Telegram account links to one user needs a uniqueness check across users.
    public Result<Unit> LinkTelegram(long telegramUserId)
    {
        if (Status != UserStatus.Active)
        {
            return Result<Unit>.Failure(
                Guard.Rule("user.disabled", "A disabled user cannot link a Telegram account."));
        }

        if (TelegramUserId is not null)
        {
            return Result<Unit>.Failure(
                Guard.Rule("user.telegram_already_linked", "A Telegram account is already linked. Unlink it first."));
        }

        TelegramUserId = telegramUserId;
        return Result<Unit>.Success(new Unit());
    }

    public void UnlinkTelegram() => TelegramUserId = null;
}
