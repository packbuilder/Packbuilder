using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CurseForge.Dtos.CurseForgeApiDtos;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Packbuilder.Dto;
using Packbuilder.Dto.Create;
using Packbuilder.Dto.Update;
using Packbuilder.Models;
using Packbuilder.Models.enums;
using Packbuilder.Tests.Factories;

namespace Packbuilder.Tests.Api;

[TestClass]
public class ModpackTest : ApplicationTests
{
    [ClassInitialize]
    public static void Setup(TestContext ctx)
    {
        BaseSetup(ctx);
    }

    [TestMethod]
    public async Task GetUserModpacksTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.GetAsync($"/modpacks/user-modpacks/{user.Id}");

        Assert.AreEqual(HttpStatusCode.OK, res.StatusCode);
    }

    [TestMethod]
    public async Task GetModpackTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.GetAsync($"/modpacks/{modpack.Id}");

        Assert.AreEqual(HttpStatusCode.OK, res.StatusCode);
    }

    [TestMethod]
    public async Task CreateModpackTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);

        context.Users.Add(user);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.PostAsJsonAsync($"/modpacks", new CreateModpackDto
        {
            Name = NameFactory.CreateFakeName(),
            GameVersion = "1.20",
            ModLoader = ModLoader.Forge,
            ImageType = ImageType.Stock,
            ImageValue = "avatar_1.jpg",
            Game = Game.Minecraft
        });

        Assert.IsTrue(res.IsSuccessStatusCode);
    }
    [TestMethod]
    public async Task UpdateModpackTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        await context.SaveChangesAsync();

        UpdateModpackDto updateModpackDto = new()
        {
            Name = NameFactory.CreateFakeName(),
            ImageType = ImageType.Stock,
            ImageValue = "modpack_avatar_2.gif"
        };

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.PutAsJsonAsync($"/modpacks/{modpack.Id}", updateModpackDto);

        var scope = Services.CreateScope();
        var secondContext = scope.ServiceProvider.GetRequiredService<PackbuilderContext>();
        Modpack? updatedModpack = await secondContext.Modpacks.SingleOrDefaultAsync(m => m.Id == modpack.Id);

        Assert.IsNotNull(updatedModpack);
        Assert.IsTrue(res.IsSuccessStatusCode);
        Assert.AreNotEqual(modpack.Name, updatedModpack.Name);
        Assert.AreNotEqual(modpack.ImageValue, updatedModpack.ImageValue);
    }
    [TestMethod]
    public async Task DeleteModpackTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.DeleteAsync($"/modpacks/{modpack.Id}");

        var scope = Services.CreateScope();
        var secondContext = scope.ServiceProvider.GetRequiredService<PackbuilderContext>();
        Modpack? deletedModpack = await secondContext.Modpacks.SingleOrDefaultAsync(m => m.Id == modpack.Id);

        Assert.IsTrue(res.IsSuccessStatusCode);
        Assert.IsNull(deletedModpack);
    }

    [TestMethod]
    public async Task ImportMinecraftModpackTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);

        context.Users.Add(user);
        await context.SaveChangesAsync();

        HttpClient client = await CreateSessionClient(user, password);

        string manifestPath = Path.Combine(AppContext.BaseDirectory, "TestFiles", "manifest.json");
        CurseForgeManifest manifest = JsonSerializer.Deserialize<CurseForgeManifest>(await File.ReadAllTextAsync(manifestPath))!;
        List<int> modIds = manifest.ModFiles.Select(m => m.ProjectId).ToList();

        Application.CurseForge.Respond(HttpMethod.Post, "/v1/mods", new { data = modIds.Select(CreateCurseForgeMod) });

        await using FileStream fileStream = File.OpenRead(manifestPath);
        using MultipartFormDataContent multipartFormData = new();

        StreamContent fileContent = new(fileStream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        multipartFormData.Add(fileContent, "file", "manifest.json");

        multipartFormData.Add(new StringContent(ImageType.Stock.ToString()), "AvatarDto.ImageType");
        multipartFormData.Add(new StringContent("modpack_avatar_1.gif"), "AvatarDto.ImageValue");

        HttpResponseMessage res = await client.PostAsync("/modpacks/import/curseforge", multipartFormData);

        Console.WriteLine(res.StatusCode.ToString());

        Assert.IsTrue(res.IsSuccessStatusCode);

        var scope = Services.CreateScope();
        var secondContext = scope.ServiceProvider.GetRequiredService<PackbuilderContext>();
        Modpack? importedModpack = await secondContext.Modpacks
            .Include(m => m.Versions).ThenInclude(v => v.VersionMods).ThenInclude(v => v.Mod)
            .SingleOrDefaultAsync(m => m.UserId == user.Id);

        Assert.IsNotNull(importedModpack);
        CollectionAssert.AreEquivalent(
            modIds.Select(id => id.ToString()).ToList(),
            importedModpack.Versions.Single().VersionMods.Select(v => v.Mod.ReferenceId).ToList());
    }

    [TestMethod]
    public async Task DownloadModpackManifestTest()
    {
        var context = Services.GetRequiredService<PackbuilderContext>();
        var modpackFactory = Services.GetRequiredService<ModpackFactory>();
        var userFactory = Services.GetRequiredService<UserFactory>();

        (User user, string password) = userFactory.CreateFakeUser(true);
        Modpack modpack = modpackFactory.CreateFakeModpack(user, Game.Minecraft);
        Mod mod = new()
        {
            ReferenceId = "1000",
            Platform = ModPlatform.CurseForge,
            Name = "Curseforge mod"  
        };
        ModpackVersion modpackVersion = modpack.CreateVersionFromMods([mod], "1.20.1", ModLoader.Fabric);

        modpack.Slug = Modpack.GenerateSlug(modpack.Name);

        context.Users.Add(user);
        context.Modpacks.Add(modpack);
        context.Mods.Add(mod);
        context.Versions.Add(modpackVersion);
        await context.SaveChangesAsync();

        Application.CurseForge.Respond(HttpMethod.Get, "/v1/minecraft/modloader?version=1.20.1&includeAll=true", new
        {
            data = new[] { new { name = "fabric-0.16.0-1.20.1", gameVersion = "1.20.1", latest = true, recommended = true, type = 4 } }
        });
        Application.CurseForge.Respond(HttpMethod.Get, "/v1/mods/1000/files?gameVersion=1.20.1&modLoaderType=Fabric", new
        {
            data = new[]
            {
                new
                {
                    id = 1001,
                    modId = 1000,
                    fileName = "made-up-mod.jar",
                    fileDate = "2026-01-01T00:00:00Z",
                    gameVersions = new[] { "1.20.1", "Fabric" },
                    dependencies = Array.Empty<object>()
                }
            }
        });

        HttpClient client = await CreateSessionClient(user, password);
        HttpResponseMessage res = await client.GetAsync($"/modpacks/{modpack.Id}/download/version/{modpackVersion.Iteration}");

        Assert.AreEqual(HttpStatusCode.OK, res.StatusCode);
        Assert.AreEqual("application/zip", res.Content.Headers.ContentType?.MediaType);

        byte[] zipBytes = await res.Content.ReadAsByteArrayAsync();

        using MemoryStream stream = new(zipBytes);
        using ZipArchive archive = new(stream, ZipArchiveMode.Read);

        ZipArchiveEntry? manifestEntry =
            archive.GetEntry("manifest.json");

        Assert.IsNotNull(manifestEntry);

        using Stream manifestStream = manifestEntry.Open();

        CurseForgeManifest? manifest = await JsonSerializer.DeserializeAsync<CurseForgeManifest>(manifestStream);

        Assert.IsNotNull(manifest);
        Assert.AreEqual("fabric-0.16.0-1.20.1", manifest.MinecraftInfo.ModLoaders.Single().Id);
        Assert.AreEqual(1000, manifest.ModFiles.Single().ProjectId);
        Assert.AreEqual(1001, manifest.ModFiles.Single().FileId);
    }

    private static object CreateCurseForgeMod(int id) => new
    {
        id,
        name = $"Made-up mod {id}",
        summary = "A made-up mod.",
        downloadCount = 1,
        dateModified = "2026-01-01T00:00:00Z",
        slug = $"made-up-mod-{id}",
        links = new { websiteUrl = $"http://curseforge.test/{id}", sourceUrl = (string?)null },
        authors = Array.Empty<object>(),
        latestFiles = Array.Empty<object>(),
        classId = 6
    };
}
