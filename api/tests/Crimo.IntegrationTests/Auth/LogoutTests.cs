using System.Net;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class LogoutTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Logout_ends_a_copy_of_the_cookie_and_the_other_devices_but_not_other_brokers()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var cookies = new CookieContainer();
        using var phone = await broker.OpenSessionAsync(factory.CreateDefaultClient(new CookieContainerHandler(cookies)));
        using var copy = factory.CreateDefaultClient();
        copy.DefaultRequestHeaders.Add("Cookie", cookies.GetCookieHeader(factory.Server.BaseAddress));
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        using var otherBroker = await TestBroker.OpenSessionAsync(factory);
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(copy));

        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(phone));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(copy));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(computer));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(otherBroker));
    }

    [Fact]
    public async Task Broker_logs_in_again_right_after_logout_on_any_device()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(phone));

        await broker.LoginAsync(phone);
        await broker.LoginAsync(computer);

        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(phone));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(computer));
    }

    [Fact]
    public async Task Ended_session_or_request_without_the_csrf_token_does_not_end_the_current_sessions()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var ended = await broker.OpenSessionAsync(factory.CreateClient());
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(phone));
        using var current = await broker.OpenSessionAsync(factory.CreateClient());
        using var withoutToken = factory.CreateClient();
        await broker.LoginAsync(withoutToken);

        Assert.Equal(HttpStatusCode.Unauthorized, await LogoutAsync(ended));
        Assert.Equal(HttpStatusCode.BadRequest, await LogoutAsync(withoutToken));

        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(current));
    }

    [Fact]
    public async Task Logout_waits_for_another_change_to_the_broker_and_still_ends_the_sessions()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        await using var holder = TestDatabase.CreateContext();
        await using var transaction = await holder.Database.BeginTransactionAsync(CancellationToken);
        await holder.Users.Where(user => user.Id == broker.Id).ExecuteUpdateAsync(
            user => user
                .SetProperty(item => item.AccessFailedCount, 1)
                .SetProperty(item => item.ConcurrencyStamp, "outra gravação"),
            CancellationToken);

        var logout = LogoutAsync(phone);
        await WaitUntilBlockedAsync(holder);
        await transaction.CommitAsync(CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, await logout);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(computer));
    }

    /// <summary>O Identity grava o corretor inteiro, com o carimbo que tinha lido.</summary>
    [Fact]
    public async Task Change_that_read_the_broker_before_logout_does_not_reopen_the_sessions()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var readBefore = (await users.FindByEmailAsync(broker.Email))!;

        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(phone));
        var result = await users.AccessFailedAsync(readBefore);

        Assert.False(result.Succeeded);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(computer));
    }

    [Fact]
    public async Task Two_devices_leaving_at_the_same_time_both_get_out()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        using var tablet = await broker.OpenSessionAsync(factory.CreateClient());

        var statuses = await Task.WhenAll(LogoutAsync(phone), LogoutAsync(computer));

        // Quem chega depois da troca já encontra a sessão encerrada.
        Assert.Contains(HttpStatusCode.NoContent, statuses);
        Assert.All(statuses, status => Assert.True(status is HttpStatusCode.NoContent or HttpStatusCode.Unauthorized));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(phone));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(computer));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(tablet));
    }

    private static async Task<HttpStatusCode> LogoutAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> GetSessionStatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me", CancellationToken);
        return response.StatusCode;
    }

    private static async Task WaitUntilBlockedAsync(CrimoDbContext holder)
    {
        var holderId = ((NpgsqlConnection)holder.Database.GetDbConnection()).ProcessID;
        await using var context = TestDatabase.CreateContext();

        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await context.Database
                .SqlQuery<bool>($"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE {holderId} = ANY (pg_blocking_pids(pid))) AS \"Value\"")
                .SingleAsync(CancellationToken))
            {
                return;
            }

            await Task.Delay(100, CancellationToken);
        }

        Assert.Fail("A saída não esperou pela outra gravação.");
    }
}
