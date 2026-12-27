using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.UnitTests.Contacts;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("(88) 99999-0001")]
    [InlineData("88 99999 0001")]
    [InlineData("088999990001")]
    [InlineData("5588999990001")]
    [InlineData("+55 88 99999-0001")]
    [InlineData("  +5588999990001  ")]
    [InlineData("558899990001")] // como o WhatsApp mostra celulares antigos, sem o nono dígito
    [InlineData("8899990001")]
    [InlineData("\u202A+55\u00A088\u00A099999\u20110001\u202C")] // copiado de outro aplicativo
    public void Same_mobile_written_in_many_ways_is_one_number(string text)
    {
        Assert.True(PhoneNumber.TryParse(text, out var phone));
        Assert.Equal("+5588999990001", phone.Value);
    }

    [Theory]
    [InlineData("(88) 3691-0001", "+558836910001")]
    [InlineData("55 99999-0001", "+5555999990001")] // DDD 55, do Rio Grande do Sul
    [InlineData("55 3333-0001", "+555533330001")]
    [InlineData("+351 912 345 678", "+351912345678")]
    public void Landline_area_code_55_and_foreign_numbers_are_kept(string text, string expected)
    {
        Assert.True(PhoneNumber.TryParse(text, out var phone));
        Assert.Equal(expected, phone.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("+")]
    [InlineData("99999-0001")]
    [InlineData("88 1999-0001")]
    [InlineData("88 89999-0001")]
    [InlineData("00 99999-0001")]
    [InlineData("88 99999-00012")]
    [InlineData("+55 88 9999")]
    [InlineData("88 99999-0001 casa")]
    [InlineData("+44 (0)20 7946 0958")]
    [InlineData("٨٨٩٩٩٩٩٠٠٠١")]
    public void Incomplete_or_invalid_numbers_are_refused(string? text) =>
        Assert.False(PhoneNumber.TryParse(text, out _));
}
