using PLMS.Domain.Common;

namespace PLMS.Domain.Identity;

public enum UserStatus
{
    Active,
    Disabled,
}

public sealed class ApplicationUser : Entity
{
    private ApplicationUser(
        Guid id,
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

    public static ApplicationUser Register(
        ExternalIdentity identity,
        string email,
        bool isAdministrator,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return new ApplicationUser(
            Guid.CreateVersion7(),
            identity,
            Guard.NotBlank(email, nameof(email)),
            isAdministrator,
            now);
    }

    public void Disable() => Status = UserStatus.Disabled;

    public void Enable() => Status = UserStatus.Active;

    // The rule that one Telegram account links to one user needs a uniqueness check across users.
    public void LinkTelegram(long telegramUserId)
    {
        if (Status != UserStatus.Active)
        {
            throw new DomainException("A disabled user cannot link a Telegram account.");
        }

        if (TelegramUserId is not null)
        {
            throw new DomainException("A Telegram account is already linked. Unlink it first.");
        }

        TelegramUserId = telegramUserId;
    }

    public void UnlinkTelegram() => TelegramUserId = null;
}
