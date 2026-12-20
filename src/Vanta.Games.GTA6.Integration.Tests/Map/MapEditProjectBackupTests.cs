using System;
using System.IO;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapEditProjectBackupTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("vanta-map-bak-").FullName;
    private string ProjectPath => Path.Combine(_directory, "meu.vanta-map.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static MapEditPlacement Placement(float x) => new("new:6da1dc413f0e4955a0a38fff78967e25", "levels.rpf@35a818010", "Placa",
        new Vector3(x, 0f, 0f), Quaternion.Identity, Vector3.One, false);

    [Fact]
    public void FirstSaveWritesNoBackup()
    {
        MapEditProject.Save(ProjectPath, [Placement(1f)]);
        Assert.False(File.Exists(MapEditProject.BackupPath(ProjectPath)));
    }

    [Fact]
    public void EachSaveKeepsThePreviousVersionAsBak()
    {
        MapEditProject.Save(ProjectPath, [Placement(1f)]);
        MapEditProject.Save(ProjectPath, [Placement(2f)]);
        string backup = MapEditProject.BackupPath(ProjectPath);
        Assert.Equal(ProjectPath + ".bak", backup);
        Assert.Equal(1f, MapEditProject.Load(backup)[0].Position.X);
        Assert.Equal(2f, MapEditProject.Load(ProjectPath)[0].Position.X);

        MapEditProject.Save(ProjectPath, [Placement(3f)]);
        Assert.Equal(2f, MapEditProject.Load(backup)[0].Position.X);
        Assert.Equal(2, Directory.GetFiles(_directory).Length); // no temporary files left behind
    }

    [Fact]
    public void BackupIsWrittenWhileAReaderHoldsTheProject()
    {
        MapEditProject.Save(ProjectPath, [Placement(1f)]);
        using (new FileStream(ProjectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            MapEditProject.Save(ProjectPath, [Placement(2f)]);
        Assert.Equal(1f, MapEditProject.Load(MapEditProject.BackupPath(ProjectPath))[0].Position.X);
    }
}
