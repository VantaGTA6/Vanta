#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Vanta.Games.GTA6.Integration.Meta;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Meta;

/// <summary>RBF0 binary XML to XML, on files built in the test (adapted from OpenSix's RbfFileTests, GPL-3.0).</summary>
public class RbfFileTests
{
    [Fact]
    public void ReadsElementsAttributesAndDataBlocks()
    {
        var root = XDocument.Parse(RbfFile.ToXml(BuildCutscene(24, ready: false, "001", 2f))).Root!;
        Assert.Equal("Cutscene", root.Name.LocalName);
        Assert.Equal("24", (string?)root.Attribute("frame"));
        Assert.Equal("false", (string?)root.Attribute("ready"));
        Assert.Equal("001", (string?)root.Attribute("value"));
        var position = root.Element("position")!;
        Assert.Equal("float_array", (string?)position.Attribute("content"));
        var values = position.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, values.Length);
        Assert.Equal(2f, float.Parse(values[1], System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RejectsWhatIsNotRbf()
    {
        Assert.False(RbfFile.IsRbf("PSIN"u8));
        Assert.Throws<InvalidDataException>(() => RbfFile.ToXml(Encoding.ASCII.GetBytes("<xml/>")));
    }

    // GTA VI's variant: FB FF and a version after the magic, 64-bit integers and doubles, vector2_array data.
    [Fact]
    public void ReadsTheGta6VariantWithWideScalars()
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write("RBF0"u8);
        writer.Write((ushort)0xFFFB);
        writer.Write((ushort)1);
        WriteNamedId(writer, 0x0000, "Material");
        writer.Write(0u);
        writer.Write((ushort)0);
        WriteNamedId(writer, 0x1001, "Average");
        writer.Write(-5L);
        WriteNamedId(writer, 0x4002, "Thickness");
        writer.Write(0.001);
        WriteNamedId(writer, 0x5003, "Color0");
        writer.Write(0.25f);
        writer.Write(0.5f);
        writer.Write(1f);
        WriteNamedId(writer, 0x0004, "Curve");
        writer.Write(0u);
        writer.Write((ushort)1);
        WriteNamedId(writer, 0x6005, "content");
        WriteAnsi(writer, "vector2_array");
        writer.Write((ushort)0xFFFD);
        writer.Write(16);
        foreach (float value in new[] { 0f, 0f, 1f, 0.5f })
            writer.Write(value);
        writer.Write((ushort)0xFFFF);
        writer.Write((ushort)0xFFFF);

        var root = XDocument.Parse(RbfFile.ToXml(output.ToArray())).Root!;
        Assert.Equal("Material", root.Name.LocalName);
        Assert.Equal(-5, (long?)root.Element("Average")!.Attribute("value"));
        Assert.Equal(0.001, (double?)root.Element("Thickness")!.Attribute("value"));
        Assert.Equal(0.5f, (float?)root.Element("Color0")!.Attribute("y"));
        Assert.Equal(new[] { 0f, 0f, 1f, 0.5f }, root.Element("Curve")!.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    internal static byte[] BuildCutscene(int frame, bool ready, string value, float position)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write("RBF0"u8);
        WriteNamedId(writer, 0x0000, "Cutscene");
        writer.Write(0x12AB3400u);
        writer.Write((ushort)3);
        WriteNamedId(writer, 0x1001, "frame");
        writer.Write(frame);
        WriteNamedId(writer, ready ? (ushort)0x2002 : (ushort)0x3002, "ready");
        WriteNamedId(writer, 0x6003, "value");
        WriteAnsi(writer, value);
        WriteNamedId(writer, 0x0004, "position");
        writer.Write(0u);
        writer.Write((ushort)1);
        WriteNamedId(writer, 0x6005, "content");
        WriteAnsi(writer, "float_array");
        writer.Write((ushort)0xFFFD);
        writer.Write(8);
        writer.Write(0x30000001);
        writer.Write(position);
        writer.Write((ushort)0xFFFF);
        writer.Write((ushort)0xFFFF);
        return output.ToArray();
    }

    static void WriteNamedId(BinaryWriter writer, ushort id, string name)
    {
        writer.Write(id);
        WriteAnsi(writer, name);
    }

    static void WriteAnsi(BinaryWriter writer, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }
}
