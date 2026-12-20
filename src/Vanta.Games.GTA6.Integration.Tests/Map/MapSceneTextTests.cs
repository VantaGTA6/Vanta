using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapSceneTextTests
{
    private static readonly MapEditPlacement Bench = new("new:6da1dc413f0e4955a0a38fff78967e25", "levels.rpf@35a818010", "Banco da praça",
        new Vector3(-1200.5f, 300.25f, 12f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.75f), Vector3.One, false);
    private static readonly MapEditPlacement Lamp = new("levels.rpf@3629e6010#4", "packs.rpf/props.rpf@ab#lamp post", "lamp",
        new Vector3(-1197.5f, 301f, 12.5f), Quaternion.Identity, new Vector3(1f, 1f, 2f), false);

    [Fact]
    public void WriteThenParse_RoundTripsRelativeToTheAnchor()
    {
        string text = MapSceneText.Write([Bench, Lamp]);
        var document = MapSceneText.Parse(text);

        Assert.StartsWith("vanta-scene 1\n@ -1200.5 300.25 12\n", text);
        Assert.Equal(Bench.Position, document.Anchor);
        Assert.Equal(0, document.SkippedLines);
        Assert.Equal(2, document.Objects.Count);
        Assert.Equal(Vector3.Zero, document.Objects[0].Position);
        Assert.Equal(Lamp.Position - Bench.Position, document.Objects[1].Position);
        Assert.Equal(Bench.ModelId, document.Objects[0].ModelId);
        Assert.Equal("Banco da praça", document.Objects[0].Name);
        // A member name with a space survives the escaping.
        Assert.Equal("packs.rpf/props.rpf@ab#lamp post", document.Objects[1].ModelId);
        Assert.Equal(new Vector3(1f, 1f, 2f), document.Objects[1].Scale);
        Assert.True(MathF.Abs(Quaternion.Dot(Bench.Rotation, document.Objects[0].Rotation)) > 0.99999f);
    }

    [Fact]
    public void Parse_IsLineTolerant()
    {
        string text = "Olha a cena que eu montei:\r\n\r\n```\r\n  vanta-scene 1  \r\n# comentário\r\n@ 10 20 30\r\n"
            + "o levels.rpf@35a818010 1 0 0 0 0 0 1 1 1 1 Banco\r\n"
            + "lixo aqui\r\n"
            + "o levels.rpf@35a818010 1 0 0\r\n"                       // too few numbers
            + "o levels.rpf@35a818010 a b c 0 0 0 1 1 1 1\r\n"         // not numbers
            + "o ../evil 0 0 0 0 0 0 1 1 1 1\r\n"                      // invalid model id
            + "o levels.rpf@35a818010 0 0 0 0 0 0 0 1 1 1\r\n"         // zero quaternion
            + "o levels.rpf@35a818010 0 0 0 0 0 0 1 0 1 1\r\n"         // zero scale
            + "o levels.rpf@35a818010 NaN 0 0 0 0 0 1 1 1 1\r\n"       // NaN
            + "\to\tlevels.rpf@35a818010\t2 0 0 0 0 0 2 1 1 1\r\n"    // tabs, unnormalized quaternion
            + "```\r\nvaleu!";

        var document = MapSceneText.Parse(text);

        Assert.Equal(new Vector3(10f, 20f, 30f), document.Anchor);
        Assert.Equal(2, document.Objects.Count);
        Assert.Equal("Banco", document.Objects[0].Name);
        Assert.Null(document.Objects[1].Name);
        Assert.Equal(Quaternion.Identity, document.Objects[1].Rotation);
        Assert.Equal(8, document.SkippedLines); // "lixo aqui", 6 malformed object lines and "valeu!"
    }

    [Fact]
    public void Parse_WithoutAnchorKeepsAbsolutePositions()
    {
        var document = MapSceneText.Parse("vanta-scene 1\no levels.rpf@35a818010 5 6 7 0 0 0 1 1 1 1");
        Assert.Null(document.Anchor);
        Assert.Equal(new Vector3(5f, 6f, 7f), document.Objects[0].Position);
    }

    [Theory]
    [InlineData("")]
    [InlineData("o levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1")]   // no header
    [InlineData("vanta-scene 1\n# só comentário")]              // no objects
    [InlineData("vanta-scene 2\no levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1")] // newer version
    public void Parse_RejectsTextThatIsNotAScene(string text)
    {
        Assert.Throws<InvalidDataException>(() => MapSceneText.Parse(text));
    }

    [Fact]
    public void Parse_EnforcesTheSizeCaps()
    {
        var tooLong = new string('#', MapSceneText.MaxTextLength + 1);
        Assert.Throws<InvalidDataException>(() => MapSceneText.Parse("vanta-scene 1\n" + tooLong));

        var many = new StringBuilder("vanta-scene 1\n");
        for (int i = 0; i <= MapSceneText.MaxObjects; i++)
            many.Append("o levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1\n");
        Assert.Throws<InvalidDataException>(() => MapSceneText.Parse(many.ToString()));

        var longLine = "vanta-scene 1\no levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1 " + new string('x', MapSceneText.MaxLineLength)
            + "\no levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1";
        var document = MapSceneText.Parse(longLine);
        Assert.Single(document.Objects);
        Assert.Equal(1, document.SkippedLines);

        var huge = Enumerable.Repeat(Bench, MapSceneText.MaxObjects + 1).ToArray();
        Assert.Throws<InvalidDataException>(() => MapSceneText.Write(huge));
    }

    [Fact]
    public void Parse_RejectsCoordinatesFarOutsideTheMap()
    {
        var document = MapSceneText.Parse("vanta-scene 1\n@ 1e30 0 0\no levels.rpf@35a818010 0 0 0 0 0 0 1 1 1 1\no levels.rpf@35a818010 2e6 0 0 0 0 0 1 1 1 1");
        Assert.Null(document.Anchor);
        Assert.Single(document.Objects);
        Assert.Equal(2, document.SkippedLines);
    }

    [Fact]
    public void Escape_RoundTripsReservedCharacters()
    {
        foreach (string value in new[] { "a b", "50%", "tab\there", "nome\u00A0nbsp", "simples" })
        {
            string escaped = MapSceneText.Escape(value);
            Assert.DoesNotContain(' ', escaped);
            Assert.Equal(value, MapSceneText.Unescape(escaped));
        }
        Assert.Null(MapSceneText.Unescape("bad%4"));
        Assert.Null(MapSceneText.Unescape("bad%zz"));
    }
}
