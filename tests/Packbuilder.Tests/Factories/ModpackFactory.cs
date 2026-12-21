using Bogus;
using NuGet.Protocol.Plugins;
using Packbuilder.Models;
using Packbuilder.Models.enums;

namespace Packbuilder.Tests.Factories;

public class ModpackFactory
{
    public Modpack CreateFakeModpack(User user, Game game)
    {
        Faker faker = new();
        string name = NameFactory.CreateFakeName();

        Modpack modpack = new Faker<Modpack>()
                .RuleFor(m => m.Name, (f, m) => name)
                .RuleFor(m => m.Slug, (f, m) => Modpack.GenerateSlug(name))
                .RuleFor(m => m.UserId, (f, m) => user.Id)
                .RuleFor(m => m.User, (f, m) => user)
                .RuleFor(m => m.ImageType, (f, m) => ImageType.Stock)
                .RuleFor(m => m.ImageValue, (f, m) => "modpack_avatar_1.gif")
                .RuleFor(m => m.Game, (f, m) => game);

        return modpack;
    }
}