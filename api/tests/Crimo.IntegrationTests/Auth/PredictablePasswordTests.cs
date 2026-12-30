using System.Diagnostics;
using Crimo.Api.Auth;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class PredictablePasswordTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Repetition = "repete os mesmos caracteres";
    private const string Sequence = "sequência";
    private const string Common = "palavras muito usadas";
    private const string Personal = "no seu nome, no seu e-mail";
    private const string NoLetters = "não tem letras";

    [Theory]
    [InlineData(NoLetters, "123456789012")]
    [InlineData(NoLetters, "15/03/1985 15/03")]
    [InlineData(NoLetters, "(88) 99999-0004")]
    [InlineData(NoLetters, "!@#$%¨&*()_+")]
    [InlineData(Repetition, "aaaaaaaaaaaa")]
    [InlineData(Repetition, "abababababab")]
    [InlineData(Repetition, "abcabcabcabc12")]
    [InlineData(Repetition, "queijo queijo")]
    [InlineData(Repetition, "Queijo2030queijo2030!")]
    [InlineData(Repetition, "senhasenha12")]
    [InlineData(Sequence, "qwertyuiop12")]
    [InlineData(Sequence, "poiuytrewq12")]
    [InlineData(Sequence, "asdfghjklç123")]
    [InlineData(Sequence, "1q2w3e4r5t6y")]
    [InlineData(Sequence, "1qaz2wsx3edc")]
    [InlineData(Sequence, "abcdefghijkl")]
    [InlineData(Sequence, "q w e r t y 1 2 3 4")]
    [InlineData(Common, "senha12345678")]
    [InlineData(Common, "S3nh@2030!!!!!")]
    [InlineData(Common, "s-e-n-h-a-1-2-3-4")]
    [InlineData(Common, "F1am3ng0 2030")]
    [InlineData(Common, "Password2030!")]
    [InlineData(Common, "minha senha nova")]
    [InlineData(Common, "eu amo você, meu amor")]
    [InlineData(Personal, "rosalinda.teixeira@casaverde.test")]
    [InlineData(Personal, "Rosalinda2030!")]
    [InlineData(Personal, "r0s4l1nd4 teixeira")]
    [InlineData(Personal, "senha da Rosalinda 2030")]
    [InlineData(Personal, "teixeira casaverde")]
    [InlineData(Personal, "crimo do corretor 2030")]
    public async Task Predictable_password_is_refused_with_the_reason(string reason, string password)
    {
        var error = Assert.Single((await ValidateAsync(password)).Errors);

        Assert.Contains(reason, error.Description);
        Assert.Contains("Use uma frase", error.Description);
        Assert.DoesNotContain(password, error.Description);
    }

    [Theory]
    [InlineData("girafa toca violino")]
    [InlineData("guarda-chuva roxo na padaria")]
    [InlineData("a senha do cofre está no aquário")]
    [InlineData("Rosalinda planta tomates na varanda")]
    [InlineData("meu cachorro detesta trovão")]
    [InlineData("certo outrem poente superstição")]
    [InlineData("o rato roeu a roupa do rei")]
    [InlineData("kV7#pzR2!mXw9")]
    [InlineData("7$9k!2#4x@8&")]
    [InlineData("Yw1ya`o[7F6.")]
    [InlineData("жираф играет на скрипке")]
    public async Task Hard_to_guess_password_is_accepted(string password)
    {
        Assert.True((await ValidateAsync(password)).Succeeded);
    }

    /// <summary>Com um e-mail curto, sobrariam letras do domínio que não contam como nome.</summary>
    [Fact]
    public async Task Whole_email_is_refused_even_when_its_parts_are_short()
    {
        var broker = new Broker { Name = "Jo", Email = "jp@ab.imb.example.org" };

        Assert.False((await ValidateAsync("jp@ab.imb.example.org", broker)).Succeeded);
    }

    [Theory]
    [InlineData("\uD83D girafa toca violino \uDC0E", true)]
    [InlineData("\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D\uD83D", false)]
    [InlineData("🐎🔋📎🧷🌵🎈🐎🔋", false)]
    [InlineData("girafa 🐎 toca 🎈 violino", true)]
    [InlineData("\u0301\u0301\u0301\u0301\u0301\u0301\u0301\u0301\u0301\u0301\u0301\u0301", false)]
    public async Task Unusual_characters_do_not_fail(string password, bool isAccepted)
    {
        Assert.Equal(isAccepted, (await ValidateAsync(password)).Succeeded);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("senha")]
    [InlineData("1a2b3c")]
    [InlineData("girafa toca violino ")]
    public async Task Long_text_is_checked_quickly(string piece)
    {
        var password = string.Concat(Enumerable.Repeat(piece, 20_000));
        var elapsed = Stopwatch.StartNew();

        await ValidateAsync(password);

        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), $"Levou {elapsed.Elapsed}.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Creating_a_broker_refuses_it_before_asking_again(bool isTerminal)
    {
        const string password = "senhasenha12";
        var email = $"{Guid.NewGuid():N}@exemplo.test";
        using var input = new StringReader($"Corretor Exemplo\n{email}\n{password}\n");
        using var output = new StringWriter();

        var exitCode = await CreateBrokerCommand.RunAsync(
            factory.Services, input, output, isTerminal ? new Queue<string>([password]).Dequeue : null);

        Assert.Equal(1, exitCode);
        Assert.EndsWith(
            "A senha repete os mesmos caracteres. Use uma frase com três ou mais palavras incomuns e sem ligação "
            + $"entre si; pode ter espaços. Corretor não criado.{Environment.NewLine}",
            output.ToString());
        Assert.DoesNotContain(password, output.ToString());
        Assert.DoesNotContain(PredictablePasswordValidator.ErrorCode, output.ToString());
        await using var context = TestDatabase.CreateContext();
        Assert.False(await context.Users.AnyAsync(user => user.Email == email, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Half_an_emoji_is_refused_instead_of_failing()
    {
        const string password = "girafa toca violino \uD83D";
        using var input = new StringReader($"Corretor Exemplo\n{Guid.NewGuid():N}@exemplo.test\n");
        using var output = new StringWriter();

        var exitCode = await CreateBrokerCommand.RunAsync(factory.Services, input, output, () => password);

        Assert.Equal(1, exitCode);
        Assert.Contains("sem emoji", output.ToString());
    }

    [Fact]
    public async Task Changing_the_password_refuses_the_own_email_and_keeps_the_old_one()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var input = new StringReader($"{broker.Email}\n");
        using var output = new StringWriter();

        var exitCode = await ChangePasswordCommand.RunAsync(
            factory.Services, input, new Queue<string>([broker.Email]).Dequeue, output);

        Assert.Equal(1, exitCode);
        Assert.Contains(Personal, output.ToString());
        Assert.Contains("A senha não mudou.", output.ToString());
        Assert.DoesNotContain(broker.Email, output.ToString());
        using var client = factory.CreateClient();
        Assert.Equal(broker.Id, (await broker.LoginAsync(client)).BrokerId);
    }

    /// <summary>Quem grava a senha sem passar pelos comandos também encontra a regra.</summary>
    [Fact]
    public async Task Identity_refuses_to_save_it()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var email = $"{Guid.NewGuid():N}@exemplo.test";

        var result = await users.CreateAsync(
            new Broker { Name = "Corretor Exemplo", Email = email, UserName = email }, "123456789012");

        Assert.Equal(PredictablePasswordValidator.ErrorCode, Assert.Single(result.Errors).Code);
    }

    private async Task<IdentityResult> ValidateAsync(string password, Broker? broker = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        return await new PredictablePasswordValidator().ValidateAsync(
            users,
            broker ?? new Broker { Name = "Rosalinda Teixeira", Email = "rosalinda.teixeira@casaverde.test" },
            password);
    }
}
