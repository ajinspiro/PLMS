using PLMS.Domain.Attachments;
using PLMS.Domain.Common;

namespace PLMS.Domain.Quests;

/// <summary>Learning, actions, discoveries, or reflections. It belongs to one Quest and has no link to a Task.</summary>
public sealed class ProgressEntry : OwnedEntity<ProgressEntryId>
{
    private readonly List<Attachment> _attachments = [];

    private ProgressEntry(ProgressEntryId id, UserId ownerId, QuestId questId, string text, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        QuestId = questId;
        Text = text;
        CreatedAt = createdAt;
    }

    public QuestId QuestId { get; }

    public string Text { get; }

    public DateTimeOffset CreatedAt { get; }

    public IReadOnlyList<Attachment> Attachments => _attachments;

    public static Result<ProgressEntry> Create(Quest? quest, string? text, DateTimeOffset now)
    {
        if (quest is null)
        {
            return Result<ProgressEntry>.Failure(Guard.Rule("quest.missing", "A Quest is required."));
        }

        if (!Guard.TryNotBlank(text, out var normalizedText))
        {
            return Result<ProgressEntry>.Failure(Guard.Blank(nameof(text)));
        }

        return Result<ProgressEntry>.Success(
            new ProgressEntry(ProgressEntryId.New(), quest.OwnerId, quest.Id, normalizedText, now));
    }

    public Result<Unit> AddAttachment(Attachment? attachment)
    {
        if (attachment is null)
        {
            return Result<Unit>.Failure(Guard.Rule("attachment.missing", "An attachment is required."));
        }

        if (!Guard.SameOwner(OwnerId, attachment.OwnerId))
        {
            return Result<Unit>.Failure(Guard.OwnerMismatch("The attachment"));
        }

        _attachments.Add(attachment);
        return Result<Unit>.Success(new Unit());
    }
}
