using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.UnitTests.Contacts;

public class DateMentionTests
{
    private static readonly DateOnly Date = new(2027, 3, 11);

    [Theory]
    [InlineData("Posso te chamar no dia 11 de março?")]
    [InlineData("Dia 11 de MARÇO de 2027, pode ser?")]
    [InlineData("Combinado: 11/03.")]
    [InlineData("Combinado: 11/3/27")]
    [InlineData("11/03/2027, às 9h")]
    [InlineData("Prefere 10 de março ou 11 de março?")]
    public void Finds_the_date(string text) => Assert.True(DateMention.IsIn(text, Date));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Daqui a 2 meses")]
    [InlineData("12 de março")]
    [InlineData("11 de abril")]
    [InlineData("11 de março de 2028")]
    [InlineData("11/03/2026")]
    [InlineData("111/03")]
    [InlineData("11/031")]
    [InlineData("Apartamento 11 de frente")]
    public void Ignores_what_is_not_the_date(string? text) => Assert.False(DateMention.IsIn(text, Date));

    [Fact]
    public void First_day_may_be_ordinal() => Assert.True(DateMention.IsIn("1º de março", new DateOnly(2027, 3, 1)));
}
