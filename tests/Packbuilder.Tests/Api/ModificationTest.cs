using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Packbuilder.Models;
using Packbuilder.Models.enums;
using Packbuilder.Tests.Factories;

namespace Packbuilder.Tests.Api;

[TestClass]
public class ModificationTest : ApplicationTests
{
    [ClassInitialize]
    public static void Setup(TestContext ctx)
    {
        BaseSetup(ctx);
    }

    [TestMethod]
    public async Task RejectInvalidDeleteRequest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var modFactory = Services.GetRequiredService<ModFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();
        var suggestionFactory = Services.GetRequiredService<SuggestionFactory>();

        (User owner, _) = userFactory.CreateFakeUser(true);
        (User attacker, string attackerPassword) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(owner, Game.Minecraft);
        ModpackVersion version = modpack.CreateVersionFromMods([], "1.20", ModLoader.Forge);
        Suggestion ownersSuggestion = suggestionFactory.CreateSuggestion(owner, modpack, version);
        Suggestion attackersSuggestion = suggestionFactory.CreateSuggestion(attacker, modpack, version);
        Modification modification = ownersSuggestion.CreateModification(modFactory.CreateFakeMod(), ModAction.Added);

        context.AddRange(owner, attacker, modpack, version, ownersSuggestion, attackersSuggestion);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(attacker, attackerPassword);
        HttpResponseMessage res = await client.DeleteAsync($"/modpacks/{modpack.Id}/suggestions/{attackersSuggestion.Id}/modifications/{modification.Id}");

        Assert.AreEqual(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.IsTrue(await context.Modifications.AsNoTracking().AnyAsync(m => m.Id == modification.Id));
    }
}
