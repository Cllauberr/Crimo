using System.Diagnostics;
using Crimo.Api.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class CreateBrokerCommandTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    [Fact]
    public async Task Creates_a_broker_that_can_log_in()
    {
        var broker = new TestBroker(Guid.Empty, $"{Guid.NewGuid():N}@exemplo.test", " senha com espaços ");
        using var input = new StringReader($"Corretor Exemplo\n{broker.Email}\n{broker.Password}\n");
        using var output = new StringWriter();

        var exitCode = await CreateBrokerCommand.RunAsync(factory.Services, input, output);

        Assert.Equal(0, exitCode);
        using var client = factory.CreateClient();
        Assert.Equal("Corretor Exemplo", (await broker.LoginAsync(client)).Name);
    }

    [Fact]
    public async Task Refuses_a_password_longer_than_the_login_accepts()
    {
        var password = new string('a', LoginRequest.MaxLength + 1);
        using var input = new StringReader($"Corretor Exemplo\n{Guid.NewGuid():N}@exemplo.test\n{password}\n");
        using var output = new StringWriter();

        Assert.Equal(1, await CreateBrokerCommand.RunAsync(factory.Services, input, output));
    }

    [Fact]
    public async Task Refuses_a_short_password()
    {
        using var input = new StringReader($"Corretor Exemplo\n{Guid.NewGuid():N}@exemplo.test\ncurta\n");
        using var output = new StringWriter();

        Assert.Equal(1, await CreateBrokerCommand.RunAsync(factory.Services, input, output));
        Assert.Contains("Corretor não criado.", output.ToString());
    }

    [Fact]
    public async Task Terminal_asks_the_password_twice_without_showing_it()
    {
        var broker = new TestBroker(Guid.Empty, $"{Guid.NewGuid():N}@exemplo.test", " senha com espaços ");

        var (exitCode, output) = await RunInTerminalAsync("Corretor Exemplo", broker.Email, broker.Password, broker.Password);

        Assert.Equal(0, exitCode);
        Assert.Contains("não aparece na tela", output);
        Assert.Contains("Repita a senha: ", output);
        Assert.Contains("Corretor criado.", output);
        Assert.DoesNotContain(broker.Password.Trim(), output);
        using var client = factory.CreateClient();
        Assert.Equal("Corretor Exemplo", (await broker.LoginAsync(client)).Name);
    }

    [Theory]
    [InlineData("As senhas são diferentes.", "senha ficticia 123", "senha ficticia 124")]
    [InlineData("As senhas são diferentes.", "senha ficticia 123", "")]
    [InlineData("de 12 a 256 caracteres", "curta")]
    [InlineData("de 12 a 256 caracteres", "              ")]
    [InlineData("Cadastro cancelado.", "")]
    public async Task Password_refused_in_the_terminal_creates_nothing(string expected, params string[] passwords)
    {
        var email = $"{Guid.NewGuid():N}@exemplo.test";

        var (exitCode, output) = await RunInTerminalAsync("Corretor Exemplo", email, passwords);

        Assert.Equal(1, exitCode);
        Assert.Contains(expected, output);
        Assert.Contains("Corretor não criado.", output);
        Assert.False(await ExistsAsync(email));
    }

    [Theory]
    [InlineData("", "a@exemplo.test")]
    [InlineData("Corretor Exemplo", " ")]
    public async Task Missing_name_or_email_is_refused_before_asking_the_password(string name, string email)
    {
        // Sem senha na fila, pedir a senha lançaria exceção.
        var (exitCode, output) = await RunInTerminalAsync(name, email);

        Assert.Equal(1, exitCode);
        Assert.Contains("Informe o nome e o e-mail.", output);
    }

    /// <summary>A automação cria os corretores assim, com o programa de verdade.</summary>
    [Fact]
    public async Task Redirected_input_gives_the_password_only_once()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.test";

        var (exitCode, _) = await RunProgramAsync($"Corretor Exemplo\n{email}\nsenha ficticia 123\n");

        Assert.Equal(0, exitCode);
        Assert.True(await ExistsAsync(email));
    }

    [Theory]
    [InlineData("senha-no-comando")]
    [InlineData("-p=senha-no-comando")]
    public async Task Password_in_the_command_is_refused_without_showing_it(string argument)
    {
        var (exitCode, output) = await RunProgramAsync(string.Empty, argument);

        Assert.Equal(1, exitCode);
        // Só trechos sem acento: sem janela, o programa escreve na codificação padrão do Windows.
        Assert.Contains("criar-corretor: a senha", output);
        Assert.Contains("pode vir no comando. Corretor", output);
        Assert.DoesNotContain("senha-no-comando", output);
    }

    [Fact]
    public async Task Database_down_gets_a_clear_message()
    {
        // A porta 1 recusa a conexão na hora.
        await using var offline = factory.WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:Crimo", "Host=127.0.0.1;Port=1;Database=crimo_test;Username=x;Password=x"));
        using var input = new StringReader("Corretor Exemplo\na@exemplo.test\n");
        using var output = new StringWriter();

        var exitCode = await CreateBrokerCommand.RunAsync(
            offline.Services, input, output, () => "senha ficticia 123");

        Assert.Equal(1, exitCode);
        Assert.Contains("Não foi possível usar o banco", output.ToString());
    }

    private static async Task<(int ExitCode, string Output)> RunProgramAsync(string answers, params string[] arguments)
    {
        var start = new ProcessStartInfo(
            "dotnet", [typeof(CreateBrokerCommand).Assembly.Location, CreateBrokerCommand.Name, .. arguments])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["ConnectionStrings__Crimo"] = TestDatabase.ConnectionString;
        using var process = Process.Start(start)!;

        // Se a recusa deixar de existir, a API sobe e não termina sozinha.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);

            if (answers.Length > 0)
            {
                await process.StandardInput.WriteAsync(answers);
            }

            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token);
            return (process.ExitCode, await output + await error);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
    }

    private async Task<(int ExitCode, string Output)> RunInTerminalAsync(string name, string email, params string[] passwords)
    {
        using var input = new StringReader($"{name}\n{email}\n");
        using var output = new StringWriter();
        var exitCode = await CreateBrokerCommand.RunAsync(
            factory.Services, input, output, new Queue<string>(passwords).Dequeue);
        return (exitCode, output.ToString());
    }

    private static async Task<bool> ExistsAsync(string email)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Users.AnyAsync(user => user.Email == email, TestContext.Current.CancellationToken);
    }
}
