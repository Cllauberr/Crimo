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
            new PropertyDetails("Residencial Exemplo", "Casa", "Centro", 100_000m, true, "Condomínio de R$ 150,50. 80 m²."),
            Now),
        Property.Create(Guid.NewGuid(), new PropertyDetails("Loteamento 2000", "Lote", "Cohab 2", 40_000m, true, null), Now),
        Property.Create(Guid.NewGuid(), new PropertyDetails("Vila Trinta", "Casa", "Centro", 40_000m, true, null), Now),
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
    [InlineData("Pode ser dia 5, 12/03 ou 13/03/2027, às 14:30?")]
    [InlineData("1. Qual região?\n2. Quer 2 ou 3 quartos?")]
    [InlineData("Você pretende comprar em até 6 meses?")]
    [InlineData("O Loteamento 2000 sai por R$ 40.000,00.")]
    [InlineData("Lote no bairro Cohab 2, por R$ 40.000,00, em 1 mês")]
    [InlineData("Temos 1 casa no Centro, por R$ 100.000,00")]
    [InlineData("Temos 1 lote na Cohab 2 e 1 casa na Vila Trinta")]
    [InlineData("O valor real é R$ 100.000,00")]
    [InlineData("Sai por 100 000 ou 100,000.00")]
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
    [InlineData("Faço por 90 000.")]
    [InlineData("Custa 1,5 mi.")]
    [InlineData("Custa 90,000.00")]
    [InlineData("Sai por $ 90")]
    [InlineData("O aluguel fica 2000 por mês.")]
    [InlineData("A parcela fica em 800 por mês.")]
    [InlineData("Faço por 90.")]
    [InlineData("Faço por 90 na casa")]
    [InlineData("A parcela fica 800 mês")]
    [InlineData("Sai 850 metro")]
    [InlineData("Custa 30/70")]
    [InlineData("Faço por 80.")] // 80 m² não é R$ 80
    [InlineData("Custa 100 mil e 500.")]
    [InlineData("Custa noventa e cinco.")]
    [InlineData("Custa duzentos.")]
    [InlineData("São R$ 90 dias")]
    [InlineData("R$ 99999999999999999999999999999999999999")]
    public void Any_other_amount_is_refused(string text) =>
        Assert.False(RegisteredAmounts.CoverAllIn(text, Properties, Faqs));
}
