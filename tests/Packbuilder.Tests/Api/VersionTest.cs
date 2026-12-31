using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Packbuilder.Dto.Create;
using Packbuilder.Dto.ModpackDtos;
using Packbuilder.Interfaces;
using Packbuilder.Models;
using Packbuilder.Models.enums;
using Packbuilder.Tests.Factories;

namespace Packbuilder.Tests.Api;

[TestClass]
public class VersionTest() : ApplicationTests
{

    [ClassInitialize]
    public static void Setup(TestContext ctx)
    {
        BaseSetup(ctx);
    }

    // TODO: Create version factory.

    [TestMethod]
    public async Task GetVersionTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var versionService = Services.GetRequiredService<IVersionService>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var modFactory = Services.GetRequiredService<ModFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);
        List<Mod> mods = [];

        for (int i = 0; i < 3; i++)
        {
            Mod newMod = modFactory.CreateFakeMod();
            mods.Add(newMod);
            ModpackVersion version = modpack.CreateVersionFromMods(mods, "1.20", ModLoader.Forge);
            context.Versions.Add(version);
            context.Mods.Add(newMod);
        }

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        await context.SaveChangesAsync();

        VersionDto latestVersion = await versionService.GetLatestVersion(modpack.Id) ?? throw new Exception("No latest version found.");

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.GetAsync($"/modpacks/{modpack.Id}/versions/{latestVersion.Id}");

        Assert.IsTrue(res.IsSuccessStatusCode);
    }

    [TestMethod]
    public async Task CreateVersionTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var modFactory = Services.GetRequiredService<ModFactory>();
        var suggestionFactory = Services.GetRequiredService<SuggestionFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);
        Mod mod = modFactory.CreateFakeMod();
        List<Mod> mods = [mod];
        ModpackVersion version = modpack.CreateVersionFromMods(mods, "1.20", ModLoader.Forge);
        Suggestion suggestion = suggestionFactory.CreateSuggestion(user, modpack, version, SuggestionState.Verified);
        List<Mod> addedMods = [];

        for (int i = 0; i < 3; i++)
        {
            Mod newMod = modFactory.CreateFakeMod();
            addedMods.Add(newMod);
            context.Mods.Add(newMod);
        }

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Mods.Add(mod);
        context.Versions.Add(version);
        context.Modpacks.Add(modpack);
        context.Suggestions.Add(suggestion);
        await context.SaveChangesAsync();

        Suggestion? dbSuggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.ModpackId == modpack.Id) ?? throw new Exception("Suggestion doesnt exist");

        foreach (Mod item in addedMods)
        {
            Modification modification = new()
            {
                ModId = item.Id,
                ModAction = ModAction.Added,
                SuggestionId = suggestion.Id,
                ConflictState = ConflictState.NoConflicts
            };

            dbSuggestion.Modifications.Add(modification);
            context.Modifications.Add(modification);
        }

        context.Suggestions.Update(dbSuggestion);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.PostAsync($"/modpacks/{modpack.Id}/versions/create/{suggestion.Id}", new StringContent(string.Empty));

        Assert.AreEqual(HttpStatusCode.NoContent, res.StatusCode);

        ModpackVersion mergedVersion = await WaitForNextVersionAsync(version);

        CollectionAssert.AreEquivalent(
            addedMods.Append(mod).Select(m => m.Id).ToList(),
            mergedVersion.VersionMods.Select(m => m.ModId).ToList());
    }

    // The merge runs in a background job, after the response.
    private static async Task<ModpackVersion> WaitForNextVersionAsync(ModpackVersion version)
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            using IServiceScope scope = Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<PackbuilderContext>();
            ModpackVersion? nextVersion = await context.Versions.Include(v => v.VersionMods)
                .SingleOrDefaultAsync(v => v.ModpackId == version.ModpackId && v.Id != version.Id);

            if (nextVersion is not null)
            {
                return nextVersion;
            }

            await Task.Delay(100);
        }

        throw new AssertFailedException("The suggestion was not merged within 10 seconds.");
    }
}