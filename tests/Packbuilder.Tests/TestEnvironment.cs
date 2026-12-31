using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Packbuilder.Tests;

/// <summary>
/// The temporary PostgreSQL and Valkey servers shared by the whole test run, and the configuration that points at them.
/// </summary>
[TestClass]
public class TestEnvironment
{
    
    private const string UnusedLocalUrl = "http://127.0.0.1:9/";

    private static PostgreSqlContainer? _postgres;
    private static RedisContainer? _redis;

    public static IReadOnlyDictionary<string, string?> Configuration { get; private set; } = new Dictionary<string, string?>();

    [AssemblyInitialize]
    public static async Task StartAsync(TestContext _)
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:16").WithDatabase("packbuilder_test").Build();
            _redis = new RedisBuilder("valkey/valkey:7").Build();

            await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        }
        catch (DockerUnavailableException exception)
        {
            throw new InvalidOperationException(
                "The tests need Docker for their temporary PostgreSQL and Valkey servers. Start Docker and run them again.", exception);
        }

        Configuration = new Dictionary<string, string?>
        {
            ["DB:ConnectionString"] = _postgres.GetConnectionString(),
            ["DB:TestConnectionString"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:Redis"] = _redis.GetConnectionString(),
            ["Jwt:Key"] = "made-up-signing-key-used-only-by-the-tests",
            ["CurseForge:BaseUrl"] = UnusedLocalUrl,
            ["CurseForge:ApiKey"] = "made-up-curseforge-key",
            ["Brevo:BaseUrl"] = UnusedLocalUrl,
            ["Brevo:ApiKey"] = "made-up-brevo-key",
            ["AppSettings:FrontendBaseUrl"] = "http://frontend.test",
            ["AppSettings:BackendBaseUrl"] = "http://backend.test"
        };
    }

    [AssemblyCleanup]
    public static async Task StopAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }

        if (_redis is not null)
        {
            await _redis.DisposeAsync();
        }
    }

    public static void EnsureIsContainerDatabase(string? connectionString)
    {
        if (_postgres is null)
        {
            throw new InvalidOperationException("The PostgreSQL container has not been started.");
        }

        NpgsqlConnectionStringBuilder expected = new(_postgres.GetConnectionString());
        NpgsqlConnectionStringBuilder actual = new(connectionString);

        if (actual.Host != expected.Host || actual.Port != expected.Port || actual.Database != expected.Database)
        {
            throw new InvalidOperationException(
                $"Refusing to run: the tests would delete database '{actual.Database}' on {actual.Host}:{actual.Port}, which is not the test container's.");
        }
    }
}
