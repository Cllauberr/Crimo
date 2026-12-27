using Crimo.Domain.Audit;

namespace Crimo.Domain.Contacts;

/// <summary>O que precisa ser feito com o cliente, e quando.</summary>
public class NextAction
{
    public const int NoteMaxLength = 500;
    public const string DefaultNote = "Acompanhar";
    public const string ImportedNote = "Cliente antigo: ver se vale retomar";

    /// <summary>Uma lista grande não pode encher a lista do dia seguinte. Hipótese.</summary>
    public const int ImportedPerDay = 10;

    /// <summary>Limite contra erro de digitação no ano.</summary>
    private const int MaxYearsAhead = 5;

    private NextAction()
    {
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ContactId { get; private init; }

    public NextActionType Type { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public string? Note { get; private set; }

    public NextActionStatus Status { get; private set; } = NextActionStatus.Pending;

    public AuditActor CreatedBy { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public static NextAction Create(
        Guid contactId, NextActionType type, DateTimeOffset dueAt, string? note, AuditActor createdBy, DateTimeOffset now) => new()
        {
            ContactId = contactId,
            Type = type,
            DueAt = dueAt.ToUniversalTime(),
            Note = Clean(note),
            CreatedBy = createdBy,
            CreatedAt = now,
        };

    /// <summary>Garante RN-002 sem pedir digitação.</summary>
    public static NextAction CreateDefault(Guid contactId, DateTimeOffset now) =>
        Create(contactId, NextActionType.BrokerTask, BrokerCalendar.TomorrowMorning(now), DefaultNote, AuditActor.System, now);

    /// <summary>Garante RN-002 para uma lista importada, espalhando as tarefas pelos dias seguintes.</summary>
    /// <param name="position">Posição do cliente na lista, a partir de zero.</param>
    public static NextAction CreateImported(Guid contactId, int position, DateTimeOffset now)
    {
        var day = BrokerCalendar.DayOf(now).AddDays(1 + (position / ImportedPerDay));
        return Create(
            contactId, NextActionType.BrokerTask, BrokerCalendar.MorningOf(day), ImportedNote, AuditActor.System, now);
    }

    /// <summary>Hoje ainda vale, mesmo que a hora já tenha passado.</summary>
    public static bool IsValidDueDate(DateTimeOffset dueAt, DateTimeOffset now)
    {
        var today = BrokerCalendar.DayOf(now);
        return dueAt < now.AddYears(MaxYearsAhead) && BrokerCalendar.DayOf(dueAt) >= today;
    }

    /// <summary>Troca só o que foi informado; observação vazia apaga a atual. Devolve falso quando nada mudou.</summary>
    public bool Update(DateTimeOffset? dueAt, string? note, NextActionStatus? status)
    {
        var before = (DueAt, Note, Status);

        DueAt = dueAt?.ToUniversalTime() ?? DueAt;
        Note = note is null ? Note : Clean(note);
        Status = status ?? Status;

        return before != (DueAt, Note, Status);
    }

    /// <summary>O sistema não pôde retomar a conversa, e o corretor assume. O motivo vem antes da observação dele.</summary>
    public void BecomeBrokerTask(string reason)
    {
        Type = NextActionType.BrokerTask;
        Note = TextLimit.Cut(Note is null ? reason : $"{reason} {Note}", NoteMaxLength);
    }

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
