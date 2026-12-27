using Crimo.Domain.Knowledge;
using Xunit;

namespace Crimo.UnitTests.Knowledge;

public class RegisteredAmountsTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private static readonly Property[] Properties =
    [
        Property.Create(
            Guid.NewGuid(),
            new PropertyDetails("Residencial Exemplo", "Casa", "Centro", 100_000m, true, "Condomínio de R$ 150,50."),
            Now),
    ];

    private static readonly Faq[] Faqs =
        [Faq.Create(Guid.NewGuid(), "Qual a entrada?", "A partir de 10%.", isActive: true, Now)];

    [Theory]
    [InlineData("Olá! Como posso ajudar?")]
    [InlineData("A casa custa R$ 100.000,00.")]
    [InlineData("A casa custa R$\u00A0100.000,00.")] // com o espaço especial do .NET
    [InlineData("Sai por 100 mil, ou 100.000 reais, ou R$100000")]
    [InlineData("Condomínio de R$ 150,50 e entrada de 10%")]
    [InlineData("Tem 2 quartos e 80 m². Te chamo no dia 11 de março de 2027, às 9h.")]
    public void Registered_amounts_and_plain_numbers_pass(string text) =>
        Assert.True(RegisteredAmounts.CoverAllIn(text, Properties, Faqs));

    [Theory]
    [InlineData("Faço por R$ 90.000,00")]
    [InlineData("Faço por 90 mil")]
    [InlineData("Faço por 90k")]
    [InlineData("Custa 100.000,01")]
    [InlineData("Custa 85000")]
    [InlineData("Custa 1,5 milhão")]
    [InlineData("Custa R$ 100")]
    [InlineData("Custa noventa mil")]
    [InlineData("Dou 5% de desconto")]
    [InlineData("Dou dez por cento de desconto")]
    [InlineData("São 10 reais")] // 10% não é R$ 10
    [InlineData("R$ 99999999999999999999999999999999999999")]
    public void Any_other_amount_is_refused(string text) =>
        Assert.False(RegisteredAmounts.CoverAllIn(text, Properties, Faqs));
}
