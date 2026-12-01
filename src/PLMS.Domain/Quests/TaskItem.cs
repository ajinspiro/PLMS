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
public sealed class TaskItem : OwnedEntity
{
    private TaskItem(Guid id, Guid ownerId, string title, string? notes, Guid? questId, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        Title = title;
        Notes = notes;
        QuestId = questId;
        CreatedAt = createdAt;
    }

    public string Title { get; }

    public string? Notes { get; }

    public Guid? QuestId { get; private set; }

    public TaskItemStatus Status { get; private set; } = TaskItemStatus.Open;

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static TaskItem Create(
        Guid ownerId,
        string title,
        string? notes,
        Quest? quest,
        DateTimeOffset now)
    {
        if (quest is not null)
        {
            Guard.SameOwner(ownerId, quest.OwnerId, "The Quest");
        }

        return new TaskItem(Guid.CreateVersion7(), ownerId, Guard.NotBlank(title, nameof(title)), notes, quest?.Id, now);
    }

    public void AssignToQuest(Quest quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        Guard.SameOwner(OwnerId, quest.OwnerId, "The Quest");
        QuestId = quest.Id;
    }

    public void RemoveFromQuest() => QuestId = null;

    /// <summary>A completed Task stays completed.</summary>
    public void Complete(DateTimeOffset now)
    {
        if (Status == TaskItemStatus.Completed)
        {
            throw new DomainException("The Task is already completed.");
        }

        Status = TaskItemStatus.Completed;
        CompletedAt = now;
    }
}
