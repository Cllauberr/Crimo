using System.Diagnostics;
using Crimo.Domain.Conversations;
using Xunit;

namespace Crimo.UnitTests.Conversations;

/// <summary>Os documentos são inventados, e os cartões são números públicos de teste.</summary>
public class SensitiveNumbersTests
{
    [Theory]
    [InlineData("111.444.777-35", "[documento]")]
    [InlineData("meu cpf é 11144477735, pode ver", "meu cpf é [documento], pode ver")]
    [InlineData("cpf11144477735", "cpf[documento]")]
    [InlineData("anota: 111 444 777 35 blz", "anota: [documento] blz")]
    [InlineData("111.444.777/35", "[documento]")]
    [InlineData("111444777-35", "[documento]")]
    [InlineData("111\u00A0444\u00A0777\u00A035", "[documento]")]
    [InlineData("111.444.777–35", "[documento]")]
    [InlineData("\u200B111.444.777-\u200B35", "\u200B[documento]")]
    [InlineData("quero 2 quartos, 111.444.777-35 3 vagas", "quero 2 quartos, [documento] 3 vagas")]
    [InlineData("111.444.777-35 e 529.982.247-25", "[documento] e [documento]")]
    [InlineData("11.222.333/0001-81", "[documento]")]
    [InlineData("11222333000181", "[documento]")]
    [InlineData("cnpj 11 222 333 0001 81", "cnpj [documento]")]
    [InlineData("12.ABC.345/01DE-35", "[documento]")]
    [InlineData("12abc34501de35", "[documento]")]
    public void Documents_are_hidden(string text, string expected) => Assert.Equal(expected, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("123.456.789-00", "[documento]")]
    [InlineData("123 456 789 00", "[documento]")]
    [InlineData("123456789-00", "[documento]")]
    [InlineData("meu cpf é 12345678900", "meu cpf é [documento]")]
    [InlineData("meu cpf é 123.456.789-0", "meu cpf é [documento]")]
    [InlineData("meu cpf é 1234567890 e tenho 3 filhos", "meu cpf é [documento] e tenho 3 filhos")]
    [InlineData("cpf 12 345 678 900", "cpf [documento]")]
    [InlineData("12345678900 é meu CPF", "[documento] é meu CPF")]
    [InlineData("cpf e renda: 12345678900 e 3500", "cpf e renda: [documento] e 3500")]
    [InlineData("11.222.333/0001-99", "[documento]")]
    [InlineData("rg 2003009012", "rg [documento]")]
    [InlineData("RG: 12.345.678-X", "RG: [documento]")]
    [InlineData("12.345.678-9", "[documento]")]
    [InlineData("cpf 123.456.789,00", "cpf [documento],00")]
    [InlineData("cpf 123.456.78900", "cpf [documento]")]
    [InlineData("cpf e cartão: 12345678900", "cpf e cartão: [documento]")]
    [InlineData("o cpf que mandei no zap: 12345678900", "o cpf que mandei no zap: [documento]")]
    public void Mistyped_or_other_documents_are_hidden(string text, string expected) =>
        Assert.Equal(expected, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("4111 1111 1111 1111", "[cartão]")]
    [InlineData("4111111111111111", "[cartão]")]
    [InlineData("5555-5555-5555-4444", "[cartão]")]
    [InlineData("3782 822463 10005", "[cartão]")]
    [InlineData("2026 4111 1111 1111 1111 validade 12/28", "2026 [cartão] validade 12/28")]
    [InlineData("4111 1111 1111 1111 123", "[cartão] 123")]
    [InlineData("cartão 4111111111111112", "cartão [cartão]")]
    [InlineData("cartão 4111 1111 1111 1112", "cartão [cartão]")]
    public void Cards_are_hidden(string text, string expected) => Assert.Equal(expected, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("conta 12345-6", "conta [conta]")]
    [InlineData("minha conta do Bradesco é 0012345", "minha conta do Bradesco é [conta]")]
    [InlineData("ag 1234 c/c 12.345-6", "ag 1234 c/c [conta]")]
    [InlineData("agência 1234-5, conta 98765-x", "agência [conta], conta [conta]")]
    [InlineData("conta 12345-6 3 quartos", "conta [conta] 3 quartos")]
    [InlineData("poupança 013 00012345-6", "poupança 013 [conta]")]
    [InlineData("12345-6 é minha conta", "[conta] é minha conta")]
    [InlineData("conta 88912345678", "conta [conta]")]
    [InlineData("bradesco 1234-5 / 98765-4", "bradesco [conta] / [conta]")]
    [InlineData("conta onde recebo: 12345-6", "conta onde recebo: [conta]")]
    [InlineData("o salário caiu na conta 98765-4", "o salário caiu na conta [conta]")]
    [InlineData("o saldo da conta 12345-6 é 40 mil", "o saldo da conta [conta] é 40 mil")]
    [InlineData("tenho na conta 12345-6 uns 40 mil", "tenho na conta [conta] uns 40 mil")]
    [InlineData("juntei na minha conta 12345-6", "juntei na minha conta [conta]")]
    [InlineData("saldo da conta 0012345678", "saldo da conta [conta]")]
    [InlineData("saldo da conta 0012345", "saldo da conta [conta]")]
    [InlineData("saldo da conta 12345-67", "saldo da conta [conta]")]
    [InlineData("dados bancários no whats: 0012345", "dados bancários no whats: [conta]")]
    [InlineData("tenho guardado na poupança 12345678-9", "tenho guardado na poupança [conta]")]
    [InlineData("conta salário 123456", "conta salário [conta]")]
    [InlineData("a conta que mandei no whats é 12345-6", "a conta que mandei no whats é [conta]")]
    [InlineData("conta do cartão 12345-6", "conta do cartão [conta]")]
    [InlineData("meus dados bancários: 1234567", "meus dados bancários: [conta]")]
    public void Accounts_are_hidden(string text, string expected) => Assert.Equal(expected, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("a casa é R$ 350.000,00 ou 350 mil?")]
    [InlineData("R$ 1.350.000,00, R$1350000 ou 1.350.000")]
    [InlineData("tenho na conta 45.500 e na poupança 50000")]
    [InlineData("tenho R$ 45550 na conta, e na conta dela 45550,90")]
    [InlineData("na conta tem 45550 reais")]
    [InlineData("tenho na conta 45550 e o saldo da conta dela é 1250")]
    [InlineData("saldo da conta 45550")]
    [InlineData("caiu na conta salário 45550")]
    [InlineData("conta em dia, me liga, posso dar 45550")]
    [InlineData("por conta própria faturo 12350 por mês")]
    [InlineData("por conta disso ficou em 187350")]
    [InlineData("fazendo as contas dá 187350")]
    [InlineData("a caixa aprova 45550?")]
    [InlineData("ganho 2500 2600 2700 2800")]
    [InlineData("trabalho por conta propria, tiro uns 3 mil, às vezes 3527")]
    [InlineData("pago a conta de luz, 250, e a de água, 1250")]
    [InlineData("cpf limpo, renda de 12750 e entrada de 45550")]
    [InlineData("250.000 300.000 350.000 400.000")]
    [InlineData("nasci em 10/12/1990, cpf em dia desde 10/12/2010")]
    [InlineData("documento sai 2027-03-11 às 14:30")]
    [InlineData("a conta vem no cep 63700-000")]
    [InlineData("documento do terreno de 12550 m²")]
    [InlineData("são 2 quartos, 80 m2, lote 10x20, de 2020 a 2026")]
    [InlineData("vou te mandar meu cpf e os dados da minha conta pra adiantar")]
    [InlineData("sem o cartão, limite de 5000")]
    [InlineData("")]
    public void The_rest_of_the_conversation_stays_the_same(string text) => Assert.Equal(text, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("me liga 88999990001")]
    [InlineData("(88) 99999-0001 ou 88 99999-0001")]
    [InlineData("+55 88 99999-0001 e 5588999990001")]
    [InlineData("o cpf mando depois, meu zap é 88999990001")]
    [InlineData("99999-0001 é da conta de quem?")]
    public void Phones_stay_the_same(string text) => Assert.Equal(text, SensitiveNumbers.Mask(text));

