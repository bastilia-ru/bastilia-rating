using Bastilia.Rating.Portal.Common;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

public class UserLinkParserTests
{
    private readonly UserLinkParser parser = CreateParser();

    [Theory]
    [InlineData("1", "1")]
    [InlineData("  leotsarev \r", "leotsarev")]
    [InlineData("https://joinrpg.ru/user/123", "123")]
    [InlineData("https://rating.bastilia.ru/member/leotsarev", "leotsarev")]
    [InlineData("https://rating.bastilia.ru/member/123", "123")]
    [InlineData("http://JoinRpg.ru/User/123/?tab=games#top", "123")]
    [InlineData("rating.bastilia.ru/member/leotsarev", "leotsarev")]
    [InlineData("https://rating.bastilia.ru/member/%D0%B2%D0%B0%D1%81%D1%8F", "вася")]
    public void Parse_KnownFormats(string input, string expected) => parser.Parse(input).ShouldBe(expected);

    // Ровно FormatException: у наследников JoinUserLinkEditor текст не показывает.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://vk.com/id1")]
    [InlineData("https://example.com/user/123")]
    [InlineData("https://joinrpg.ru/member/123")]
    [InlineData("https://rating.bastilia.ru/user/123")]
    [InlineData("https://joinrpg.ru/user/")]
    [InlineData("https://joinrpg.ru/user/123/edit")]
    [InlineData("ftp://joinrpg.ru/user/123")]
    [InlineData("/user/123")]
    [InlineData("//")]
    public void Parse_Unknown_ThrowsExactlyFormatException(string input)
        => Should.Throw<Exception>(() => parser.Parse(input)).GetType().ShouldBe(typeof(FormatException));

    [Fact]
    public void Parse_HostsComeFromConfiguration()
    {
        var devParser = CreateParser(mainHost: "dev.joinrpg.ru", ratingHost: "localhost:5001");

        devParser.Parse("https://dev.joinrpg.ru/user/1").ShouldBe("1");
        devParser.Parse("https://localhost:5001/member/2").ShouldBe("2");
        Should.Throw<FormatException>(() => devParser.Parse("https://joinrpg.ru/user/1"));
    }

    [Fact]
    public void ParseMany_SkipsBlankLines()
        => parser.ParseMany(["1", "", " ", "https://joinrpg.ru/user/2"]).ShouldBe(["1", "2"]);

    [Fact]
    public void ParseMany_OneBadLine_Throws()
        => Should.Throw<FormatException>(() => parser.ParseMany(["1", "https://vk.com/id1"])).Message.ShouldContain("https://vk.com/id1");

    internal static UserLinkParser CreateParser(string mainHost = "joinrpg.ru", string ratingHost = "rating.bastilia.ru")
        => new(Options.Create(new JoinRpgHostNamesOptions
        {
            MainHost = mainHost,
            IdHost = "id.joinrpg.ru",
            KogdaIgraHost = "kogda-igra.ru",
            RatingHost = ratingHost,
        }));
}
