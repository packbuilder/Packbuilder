using System.Net.Http.Json;
using Bogus;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Packbuilder.Dto.Create;
using Packbuilder.Interfaces;
using Packbuilder.Models;
using Packbuilder.Options;
using Packbuilder.Policys;
using Packbuilder.Services;
using Packbuilder.Tests.Factories;
using StackExchange.Redis;

namespace Packbuilder.Tests
{
    public class ApplicationTests
    {
        protected static IServiceProvider Services { get; set; } = null!;
        protected static PackbuilderContext Context { get; set; } = null!;

        // MSTest creates a new instance of the class for every test, so each test gets its own application.
        private protected PackbuilderWebApplicationFactory Application { get; } = new();

        [ClassInitialize]
        public static void BaseSetup(TestContext _)
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(TestEnvironment.Configuration)
                .Build();

            DbOptions dbOptions = configuration.GetSection("DB").Get<DbOptions>()
                ?? throw new InvalidOperationException("The DB section is missing from the test configuration.");
            JwtOptions jwtOptions = configuration.GetSection("Jwt").Get<JwtOptions>()
                ?? throw new InvalidOperationException("The Jwt section is missing from the test configuration.");
            string redisConnectionString = configuration.GetConnectionString("Redis")
                ?? throw new InvalidOperationException("The Redis connection string is missing from the test configuration.");

            // The database is deleted below, so it must never be anything but the container's.
            TestEnvironment.EnsureIsContainerDatabase(dbOptions.TestConnectionString);

            Services = new ServiceCollection()
                .AddDbContext<PackbuilderContext>(opt => opt.UseNpgsql(dbOptions.TestConnectionString))
                .AddSingleton<JwtOptions>(pp => jwtOptions)
                .AddSingleton<IConnectionMultiplexer>((_) => ConnectionMultiplexer.Connect(redisConnectionString))
                .AddTransient<IPasswordHasher<User>, PasswordHasher<User>>()
                .AddTransient<ISessionService, SessionService>()
                .AddTransient<IVersionService, VersionService>()
                .AddTransient<ISuggestionService, SuggestionService>()
                .AddSingleton<IHttpContextAccessor, HttpContextAccessor>()
                .AddSingleton<ModpackFactory>()
                .AddSingleton<ModFactory>()
                .AddSingleton<NameFactory>()
                .AddSingleton<UserFactory>()
                .AddSingleton<SuggestionFactory>()
                .AddSingleton<Faker>()
                .AddScoped<IAuthorizationHandler, EmailVerifiedHandler>()
                .BuildServiceProvider();

            Context = Services.GetRequiredService<PackbuilderContext>();
            Context.Database.EnsureDeleted();
            Context.Database.Migrate();
        }
        
        [TestInitialize]
        public async Task ClearRedis()
        {
            await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().ExecuteAsync("FLUSHALL");
        }

        [TestCleanup]
        public async Task FinishTest()
        {
            await Application.DisposeAsync();

            Application.CurseForge.AssertNoUnexpectedRequests();
        }

        protected async Task<HttpClient> CreateSessionClient(User user, string password)
        {
            HttpClient client = Application.CreateClient(new WebApplicationFactoryClientOptions()
            {
                HandleCookies = true,
                BaseAddress = new Uri("https://localhost")
            });

            HttpResponseMessage res = await client.PostAsJsonAsync("/sessions", new CreateSessionDto()
            {
                Email = user.Email,
                Password = password
            });

            if(!res.IsSuccessStatusCode)
            {

                string responseBody = await res.Content.ReadAsStringAsync();

                Console.WriteLine($"Status: {res.StatusCode}");
                Console.WriteLine($"Response: {responseBody}");

                throw new Exception("Could not create session client.");
            }

            return client;
        }
    }    
}