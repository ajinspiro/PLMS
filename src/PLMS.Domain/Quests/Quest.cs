using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Quests;

public readonly record struct QuestId
{
    private QuestId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<QuestId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<QuestId>.Failure(Guard.EmptyKey(nameof(QuestId)))
            : Result<QuestId>.Success(new QuestId(value));

    public static QuestId New() => new(Guid.CreateVersion7());
}

// Open (spec 7, 13.6 #3): the complete state set and transitions are not final.
public enum QuestStatus
{
    Active,
    Paused,
    Abandoned,
    Completed,
}

public sealed class Quest : OwnedEntity<QuestId>
{
    private readonly HashSet<QuestId> _relatedQuestIds = [];

    private Quest(QuestId id, UserId ownerId, string title, string? description, DateOnly? deadline, DateTimeOffset createdAt)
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
    public IReadOnlyCollection<QuestId> RelatedQuestIds => _relatedQuestIds;

    public static Result<Quest> Create(
        UserId ownerId,
        string? title,
        string? description,
        DateOnly? deadline,
        DateTimeOffset now)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<Quest>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (!Guard.TryNotBlank(title, out var normalizedTitle))
        {
            return Result<Quest>.Failure(Guard.Blank(nameof(title)));
        }

        return Result<Quest>.Success(new Quest(QuestId.New(), ownerId, normalizedTitle, description, deadline, now));
    }

    public void ChangeDeadline(DateOnly? deadline) => Deadline = deadline;

    public Result<Unit> Pause()
    {
        if (Status != QuestStatus.Active)
        {
            return Result<Unit>.Failure(
                Guard.Rule("quest.invalid_transition", $"A {Status} Quest cannot be paused."));
        }

        Status = QuestStatus.Paused;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Resume()
    {
        if (Status != QuestStatus.Paused)
        {
            return Result<Unit>.Failure(
                Guard.Rule("quest.invalid_transition", "Only a paused Quest can be resumed."));
        }

        Status = QuestStatus.Active;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Abandon()
    {
        if (Status is not (QuestStatus.Active or QuestStatus.Paused))
        {
            return Result<Unit>.Failure(
                Guard.Rule("quest.invalid_transition", $"A {Status} Quest cannot be abandoned."));
        }

        Status = QuestStatus.Abandoned;
        return Result<Unit>.Success(new Unit());
    }

    /// <summary>Completion is always an explicit user action. Task completion never completes a Quest.</summary>
    public Result<Unit> Complete()
    {
        if (Status != QuestStatus.Active)
        {
            return Result<Unit>.Failure(
                Guard.Rule("quest.invalid_transition", $"A {Status} Quest cannot be completed."));
        }

        Status = QuestStatus.Completed;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> LinkTo(Quest? other)
    {
        if (other is null)
        {
            return Result<Unit>.Failure(Guard.Rule("quest.missing_related", "A related Quest is required."));
        }

        if (!Guard.SameOwner(OwnerId, other.OwnerId))
        {
            return Result<Unit>.Failure(Guard.OwnerMismatch("The related Quest"));
        }

        if (other.Id == Id)
        {
            return Result<Unit>.Failure(Guard.Rule("quest.self_link", "A Quest cannot be linked to itself."));
        }

        _relatedQuestIds.Add(other.Id);
        other._relatedQuestIds.Add(Id);
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Unlink(Quest? other)
    {
        if (other is null)
        {
            return Result<Unit>.Failure(Guard.Rule("quest.missing_related", "A related Quest is required."));
        }

        _relatedQuestIds.Remove(other.Id);
        other._relatedQuestIds.Remove(Id);
        return Result<Unit>.Success(new Unit());
    }
}
