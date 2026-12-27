using Crimo.Domain.Audit;

namespace Crimo.Domain.Contacts;

/// <summary>Cliente do corretor.</summary>
public class Contact
{
    public const int NameMaxLength = 200;
    public const int SourceMaxLength = 100;
    public const int LostReasonMaxLength = 200;
    public const string DefaultSource = "Cadastro manual";

    private Contact()
    {
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid BrokerId { get; private init; }

    /// <summary>Vazio quando a pessoa escreveu pelo WhatsApp e ainda não disse o nome.</summary>
    public string? Name { get; private set; }

    public string? SearchName { get; private set; }

    /// <summary>Vazio quando a pessoa escreveu pelo WhatsApp sem mostrar o número (ADR-0008).</summary>
    public string? Phone { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public Stage Stage { get; private set; } = Stage.New;

    /// <summary>Cliente ativo sempre tem uma próxima ação (RN-002).</summary>
    public bool IsActive => Stage is not (Stage.Won or Stage.Lost);

    /// <summary>Preenchido só enquanto o cliente está em <see cref="Stage.Lost"/>.</summary>
    public string? LostReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    public static Contact Create(Guid brokerId, string? name, PhoneNumber? phone, string? source, DateTimeOffset now)
    {
        var contact = new Contact { BrokerId = brokerId, CreatedAt = now, Phone = phone?.Value };
        contact.Rename(name);
        contact.Source = string.IsNullOrWhiteSpace(source) ? DefaultSource : source.Trim();
        return contact;
    }

    /// <summary>Troca só o que foi informado. Devolve falso quando nada mudou.</summary>
    public bool Update(string? name, PhoneNumber? phone, string? source)
    {
        var before = (Name, Phone, Source);

        if (name is not null)
        {
            Rename(name);
        }

        Phone = phone?.Value ?? Phone;
        Source = source?.Trim() ?? Source;

        return before != (Name, Phone, Source);
    }

    /// <summary>Devolve a passagem para o histórico, ou nada quando a etapa é a mesma.</summary>
    public StageChange? MoveTo(Stage stage, string? lostReason, AuditActor changedBy, DateTimeOffset now)
    {
        if (stage == Stage.Lost && string.IsNullOrWhiteSpace(lostReason))
        {
            throw new ArgumentException("Cliente perdido precisa de motivo.", nameof(lostReason));
        }

        LostReason = stage == Stage.Lost ? lostReason!.Trim() : null;

        if (stage == Stage)
        {
            return null;
        }

        var change = new StageChange
        {
            ContactId = Id,
            FromStage = Stage,
            ToStage = stage,
            ChangedBy = changedBy,
            ChangedAt = now,
        };
        Stage = stage;
        return change;
    }

    private void Rename(string? name)
    {
        Name = name?.Trim();
        SearchName = Name is null ? null : SearchText.From(Name);
    }
}
