namespace PLMS.Domain.Common;

internal static class EntityKeyFactory
{
    public static Result<TKey> Create<TKey>(Guid value, string name, Func<Guid, TKey> create)
    {
        if (value == Guid.Empty)
        {
            return Result<TKey>.Failure(Guard.EmptyKey(name));
        }

        return Result<TKey>.Success(create(value));
    }
}
