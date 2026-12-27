using Xunit;

namespace Crimo.IntegrationTests;

public class TestDatabaseTests
{
    [Theory]
    [InlineData("Host=localhost;Database=crimo_dev")]
    [InlineData("Host=localhost")]
    public void Refuses_a_database_that_is_not_for_tests(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabase.EnsureIsTestDatabase(connectionString));
    }
}
