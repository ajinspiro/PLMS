namespace PLMS.Domain.Common;

public sealed record DomainError(string Code, string Message);

public readonly record struct Unit;

public union Result<TValue>(TValue, DomainError)
{
    public static Result<TValue> Success(TValue value) => new(value);

    public static Result<TValue> Failure(DomainError error) => new(error);
}
