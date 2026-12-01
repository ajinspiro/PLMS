using PLMS.Domain.Identity;

namespace PLMS.Domain.Common;

/// <summary>A domain object that belongs to exactly one ApplicationUser.</summary>
public abstract class OwnedEntity<TKey> : Entity<TKey> where TKey : notnull
{
    protected OwnedEntity(TKey id, UserId ownerId) : base(id) => OwnerId = ownerId;

    public UserId OwnerId { get; }
}
