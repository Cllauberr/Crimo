using Crimo.Api.Conversations;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

public class SimulateContactCommandTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Typed_message_enters_through_the_webhook()
    {
        var broker = await CreateBrokerAsync(phoneNumberId: null);

        var (exitCode, _) = await RunAsync(factory, broker, "Maria Exemplo", "88 99999-0001", "Oi, tem casa?");

        Assert.Equal(0, exitCode);
        await using var context = TestDatabase.CreateContext();
        var contact = await context.Contacts.SingleAsync(item => item.BrokerId == broker.Id, CancellationToken);
        Assert.Equal(("Maria Exemplo", "+5588999990001"), (contact.Name, contact.Phone));
        var conversation = await context.Conversations.SingleAsync(item => item.ContactId == contact.Id, CancellationToken);
        var message = await context.Messages.SingleAsync(
            item => item.ConversationId == conversation.Id && item.Author == MessageAuthor.Contact, CancellationToken);
        Assert.Equal("Oi, tem casa?", message.Body);
    }

    [Fact]
    public async Task Broker_with_a_real_number_is_refused()
    {
        var number = $"real-{Guid.NewGuid():N}";
        var broker = await CreateBrokerAsync(number);

        var (exitCode, output) = await RunAsync(factory, broker, "Maria Exemplo", "88 99999-0001", "Oi");

        Assert.Equal(1, exitCode);
        Assert.Contains("número real", output);
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(number, (await context.Users.SingleAsync(item => item.Id == broker.Id, CancellationToken)).WhatsAppPhoneNumberId);
        Assert.False(await context.Contacts.AnyAsync(item => item.BrokerId == broker.Id, CancellationToken));
    }

    [Theory]
    [InlineData("Production", CrimoApiFactory.WhatsAppSecret, "desenvolvimento")]
    [InlineData("Development", "", "WhatsApp:AppSecret")]
    public async Task Refuses_outside_development_or_without_the_secret(string environment, string secret, string expected)
    {
        var broker = await CreateBrokerAsync(phoneNumberId: null);
        await using var other = factory.WithWebHostBuilder(builder =>
            builder.UseEnvironment(environment).UseSetting("WhatsApp:AppSecret", secret));
        using var input = new StringReader($"{broker.Email}\n");
        using var output = new StringWriter();
        using var api = other.CreateClient();

        Assert.Equal(1, await SimulateContactCommand.RunAsync(other.Services, api, input, output));
        Assert.Contains(expected, output.ToString());
    }

    private async Task<TestBroker> CreateBrokerAsync(string? phoneNumberId)
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await using var context = TestDatabase.CreateContext();
        await context.Users
            .Where(item => item.Id == broker.Id)
            .ExecuteUpdateAsync(item => item.SetProperty(user => user.WhatsAppPhoneNumberId, phoneNumberId), CancellationToken);
        return broker;
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(
        CrimoApiFactory factory, TestBroker broker, params string[] lines)
    {
        using var input = new StringReader(string.Join('\n', [broker.Email, .. lines, string.Empty]));
        using var output = new StringWriter();
        using var api = factory.CreateClient();
        var exitCode = await SimulateContactCommand.RunAsync(factory.Services, api, input, output);
        return (exitCode, output.ToString());
    }
}
