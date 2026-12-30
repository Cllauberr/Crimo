using System.Text.Json;
using Crimo.Api.Contacts;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Crimo.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Api.Conversations;

/// <summary>
/// Conversa pelo terminal no lugar de um cliente (D-24). A mensagem entra pelo webhook, assinada como as da
/// Meta, então passa pelo mesmo caminho de uma mensagem real.
/// </summary>
public static class SimulateContactCommand
{
    public const string Name = "simular-cliente";

    private const string SimulatedNumberPrefix = "simulado-";
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AnswerPolling = TimeSpan.FromMilliseconds(250);

    /// <param name="api">Fala com a API, que precisa estar rodando em outro terminal.</param>
    public static async Task<int> RunAsync(IServiceProvider services, HttpClient api, TextReader input, TextWriter output)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return await FailAsync(output, "O simulador só funciona em desenvolvimento.");
        }

        if (services.GetRequiredService<IConfiguration>()[WebhookEndpoints.AppSecretSetting] is not { Length: > 0 } secret)
        {
            return await FailAsync(output, $"Configure {WebhookEndpoints.AppSecretSetting} com dotnet user-secrets. Veja o README.");
        }

        var email = await AskAsync("E-mail do corretor: ", input, output);

        if (await FindNumberAsync(services, email) is not { } phoneNumberId)
        {
            return await FailAsync(output, "Corretor não encontrado, já ligado a um número real do WhatsApp ou impossível de ligar ao simulado.");
        }

        var name = await AskAsync("Nome do cliente fictício: ", input, output);

        if (!PhoneNumber.TryParse(await AskAsync("Telefone fictício, com DDD: ", input, output), out var phone))
        {
            return await FailAsync(output, ContactEndpoints.InvalidPhoneMessage);
        }

        await output.WriteLineAsync("Escreva como o cliente. Linha vazia termina.");
        var since = DateTimeOffset.UtcNow;

        while (await AskAsync($"{name}: ", input, output) is { Length: > 0 } text)
        {
            if (await SendAsync(api, secret, phoneNumberId, name, phone, text) is { } error)
            {
                return await FailAsync(output, error);
            }

            since = await ShowAnswersAsync(services, phoneNumberId, phone, since, output);
        }

        return 0;
    }

    /// <summary>Um número real nunca é trocado pelo simulado, nem recebe mensagem inventada.</summary>
    private static async Task<string?> FindNumberAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();

        if (await users.FindByEmailAsync(email) is not { } broker)
        {
            return null;
        }

        if (broker.WhatsAppPhoneNumberId is null)
        {
            broker.WhatsAppPhoneNumberId = $"{SimulatedNumberPrefix}{broker.Id:N}";

            if (!(await users.UpdateAsync(broker)).Succeeded)
            {
                return null;
            }
        }

        return broker.WhatsAppPhoneNumberId.StartsWith(SimulatedNumberPrefix, StringComparison.Ordinal)
            ? broker.WhatsAppPhoneNumberId
            : null;
    }

    /// <summary>Devolve o problema, ou nada quando a mensagem foi recebida.</summary>
    private static async Task<string?> SendAsync(
        HttpClient api, string secret, string phoneNumberId, string name, PhoneNumber phone, string text)
    {
        var number = phone.Value.TrimStart('+');
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            @object = "whatsapp_business_account",
            entry = new[]
            {
                new
                {
                    id = "simulado",
                    changes = new[]
                    {
                        new
                        {
                            field = "messages",
                            value = new
                            {
                                messaging_product = "whatsapp",
                                metadata = new { display_phone_number = "simulado", phone_number_id = phoneNumberId },
                                contacts = new[] { new { profile = new { name }, wa_id = number } },
                                messages = new[]
                                {
                                    new
                                    {
                                        from = number,
                                        id = $"wamid.simulado.{Guid.NewGuid():N}",
                                        timestamp = $"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                                        type = "text",
                                        text = new { body = text },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, WebhookEndpoints.Route) { Content = new ByteArrayContent(body) };
        request.Headers.Add(WebhookEndpoints.SignatureHeader, WebhookSignature.Create(body, secret));

        try
        {
            using var response = await api.SendAsync(request);
            return response.IsSuccessStatusCode ? null : $"A API recusou a mensagem: {(int)response.StatusCode}.";
        }
        catch (HttpRequestException)
        {
            return $"A API não respondeu em {api.BaseAddress}. Rode-a em outro terminal.";
        }
    }

    /// <summary>Espera um pouco pela resposta e mostra o que chegou. Devolve de onde continuar.</summary>
    private static async Task<DateTimeOffset> ShowAnswersAsync(
        IServiceProvider services, string phoneNumberId, PhoneNumber phone, DateTimeOffset since, TextWriter output)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var answers =
            from message in context.Messages.AsNoTracking()
            join conversation in context.Conversations on message.ConversationId equals conversation.Id
            join contact in context.Contacts on conversation.ContactId equals contact.Id
            join broker in context.Users on contact.BrokerId equals broker.Id
            where broker.WhatsAppPhoneNumberId == phoneNumberId
                && contact.Phone == phone.Value
                && message.Author != MessageAuthor.Contact
            orderby message.CreatedAt
            select message;

        for (var waited = TimeSpan.Zero; waited < AnswerTimeout; waited += AnswerPolling)
        {
            var found = await answers.Where(message => message.CreatedAt > since).ToListAsync();

            foreach (var answer in found)
            {
                await output.WriteLineAsync($"{(answer.Author == MessageAuthor.Ai ? "IA" : "Corretor")}: {answer.Body}");
            }

            if (found.Count > 0)
            {
                return found[^1].CreatedAt;
            }

            await Task.Delay(AnswerPolling);
        }

        return since;
    }

    private static async Task<string> AskAsync(string question, TextReader input, TextWriter output)
    {
        await output.WriteAsync(question);
        return (await input.ReadLineAsync() ?? string.Empty).Trim();
    }

    private static async Task<int> FailAsync(TextWriter output, string message)
    {
        await output.WriteLineAsync(message);
        return 1;
    }
}
