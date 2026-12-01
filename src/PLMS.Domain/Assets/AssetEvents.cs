using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Assets;

public sealed record AssetRetired(UserId OwnerId, AssetId AssetId, DateTimeOffset RetiredAt) : IDomainEvent;
