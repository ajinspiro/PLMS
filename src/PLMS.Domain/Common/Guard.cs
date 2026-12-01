using PLMS.Domain.Identity;

namespace PLMS.Domain.Common;

internal static class Guard
{
    public static bool TryNotBlank(string? value, out string trimmed)
    {
        trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length > 0;
    }

    public static DomainError Blank(string name) =>
        new("validation.blank", $"{name} must not be blank.");

    public static DomainError EmptyKey(string name) =>
        new("validation.empty_key", $"{name} must not be empty.");

    public static DomainError Positive(string name) =>
        new("validation.not_positive", $"{name} must be greater than zero.");

    public static DomainError OwnerMismatch(string what) =>
        new("ownership.mismatch", $"{what} belongs to a different user.");

    public static DomainError Rule(string code, string message) => new(code, message);

    public static bool IsValid(UserId value) => value.Value != Guid.Empty;

    public static bool SameOwner(UserId ownerId, UserId otherOwnerId) => ownerId == otherOwnerId;
}
