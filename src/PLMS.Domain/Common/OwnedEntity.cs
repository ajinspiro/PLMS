namespace PLMS.Domain.Common;

/// <summary>A domain object that belongs to exactly one ApplicationUser.</summary>
public abstract class OwnedEntity : Entity
{
    protected OwnedEntity(Guid id, Guid ownerId) : base(id) =>
        OwnerId = Guard.NotEmpty(ownerId, nameof(ownerId));

    public Guid OwnerId { get; }
}
