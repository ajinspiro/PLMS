namespace PLMS.Domain.Common;

public readonly record struct UserId
{
    private UserId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<UserId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(UserId), static id => new UserId(id));

    public static UserId New() => new(Guid.CreateVersion7());
}

public readonly record struct AssetId
{
    private AssetId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AssetId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(AssetId), static id => new AssetId(id));

    public static AssetId New() => new(Guid.CreateVersion7());
}

public readonly record struct UsageReadingId
{
    private UsageReadingId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<UsageReadingId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(UsageReadingId), static id => new UsageReadingId(id));

    public static UsageReadingId New() => new(Guid.CreateVersion7());
}

public readonly record struct InvitationId
{
    private InvitationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<InvitationId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(InvitationId), static id => new InvitationId(id));

    public static InvitationId New() => new(Guid.CreateVersion7());
}

public readonly record struct TelegramLinkRequestId
{
    private TelegramLinkRequestId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<TelegramLinkRequestId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(TelegramLinkRequestId), static id => new TelegramLinkRequestId(id));

    public static TelegramLinkRequestId New() => new(Guid.CreateVersion7());
}

public readonly record struct QuestId
{
    private QuestId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<QuestId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(QuestId), static id => new QuestId(id));

    public static QuestId New() => new(Guid.CreateVersion7());
}

public readonly record struct TaskItemId
{
    private TaskItemId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<TaskItemId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(TaskItemId), static id => new TaskItemId(id));

    public static TaskItemId New() => new(Guid.CreateVersion7());
}

public readonly record struct ProgressEntryId
{
    private ProgressEntryId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ProgressEntryId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(ProgressEntryId), static id => new ProgressEntryId(id));

    public static ProgressEntryId New() => new(Guid.CreateVersion7());
}

public readonly record struct ReminderId
{
    private ReminderId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ReminderId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(ReminderId), static id => new ReminderId(id));

    public static ReminderId New() => new(Guid.CreateVersion7());
}

public readonly record struct NotificationId
{
    private NotificationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<NotificationId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(NotificationId), static id => new NotificationId(id));

    public static NotificationId New() => new(Guid.CreateVersion7());
}

public readonly record struct RecordId
{
    private RecordId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<RecordId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(RecordId), static id => new RecordId(id));

    public static RecordId New() => new(Guid.CreateVersion7());
}

public readonly record struct ObligationId
{
    private ObligationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ObligationId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(ObligationId), static id => new ObligationId(id));

    public static ObligationId New() => new(Guid.CreateVersion7());
}

public readonly record struct ObligationOccurrenceId
{
    private ObligationOccurrenceId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ObligationOccurrenceId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(ObligationOccurrenceId), static id => new ObligationOccurrenceId(id));

    public static ObligationOccurrenceId New() => new(Guid.CreateVersion7());
}

public readonly record struct AttachmentId
{
    private AttachmentId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AttachmentId> Create(Guid value) =>
        EntityKeyFactory.Create(value, nameof(AttachmentId), static id => new AttachmentId(id));

    public static AttachmentId New() => new(Guid.CreateVersion7());
}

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
