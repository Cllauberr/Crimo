using System.Globalization;
using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.UnitTests.Contacts;

public class DateMentionTests
{
    private static readonly DateOnly Date = new(2027, 3, 11);
    private static readonly DateOnly Today = new(2027, 1, 11);

    [Theory]
    [InlineData("Posso te chamar no dia 11 de março?")]
    [InlineData("Dia 11 de MARÇO de 2027, pode ser?")]
    [InlineData("Combinado: 11/03.")]
    [InlineData("Combinado: 11/3/27")]
    [InlineData("11 de março de 27")]
    [InlineData("11 de março, 10h")]
    [InlineData("11 de março, 10:30")]
    [InlineData("11 de março, 10 horas")]
    [InlineData("O financiamento vai até 30 anos. Te chamo em 11 de março")]
    [InlineData("11/03/2027, às 9h")]
    [InlineData("Prefere 10 de março ou 11 de março?")]
    public void Finds_the_date(string text) => Assert.True(DateMention.IsIn(text, Date, Today));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Daqui a 2 meses")]
    [InlineData("12 de março")]
    [InlineData("11 de abril")]
    [InlineData("11 de março de 2028")]
    [InlineData("11/03/2026")]
    [InlineData("11 de março de 28")]
    [InlineData("11 de março, 2028")]
    [InlineData("11 de março/28")]
    [InlineData("11/03-28")]
    [InlineData("11 de março (2028)")]
    [InlineData("Em 2028, no dia 11 de março")]
    [InlineData("11 de março de dois mil e vinte e oito")]
    [InlineData("11 de março, daqui a dois anos")]
    [InlineData("111/03")]
    [InlineData("11/031")]
    [InlineData("Apartamento 11 de frente")]
    public void Ignores_what_is_not_the_date(string? text) => Assert.False(DateMention.IsIn(text, Date, Today));

    [Fact]
    public void First_day_may_be_ordinal() => Assert.True(DateMention.IsIn("1º de março", new DateOnly(2027, 3, 1), Today));

    [Theory]
    [InlineData("2027-01-10", "2027-01-11", true)]
    [InlineData("2027-01-11", "2027-01-11", false)]
    [InlineData("2027-01-11", "2028-01-11", true)]
    [InlineData("2027-01-10", "2028-01-11", false)]
    [InlineData("2026-12-27", "2027-01-11", true)]
    [InlineData("2026-12-27", "2029-01-11", false)]
    public void Without_the_year_only_the_next_occurrence_counts(string today, string date, bool expected) =>
        Assert.Equal(expected, DateMention.IsIn(
            "Posso te chamar em 11/01?",
            DateOnly.Parse(date, CultureInfo.InvariantCulture),
            DateOnly.Parse(today, CultureInfo.InvariantCulture)));

    [Fact]
    public void Next_year_in_words_must_match()
    {
        const string text = "Te chamo em 11 de março do ano que vem";

        Assert.False(DateMention.IsIn(text, Date, Today));
        Assert.True(DateMention.IsIn(text, Date, new DateOnly(2026, 12, 27)));
    }
}
