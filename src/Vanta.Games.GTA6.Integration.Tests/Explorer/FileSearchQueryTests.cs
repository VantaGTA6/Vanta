using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Explorer;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Explorer;

public class FileSearchQueryTests
{
    sealed record F(string Name, string Kind = "file", string Format = "", long? Size = null, int? Width = null, int? Height = null,
        int? Mips = null, string Path = "", string Hash = "") : ISearchableFile;

    static readonly F Door = new("prop_door_01.ydr", "model", "ydr", 3 << 20, Path: @"levels.rpf\props");
    static readonly F Tex = new("door_diffuse", "image", "ttpf BC7 sRGB", 700_000, 2048, 1024, 12, @"textures.rpf\doors", "00ab12cd34ef5678");

    static bool M(string query, F file) => FileSearchQuery.Parse(query).Matches(file);

    [Theory]
    [InlineData("door", true, true)]
    [InlineData("DOOR ydr", true, false)]
    [InlineData("\"door_01\"", true, false)]
    [InlineData("prop*01", true, false)]
    [InlineData("door_?1", true, false)]
    [InlineData("door -diffuse", true, false)]
    [InlineData("type:model", true, false)]
    [InlineData("type:textures", false, true)]
    [InlineData("-type:image", true, false)]
    [InlineData("type:nonsense", false, false)]
    [InlineData("format:bc7", false, true)]
    [InlineData("format:\"bc7 srgb\"", false, true)]
    [InlineData("format:.ydr", true, false)]
    [InlineData("name:prop", true, false)]
    [InlineData("path:levels", true, false)]
    [InlineData("hash:0x00AB12", false, true)]
    [InlineData("size:>=1mb", true, false)]
    [InlineData("size:=3mb", true, false)]
    [InlineData("size:<1mb", false, true)]
    [InlineData("size:>2,5mb", true, false)]
    [InlineData("width:>=2048", false, true)]
    [InlineData("w:>2048", false, false)]
    [InlineData("height:<=1024", false, true)]
    [InlineData("h:1024 mips:12", false, true)]
    [InlineData("type:texture door width:>=1024 size:<1mb", false, true)]
    public void Filters(string query, bool door, bool texture)
    {
        Assert.Equal(door, M(query, Door));
        Assert.Equal(texture, M(query, Tex));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("type:")]
    [InlineData("size:>")]
    [InlineData("size:>=abc")]
    [InlineData("\"")]
    public void UnfinishedTextAsksNothing(string query) => Assert.True(FileSearchQuery.Parse(query).IsEmpty);

    [Fact]
    public void UnfinishedFilterDoesNotHideTheOtherWords()
    {
        Assert.True(M("door size:>", Door));
        Assert.False(M("window size:>", Door));
    }

    [Fact]
    public void UnknownFieldIsPartOfTheWord() => Assert.True(M("a:b", new F("data:bank")));

    [Fact]
    public void PatternCharactersAreLiteral()
    {
        Assert.False(M("a.c", new F("abc")));
        Assert.False(M("[a]*", new F("abc")));
    }

    [Theory]
    [InlineData(FileTypeAction.ViewModels, FileTypeIcon.Piece, "model")]
    [InlineData(FileTypeAction.ViewModels, FileTypeIcon.Animation, "animation")]
    [InlineData(FileTypeAction.ViewTextures, FileTypeIcon.Image, "image")]
    [InlineData(FileTypeAction.ViewAudio, FileTypeIcon.Audio, "audio")]
    [InlineData(FileTypeAction.ViewXml, FileTypeIcon.XmlFile, "metadata")]
    [InlineData(FileTypeAction.ViewHex, FileTypeIcon.File, "file")]
    public void KindComesFromTheFileType(FileTypeAction action, FileTypeIcon icon, string kind) =>
        Assert.Equal(kind, ExplorerFile.KindOf(new FileTypeInfo(".x", "X", icon, action, false, false, false)));
}
