using PLMS.Domain.Attachments;
using PLMS.Domain.Common;

namespace PLMS.Domain.Quests;

/// <summary>Learning, actions, discoveries, or reflections. It belongs to one Quest and has no link to a Task.</summary>
public sealed class ProgressEntry : OwnedEntity
{
    private readonly List<Attachment> _attachments = [];

    private ProgressEntry(Guid id, Guid ownerId, Guid questId, string text, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        QuestId = questId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid QuestId { get; }

    public string Text { get; }

    public DateTimeOffset CreatedAt { get; }

    public IReadOnlyList<Attachment> Attachments => _attachments;

    public static ProgressEntry Create(Quest quest, string text, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return new ProgressEntry(Guid.CreateVersion7(), quest.OwnerId, quest.Id, Guard.NotBlank(text, nameof(text)), now);
    }

    public void AddAttachment(Attachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        Guard.SameOwner(OwnerId, attachment.OwnerId, "The attachment");
        _attachments.Add(attachment);
    }
}
