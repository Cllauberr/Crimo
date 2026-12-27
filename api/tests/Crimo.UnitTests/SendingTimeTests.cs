using Crimo.Domain;
using Xunit;

namespace Crimo.UnitTests;

public class SendingTimeTests
{
    [Theory]
    [InlineData("2027-03-11T07:59:00-03:00", "2027-03-11T08:00:00-03:00")]
    [InlineData("2027-03-11T08:00:00-03:00", "2027-03-11T08:00:00-03:00")]
    [InlineData("2027-03-11T19:59:00-03:00", "2027-03-11T19:59:00-03:00")]
    [InlineData("2027-03-11T20:00:00-03:00", "2027-03-12T08:00:00-03:00")]
    [InlineData("2027-03-11T23:30:00-03:00", "2027-03-12T08:00:00-03:00")]
    public void System_only_starts_conversations_during_the_day(string now, string expected) =>
        Assert.Equal(DateTimeOffset.Parse(expected), BrokerCalendar.NextSendingTime(DateTimeOffset.Parse(now)));
}