    [Theory]
    [InlineData("12345-6", "minha conta é", "[conta]")]
    [InlineData("98765-4", "o salário caiu na conta", "[conta]")]
    [InlineData("12345-6", "minha conta é\nte chamo no whats", "[conta]")]
    [InlineData("45550", "o salário caiu na conta", "45550")]
    [InlineData("12345678900", "vou mandar o cpf\nAguarde o corretor.", "[documento]")]
    [InlineData("45500", "não envie dados de conta por aqui", "45500")]
    [InlineData("88999990001", "não envie dados de conta por aqui", "88999990001")]
    [InlineData("minha renda é 45550", "não envie dados de conta por aqui", "minha renda é 45550")]
    public void A_number_sent_alone_belongs_to_what_was_said_before(string text, string earlierText, string expected) =>
        Assert.Equal(expected, SensitiveNumbers.Mask(text, earlierText));

    [Theory]
    [InlineData("1")]
    [InlineData("1.")]
    [InlineData("1 ")]
    [InlineData("123 ")]
    [InlineData("1234 ")]
    [InlineData("123.456.789-0")]
    [InlineData("a1")]
    [InlineData("conta ")]
    [InlineData("conta 12345-6 ")]
    [InlineData("cpf 1 - . ")]
    public void A_huge_message_does_not_hold_the_queue(string piece)
    {
        var text = string.Concat(Enumerable.Repeat(piece, 200_000 / piece.Length));
        var start = Stopwatch.GetTimestamp();

        SensitiveNumbers.Mask(text, text);

        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }
}
