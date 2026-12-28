namespace Crimo.Domain;

/// <summary>Datas no fuso do corretor (RNF-016): perto da meia-noite, o dia em UTC já é outro.</summary>
public static class BrokerCalendar
{
    private static readonly TimeOnly StartOfWork = new(9, 0);

    /// <summary>Horário em que o sistema pode começar uma conversa (RN-019). Hipótese, até a Q-23.</summary>
    private static readonly TimeOnly SendingStart = new(8, 0);
    private static readonly TimeOnly SendingEnd = new(20, 0);

    private static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");

    public static DateOnly DayOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(LocalTimeOf(moment));

    public static DateTime LocalTimeOf(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Fortaleza).DateTime;

    public static DateTimeOffset TomorrowMorning(DateTimeOffset now) => MorningOf(DayOf(now).AddDays(1));

    public static DateTimeOffset MorningOf(DateOnly day) => ToUtc(day, StartOfWork);

    /// <summary>O próprio instante, se já estiver no horário permitido, ou a próxima abertura.</summary>
    public static DateTimeOffset NextSendingTime(DateTimeOffset now)
    {
        var time = TimeOnly.FromDateTime(LocalTimeOf(now));
        var today = DayOf(now);

        return time < SendingStart ? ToUtc(today, SendingStart)
            : time >= SendingEnd ? ToUtc(today.AddDays(1), SendingStart)
            : now;
    }

    /// <summary>O instante em que o dia de hoje acaba.</summary>
    public static DateTimeOffset EndOfToday(DateTimeOffset now) => ToUtc(DayOf(now).AddDays(1), TimeOnly.MinValue);

    private static DateTimeOffset ToUtc(DateOnly day, TimeOnly time) =>
        new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time), Fortaleza));
}
