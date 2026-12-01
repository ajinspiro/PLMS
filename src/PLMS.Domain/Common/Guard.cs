namespace PLMS.Domain.Common;

internal static class Guard
{
    public static string NotBlank(string? value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new DomainException($"{name} must not be blank.")
            : value.Trim();

    public static Guid NotEmpty(Guid value, string name) =>
        value == Guid.Empty
            ? throw new DomainException($"{name} must not be empty.")
            : value;

    public static decimal Positive(decimal value, string name) =>
        value > 0
            ? value
            : throw new DomainException($"{name} must be greater than zero.");

    public static void SameOwner(Guid ownerId, Guid otherOwnerId, string what)
    {
        if (ownerId != otherOwnerId)
        {
            throw new DomainException($"{what} belongs to a different user.");
        }
    }
}
