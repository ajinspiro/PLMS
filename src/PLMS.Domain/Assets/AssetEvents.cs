using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

public sealed record AssetRetired(Guid OwnerId, Guid AssetId, DateTimeOffset RetiredAt) : IDomainEvent;
