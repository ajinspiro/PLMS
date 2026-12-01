using PLMS.Domain.Common;

namespace PLMS.Domain.Quests;

public enum TaskItemStatus
{
    Open,
    Completed,
}

/// <summary>
/// A discrete action. It is named TaskItem to avoid a clash with System.Threading.Tasks.Task.
/// It belongs to at most one Quest and has no link to an Obligation.
/// </summary>
public sealed class TaskItem : OwnedEntity<TaskItemId>
{
    private TaskItem(TaskItemId id, UserId ownerId, string title, string? notes, QuestId? questId, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        Title = title;
        Notes = notes;
        QuestId = questId;
        CreatedAt = createdAt;
    }

    public string Title { get; }

    public string? Notes { get; }

    public QuestId? QuestId { get; private set; }

    public TaskItemStatus Status { get; private set; } = TaskItemStatus.Open;

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static Result<TaskItem> Create(
        UserId ownerId,
        string? title,
        string? notes,
        Quest? quest,
        DateTimeOffset now)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<TaskItem>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (quest is not null)
        {
            if (!Guard.SameOwner(ownerId, quest.OwnerId))
            {
                return Result<TaskItem>.Failure(Guard.OwnerMismatch("The Quest"));
            }
        }

        if (!Guard.TryNotBlank(title, out var normalizedTitle))
        {
            return Result<TaskItem>.Failure(Guard.Blank(nameof(title)));
        }

        return Result<TaskItem>.Success(new TaskItem(TaskItemId.New(), ownerId, normalizedTitle, notes, quest?.Id, now));
    }

    public Result<Unit> AssignToQuest(Quest? quest)
    {
        if (quest is null)
        {
            return Result<Unit>.Failure(Guard.Rule("quest.missing", "A Quest is required."));
        }

        if (!Guard.SameOwner(OwnerId, quest.OwnerId))
        {
            return Result<Unit>.Failure(Guard.OwnerMismatch("The Quest"));
        }

        QuestId = quest.Id;
        return Result<Unit>.Success(new Unit());
    }

    public void RemoveFromQuest() => QuestId = null;

    /// <summary>A completed Task stays completed.</summary>
    public Result<Unit> Complete(DateTimeOffset now)
    {
        if (Status == TaskItemStatus.Completed)
        {
            return Result<Unit>.Failure(Guard.Rule("task.already_completed", "The Task is already completed."));
        }

        Status = TaskItemStatus.Completed;
        CompletedAt = now;
        return Result<Unit>.Success(new Unit());
    }
}
