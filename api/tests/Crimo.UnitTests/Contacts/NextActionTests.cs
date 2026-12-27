using Crimo.Domain;
using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.UnitTests.Contacts;

public class NextActionTests
{
    [Theory]
    [InlineData("2027-03-10T23:59:00-03:00", "2027-03-11T09:00:00-03:00")]
    [InlineData("2027-03-11T00:01:00-03:00", "2027-03-12T09:00:00-03:00")]
    [InlineData("2027-03-11T02:59:00Z", "2027-03-11T09:00:00-03:00")] // em UTC já é dia 11; em Fortaleza, ainda dia 10
    public void Default_action_is_for_the_next_day_in_Fortaleza(string now, string expected)
    {
        var action = NextAction.CreateDefault(Guid.NewGuid(), DateTimeOffset.Parse(now));

        Assert.Equal(DateTimeOffset.Parse(expected), action.DueAt);
        Assert.Equal(TimeSpan.Zero, action.DueAt.Offset);
    }

    [Theory]
    [InlineData("2027-03-10T00:00:00-03:00")]
    [InlineData("2027-03-10T23:59:59-03:00")]
    public void Today_ends_at_midnight_in_Fortaleza(string now) =>
        Assert.Equal(DateTimeOffset.Parse("2027-03-11T03:00:00Z"), BrokerCalendar.EndOfToday(DateTimeOffset.Parse(now)));

    [Theory]
    [InlineData("2027-03-10T00:00:00-03:00", true)] // hoje, mesmo com a hora passada
    [InlineData("2027-03-09T23:59:00-03:00", false)]
    [InlineData("2032-03-10T09:00:00-03:00", true)]
    [InlineData("2032-03-11T09:00:00-03:00", false)]
    [InlineData("0001-01-01T00:00:00Z", false)]
    [InlineData("9999-12-31T23:59:59Z", false)]
    public void Due_date_goes_from_today_to_five_years(string dueAt, bool isValid) =>
        Assert.Equal(isValid, NextAction.IsValidDueDate(
            DateTimeOffset.Parse(dueAt), DateTimeOffset.Parse("2027-03-10T22:30:00-03:00")));
}
