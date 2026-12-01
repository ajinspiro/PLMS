using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

public sealed record AssetRetired(UserId OwnerId, AssetId AssetId, DateTimeOffset RetiredAt) : IDomainEvent;
