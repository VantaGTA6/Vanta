using System;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapBatchRegionsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("vanta-map-batches-");

    [Fact]
    public void RegionalBatchesPreserveLocalOffsetsAndCoexistWithBaseDump()
    {
        var dump = new MapDump(_root.FullName);
        string main = Path.GetDirectoryName(dump.BatchesPath)!;
        string region = Path.Combine(dump.BatchRegionsPath, "another-district");
        WriteBundle(main, 10f, 20f);
        WriteBundle(region, 200f, 300f);

        string incomplete = Path.Combine(dump.BatchRegionsPath, "incomplete");
        Directory.CreateDirectory(incomplete);
        File.Copy(dump.BatchesPath, Path.Combine(incomplete, "batches.jsonl"));

        Assert.Equal(6, dump.ReadBatches().Count());
        var batches = dump.ReadBatches(requireData: true).ToArray();
        Assert.Collection(batches,
            b => Assert.Equal(10f, Assert.Single(dump.ReadProps(b)).Position.X),
            b => Assert.Equal(20f, Assert.Single(dump.ReadGrass(b)).Position.X),
            b => Assert.Equal(200f, Assert.Single(dump.ReadProps(b)).Position.X),
            b => Assert.Equal(300f, Assert.Single(dump.ReadGrass(b)).Position.X));
        Assert.All(batches, b => Assert.Equal(0, b.First));
    }

    [Fact]
    public void GrassSourceDataIsOptionalAndUsesTheBundleLocalOffset()
    {
        var dump = new MapDump(_root.FullName);
        string main = Path.GetDirectoryName(dump.BatchesPath)!;
        string region = Path.Combine(dump.BatchRegionsPath, "source-grass");
        WriteBundle(main, 10f, 20f);
        WriteBundle(region, 200f, 300f);
        string regionData = Path.Combine(region, "batch_grass.bin");
        using (var stream = new BinaryWriter(File.Open(regionData, FileMode.Append)))
        {
            stream.Write(301f);
            stream.Write(new byte[16]);
        }
        File.AppendAllLines(Path.Combine(region, "batches.jsonl"),
            ["""{"kind":"grass","first":1,"count":1,"has_grass_aux":true}"""]);
        string regionalAux = Path.Combine(region, "batch_grass_aux.bin");
        File.WriteAllBytes(regionalAux, [0, 0, 0, 60, 201, 1]);
        File.WriteAllBytes(Path.Combine(main, "batch_grass_aux.bin"), [7, 7, 7]);

        var batches = dump.ReadBatches(requireData: true).Where(b => b.Kind == "grass").ToArray();
        Assert.Null(Assert.Single(dump.ReadGrass(batches[0])).SourceData);
        Assert.Null(Assert.Single(dump.ReadGrass(batches[1])).SourceData);
        var grass = Assert.Single(dump.ReadGrass(batches[2]));
        Assert.Equal(301f, grass.Position.X);
        Assert.Equal(((byte)60, (ushort)457), grass.SourceData!.Value);

        File.WriteAllBytes(regionalAux, [0, 0, 0, 60, 201]);
        grass = Assert.Single(dump.ReadGrass(batches[2]));
        Assert.Equal(301f, grass.Position.X);
        Assert.Null(grass.SourceData);
    }

    private static void WriteBundle(string directory, float propX, float grassX)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllLines(Path.Combine(directory, "batches.jsonl"),
        [
            """{"kind":"prop","first":0,"count":1}""",
            """{"kind":"grass","first":0,"count":1}"""
        ]);
        using var props = new BinaryWriter(File.Create(Path.Combine(directory, "batch_props.bin")));
        props.Write(propX);
        props.Write(new byte[40]);
        using var grass = new BinaryWriter(File.Create(Path.Combine(directory, "batch_grass.bin")));
        grass.Write(grassX);
        grass.Write(new byte[16]);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
