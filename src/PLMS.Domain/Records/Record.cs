using System.Collections.ObjectModel;
using System.Text.Json;
using PLMS.Domain.Assets;
using PLMS.Domain.Attachments;
using PLMS.Domain.Common;
using PLMS.Domain.Identity;
using PLMS.Domain.Obligations;
using PLMS.Domain.Quests;

namespace PLMS.Domain.Records;

public readonly record struct RecordId
{
    private RecordId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<RecordId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<RecordId>.Failure(Guard.EmptyKey(nameof(RecordId)))
            : Result<RecordId>.Success(new RecordId(value));

    public static RecordId New() => new(Guid.CreateVersion7());
}

/// <summary>Optional context. A Record never depends on the state of a referenced entity.</summary>
public sealed record RecordReferences(
    AssetId? AssetId = null,
    QuestId? QuestId = null,
    ObligationId? ObligationId = null,
    ObligationOccurrenceId? OccurrenceId = null);

/// <summary>
/// A historical account of an event. A Record has no mutators.
/// A correction is a new Record that holds the full corrected details.
/// </summary>
public sealed class Record : OwnedEntity<RecordId>
{
    private readonly List<Attachment> _attachments;

    private Record(
        RecordId id,
        UserId ownerId,
        string type,
        string title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement> details,
        RecordReferences references,
        RecordId? correctsRecordId,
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

    public RecordId? CorrectsRecordId { get; }

    public IReadOnlyList<Attachment> Attachments => _attachments;

    public DateTimeOffset RecordedAt { get; }

    public static Result<Record> Create(
        UserId ownerId,
        string? type,
        string? title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement>? details,
        RecordReferences? references,
        IEnumerable<Attachment>? attachments,
        DateTimeOffset now) =>
        Build(ownerId, type, title, occurredOn, details, references, null, attachments, now);

    /// <summary>The original Record stays unchanged. The correction holds the full corrected details.</summary>
    public static Result<Record> CreateCorrection(
        Record? original,
        string? type,
        string? title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement>? details,
        RecordReferences? references,
        IEnumerable<Attachment>? attachments,
        DateTimeOffset now)
    {
        if (original is null)
        {
            return Result<Record>.Failure(Guard.Rule("record.original_missing", "The original Record is required."));
        }

        return Build(original.OwnerId, type, title, occurredOn, details, references, original.Id, attachments, now);
    }

    private static Result<Record> Build(
        UserId ownerId,
        string? type,
        string? title,
        DateOnly occurredOn,
        IReadOnlyDictionary<string, JsonElement>? details,
        RecordReferences? references,
        RecordId? correctsRecordId,
        IEnumerable<Attachment>? attachments,
        DateTimeOffset now)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<Record>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (details is null)
        {
            return Result<Record>.Failure(Guard.Rule("record.details_missing", "Record details are required."));
        }

        if (references is null)
        {
            return Result<Record>.Failure(Guard.Rule("record.references_missing", "Record references are required."));
        }

        if (attachments is null)
        {
            return Result<Record>.Failure(Guard.Rule("record.attachments_missing", "Record attachments are required."));
        }

        if (!Guard.TryNotBlank(type, out var normalizedType))
        {
            return Result<Record>.Failure(Guard.Blank(nameof(type)));
        }

        if (!Guard.TryNotBlank(title, out var normalizedTitle))
        {
            return Result<Record>.Failure(Guard.Blank(nameof(title)));
        }

        var attachmentList = attachments.ToList();
        foreach (var attachment in attachmentList)
        {
            if (attachment is null)
            {
                return Result<Record>.Failure(Guard.Rule("attachment.missing", "An attachment is required."));
            }

            if (!Guard.SameOwner(ownerId, attachment.OwnerId))
            {
                return Result<Record>.Failure(Guard.OwnerMismatch("The attachment"));
            }
        }

        return Result<Record>.Success(new Record(
            RecordId.New(),
            ownerId,
            normalizedType,
            normalizedTitle,
            occurredOn,
            new ReadOnlyDictionary<string, JsonElement>(new Dictionary<string, JsonElement>(details)),
            references,
            correctsRecordId,
            attachmentList,
            now));
    }
}
