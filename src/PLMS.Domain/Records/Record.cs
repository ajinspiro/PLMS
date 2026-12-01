using System.Collections.ObjectModel;
using System.Text.Json;
using PLMS.Domain.Attachments;
using PLMS.Domain.Common;

namespace PLMS.Domain.Records;

/// <summary>Optional context. A Record never depends on the state of a referenced entity.</summary>
public sealed record RecordReferences(
    Guid? AssetId = null,
    Guid? QuestId = null,
    Guid? ObligationId = null,
    Guid? OccurrenceId = null);

/// <summary>
/// A historical account of an event. A Record has no mutators.
/// A correction is a new Record that holds the full corrected details.
/// </summary>
public sealed class Record : OwnedEntity
{
    private readonly List<Attachment> _attachments;

    private Record(
        Guid id,
        Guid ownerId,
        string type,
        string title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement> details,
        RecordReferences references,
        Guid? correctsRecordId,
        List<Attachment> attachments,
        DateTimeOffset recordedAt) : base(id, ownerId)
    {
        Type = type;
        Title = title;
        OccurredOn = occurredOn;
        Details = details;
        References = references;
        CorrectsRecordId = correctsRecordId;
        _attachments = attachments;
        RecordedAt = recordedAt;
    }

    /// <summary>For example "insurance-payment" or "vehicle-maintenance".</summary>
    public string Type { get; }

    public string Title { get; }

    /// <summary>When the event happened.</summary>
    public DateOnly OccurredOn { get; }

    /// <summary>Open (spec 9.3, 13.3 #1): event-specific details use a generic typed payload for now.</summary>
    public IReadOnlyDictionary<string, JsonElement> Details { get; }

    public RecordReferences References { get; }

    public Guid? CorrectsRecordId { get; }

    public IReadOnlyList<Attachment> Attachments => _attachments;

    public DateTimeOffset RecordedAt { get; }

    public static Record Create(
        Guid ownerId,
        string type,
        string title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement> details,
        RecordReferences references,
        IEnumerable<Attachment> attachments,
        DateTimeOffset now) =>
        Build(ownerId, type, title, occurredOn, details, references, null, attachments, now);

    /// <summary>The original Record stays unchanged. The correction holds the full corrected details.</summary>
    public static Record CreateCorrection(
        Record original,
        string type,
        string title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement> details,
        RecordReferences references,
        IEnumerable<Attachment> attachments,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(original);
        return Build(original.OwnerId, type, title, occurredOn, details, references, original.Id, attachments, now);
    }

    private static Record Build(
        Guid ownerId,
        string type,
        string title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement> details,
        RecordReferences references,
        Guid? correctsRecordId,
        IEnumerable<Attachment> attachments,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(attachments);

        var attachmentList = attachments.ToList();
        foreach (var attachment in attachmentList)
        {
            Guard.SameOwner(ownerId, attachment.OwnerId, "The attachment");
        }

        return new Record(
            Guid.CreateVersion7(),
            ownerId,
            Guard.NotBlank(type, nameof(type)),
            Guard.NotBlank(title, nameof(title)),
            occurredOn,
            new ReadOnlyDictionary<string, JsonElement>(new Dictionary<string, JsonElement>(details)),
            references,
            correctsRecordId,
            attachmentList,
            now);
    }
}
