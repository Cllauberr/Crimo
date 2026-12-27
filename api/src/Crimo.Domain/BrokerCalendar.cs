namespace Crimo.Domain;

/// <summary>Datas no fuso do corretor (RNF-016): perto da meia-noite, o dia em UTC já é outro.</summary>
public static class BrokerCalendar
{
    private static readonly TimeOnly StartOfWork = new(9, 0);

    private static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");

    public static DateOnly DayOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Fortaleza).DateTime);

    public static DateTimeOffset TomorrowMorning(DateTimeOffset now) => MorningOf(DayOf(now).AddDays(1));

    public static DateTimeOffset MorningOf(DateOnly day) => ToUtc(day, StartOfWork);

    /// <summary>O instante em que o dia de hoje acaba.</summary>
    public static DateTimeOffset EndOfToday(DateTimeOffset now) => ToUtc(DayOf(now).AddDays(1), TimeOnly.MinValue);

    private static DateTimeOffset ToUtc(DateOnly day, TimeOnly time) =>
        new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time), Fortaleza));
}
