using System.Globalization;
using System.Text;
using Crimo.Domain.Audit;

namespace Crimo.Domain.Contacts;

/// <summary>Cliente do corretor.</summary>
public class Contact
{
    public const int NameMaxLength = 200;
    public const int SourceMaxLength = 100;
    public const int LostReasonMaxLength = 200;
    public const string DefaultSource = "Cadastro manual";
    public const string ImportSource = "Importação";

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

    /// <summary>O registro mais recente. O histórico fica em <see cref="ConsentRecord"/>.</summary>
    public ConsentStatus Consent { get; private set; } = ConsentStatus.Unknown;

    public DateTimeOffset? ConsentRecordedAt { get; private set; }

    /// <summary>Cliente ativo sempre tem uma próxima ação (RN-002). Quem recusou mensagens fica de fora.</summary>
    public bool IsActive => Stage is not (Stage.Won or Stage.Lost) && Consent != ConsentStatus.Revoked;

    /// <summary>Preenchido só enquanto o cliente está em <see cref="Stage.Lost"/>.</summary>
    public string? LostReason { get; private set; }

    /// <summary>Código da pessoa no WhatsApp, que chega mesmo quando ela não mostra o número (ADR-0008).</summary>
    public string? WhatsAppUserId { get; private set; }

    public DateTimeOffset? LastMessageAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>Veio da lista de clientes antigos do corretor (RF-020). A conversa com ele ficou fora do sistema.</summary>
    public bool IsImported { get; private init; }

    /// <summary>Preenchido quando os dados foram excluídos (RF-023). Daí em diante, nenhuma consulta encontra o cliente.</summary>
    public DateTimeOffset? ErasedAt { get; private set; }

    public static Contact Create(
        Guid brokerId, string? name, PhoneNumber? phone, string? source, DateTimeOffset now, bool isImported = false)
    {
        var contact = new Contact
        {
            BrokerId = brokerId,
            CreatedAt = now,
            Phone = phone?.Value,
            IsImported = isImported,
        };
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

    /// <summary>Completa o que falta no cadastro. O nome e o telefone que o corretor já tem não mudam.</summary>
    public void IdentifyOnWhatsApp(string? userId, PhoneNumber? phone, string? profileName)
    {
        WhatsAppUserId = userId ?? WhatsAppUserId;
        Phone ??= phone?.Value;

        if (Name is null)
        {
            Rename(CleanProfileName(profileName));
        }
    }

    /// <summary>Uma mensagem que chega atrasada não faz a data voltar.</summary>
    public void RegisterMessage(DateTimeOffset sentAt)
    {
        if (LastMessageAt is null || sentAt > LastMessageAt)
        {
            LastMessageAt = sentAt;
        }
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

    /// <summary>Repetir a mesma resposta também gera registro: a data e a origem podem ser outras.</summary>
    public ConsentRecord RegisterConsent(ConsentStatus status, string origin, DateTimeOffset now)
    {
        if (status == ConsentStatus.Unknown)
        {
            throw new ArgumentException("Registre um aceite ou uma recusa.", nameof(status));
        }

        Consent = status;
        ConsentRecordedAt = now;
        return new ConsentRecord { ContactId = Id, Status = status, Origin = origin.Trim(), RecordedAt = now };
    }

    /// <summary>
    /// Some tudo o que identifica a pessoa. A resposta sobre receber mensagens fica, sem dizer de quem é: a recusa
    /// dela ainda ajuda a parar um lote.
    /// </summary>
    public void Erase(DateTimeOffset now)
    {
        Rename(null);
        Phone = null;
        WhatsAppUserId = null;
        Source = string.Empty;
        LostReason = null;
        LastMessageAt = null;
        ErasedAt = now;
    }

    /// <summary>A pessoa escreve o que quiser no perfil: some o que o cadastro manual também recusa.</summary>
    private static string? CleanProfileName(string? name)
    {
        var allowed = (name ?? string.Empty).EnumerateRunes().Where(rune =>
            Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.OtherNotAssigned));
        var text = TextLimit.Cut(string.Concat(allowed).Trim(), NameMaxLength).TrimEnd();

        return text.Length == 0 ? null : text;
    }

    private void Rename(string? name)
    {
        Name = name?.Trim();
        SearchName = Name is null ? null : SearchText.From(Name);
    }
}
