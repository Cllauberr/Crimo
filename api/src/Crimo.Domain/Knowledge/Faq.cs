namespace Crimo.Domain.Knowledge;

/// <summary>Pergunta frequente com a resposta que a IA pode dar. Inativa, ela não é usada (RN-001).</summary>
public class Faq
{
    public const int QuestionMaxLength = 300;
    public const int AnswerMaxLength = 2000;

    private Faq()
    {
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid BrokerId { get; private init; }

    public string Question { get; private set; } = string.Empty;

    public string Answer { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    public static Faq Create(Guid brokerId, string question, string answer, bool isActive, DateTimeOffset now)
    {
        var faq = new Faq { BrokerId = brokerId, CreatedAt = now };
        faq.Update(question, answer, isActive);
        return faq;
    }

    /// <summary>Devolve falso quando nada mudou.</summary>
    public bool Update(string question, string answer, bool isActive)
    {
        var before = (Question, Answer, IsActive);

        Question = question.Trim();
        Answer = answer.Trim();
        IsActive = isActive;

        return before != (Question, Answer, IsActive);
    }
}
