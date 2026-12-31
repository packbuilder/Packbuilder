using CurseForge.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Packbuilder.Policys;

namespace Packbuilder.Tests.Factories;
internal class PackbuilderWebApplicationFactory : WebApplicationFactory<Program>
{
    public FakeCurseForgeApi CurseForge { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {   
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            // Added last, so these values win over the developer's user secrets and environment variables.
            configuration.AddInMemoryCollection(TestEnvironment.Configuration);
        });

        builder.ConfigureTestServices(services =>
            services.AddHttpClient(CurseForgeApiService.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => CurseForge));

        // Customize the host builder here 
        builder.ConfigureServices(services =>{
            services.AddAuthorizationBuilder()
                .AddPolicy("VerifiedEmail", policy =>
                    policy.RequireAuthenticatedUser()
                        .AddRequirements(new EmailVerifiedRequirement()));
        })
        .UseDefaultServiceProvider(options => {
            options.ValidateScopes = false;
        });
    }
}