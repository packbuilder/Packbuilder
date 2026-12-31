using Bogus;

namespace Packbuilder.Tests.Factories;

public class NameFactory
{
    // Real first names repeat, and some break the application's rules for names (such as the two-letter "Jo").
    public static string CreateFakeName()
    {
        return new Faker().Random.String2(12);
    }
}
