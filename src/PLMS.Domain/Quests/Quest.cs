using PLMS.Domain.Common;

namespace PLMS.Domain.Quests;

// Open (spec 7, 13.6 #3): the complete state set and transitions are not final.
public enum QuestStatus
{
    Active,
    Paused,
    Abandoned,
    Completed,
}

public sealed class Quest : OwnedEntity
{
    private readonly HashSet<Guid> _relatedQuestIds = [];

    private Quest(Guid id, Guid ownerId, string title, string? description, DateOnly? deadline, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        Title = title;
        Description = description;
        Deadline = deadline;
        CreatedAt = createdAt;
    }

    public string Title { get; }

    public string? Description { get; }

    public DateOnly? Deadline { get; private set; }

    public QuestStatus Status { get; private set; } = QuestStatus.Active;

    public DateTimeOffset CreatedAt { get; }

    /// <summary>Related Quests are arbitrary links. A parent-child structure is not decided.</summary>
    public IReadOnlyCollection<Guid> RelatedQuestIds => _relatedQuestIds;

    public static Quest Create(
        Guid ownerId,
        string title,
        string? description,
        DateOnly? deadline,
        DateTimeOffset now) =>
        new(Guid.CreateVersion7(), ownerId, Guard.NotBlank(title, nameof(title)), description, deadline, now);

    public void ChangeDeadline(DateOnly? deadline) => Deadline = deadline;

    public void Pause()
    {
        if (Status != QuestStatus.Active)
        {
            throw new DomainException($"A {Status} Quest cannot be paused.");
        }

        Status = QuestStatus.Paused;
    }

    public void Resume()
    {
        if (Status != QuestStatus.Paused)
        {
            throw new DomainException("Only a paused Quest can be resumed.");
        }

        Status = QuestStatus.Active;
    }

    public void Abandon()
    {
        if (Status is not (QuestStatus.Active or QuestStatus.Paused))
        {
            throw new DomainException($"A {Status} Quest cannot be abandoned.");
        }

        Status = QuestStatus.Abandoned;
    }

    /// <summary>Completion is always an explicit user action. Task completion never completes a Quest.</summary>
    public void Complete()
    {
        if (Status != QuestStatus.Active)
        {
            throw new DomainException($"A {Status} Quest cannot be completed.");
        }

        Status = QuestStatus.Completed;
    }

    public void LinkTo(Quest other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Guard.SameOwner(OwnerId, other.OwnerId, "The related Quest");
        if (other.Id == Id)
        {
            throw new DomainException("A Quest cannot be linked to itself.");
        }

        _relatedQuestIds.Add(other.Id);
        other._relatedQuestIds.Add(Id);
    }

    public void Unlink(Quest other)
    {
        ArgumentNullException.ThrowIfNull(other);
        _relatedQuestIds.Remove(other.Id);
        other._relatedQuestIds.Remove(Id);
    }
}
