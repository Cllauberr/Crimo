using Crimo.Api.Auth;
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
}
