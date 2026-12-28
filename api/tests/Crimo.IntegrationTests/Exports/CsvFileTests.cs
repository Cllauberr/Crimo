using Crimo.Api.Exports;
using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.IntegrationTests.Exports;

public class CsvFileTests
{
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1")]
    [InlineData("-1")]
    [InlineData("@SOMA(A1)")]
    [InlineData("\t=1+1")]
    [InlineData("\r=1+1")]
    [InlineData("\n=1+1")]
    [InlineData("\nOi")]
    [InlineData("  =1+1")]
    [InlineData("\u00A0=1+1")]
    [InlineData("＝1+1")]
    [InlineData("=HYPERLINK(\"http://exemplo.test\";\"Oi\")")]
    public void Text_never_becomes_a_formula(string value) =>
        Assert.Equal([$"'{value}"], Assert.Single(CsvReader.Parse(CsvFile.ToLine([value]))));

    [Theory]
    [InlineData("José; \"Zé\", da Conceição")]
    [InlineData("Primeira\r\nsegunda\nterceira")]
    [InlineData("1+1=2")]
    [InlineData("Emoji 🏠")]
    [InlineData("\"")]
    [InlineData("")]
    public void Other_text_stays_as_it_is(string value) =>
        Assert.Equal([value, "fim"], Assert.Single(CsvReader.Parse(CsvFile.ToLine([value, "fim"]))));

    [Theory]
    [InlineData("+5588999990001", "(88) 99999-0001")]
    [InlineData("+558836910001", "(88) 3691-0001")]
    [InlineData("+442079460000", "+442079460000")]
    [InlineData(null, null)]
    public void Phone_is_readable_and_can_be_imported_again(string? phone, string? expected)
    {
        var text = ExportTexts.OfPhone(phone);

        Assert.Equal(expected, text);
        Assert.Equal(phone, PhoneNumber.TryParse(text, out var parsed) ? parsed.Value : null);
    }
}
