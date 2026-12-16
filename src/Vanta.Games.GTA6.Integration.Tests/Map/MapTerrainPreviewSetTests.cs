using System;
using System.IO;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapTerrainPreviewSetTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("vanta-terrain-project-").FullName;

    private string Terrain(string name)
    {
        string path = Path.Combine(_directory, name + ".vanta-terrain.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            Version=1, Name=name, WorldMin=new[]{-1f,-1f}, WorldMax=new[]{1f,1f},
            Elevation=.2f, BaseColor=new[]{.2f,.3f,.4f,1f}, Columns=1, Rows=1, PageSize=1,
            DemandRadius=3f, ResidentLimit=1, RequestsPerFrame=1, MaxInFlight=1, FeedbackResolution=0,
            Pages=new[] { new { X=0,Y=0,Opacity=1f,Rgba=new byte[]{240,130,20,255} } }
        }));
        return path;
    }

    [Fact]
    public void AddSaveClearAndReopenRestoresAssociationAndDirtyState()
    {
        var level = new Level();
        var set = new MapTerrainPreviewSet(level);
        var shader = new DefaultShader();
        var first = Terrain("primeiro");
        var second = Terrain("segundo");
        string project = Path.Combine(_directory, "mine.vanta-map.json");
        try
        {
            Assert.False(set.IsDirty);
            set.Add(first, AuthoredTerrainDocument.Load(first), shader);
            var oldEntity = Assert.Single(level.Entities);
            Assert.True(oldEntity.EditorLocked);
            Assert.True(set.IsDirty);
            Assert.Throws<InvalidOperationException>(() => set.Add(first, AuthoredTerrainDocument.Load(first), shader));
            Assert.Same(oldEntity, Assert.Single(level.Entities));
            set.Add(second, AuthoredTerrainDocument.Load(second), shader);
            MapEditProject.Save(project, [], set.Paths);
            set.MarkSaved();
            Assert.False(set.IsDirty);
            Assert.Equal(2, set.Clear());
            Assert.True(set.IsDirty);
            Assert.Empty(level.Entities);
            Assert.Equal(0, level.RenderData.AuthoredTerrainReservedTextureBytes);

            set.Replace(MapEditProject.LoadComplete(project).TerrainPreviewPaths, shader);
            Assert.Equal(new[]{first, second}, set.Paths);
            Assert.Equal(2, level.Entities.Count);
            Assert.All(level.Entities, entity => Assert.True(entity.EditorLocked));
            Assert.False(set.IsDirty);

            set.Replace([], shader);
            Assert.Empty(set.Paths);
            Assert.Empty(level.Entities);
            Assert.False(set.IsDirty);
        }
        finally { level.Dispose(); }
    }

    [Fact]
    public void InvalidDocumentOrFailedStagingPreservesPriorPreviewAndSavedState()
    {
        var level = new Level();
        var set = new MapTerrainPreviewSet(level);
        var shader = new DefaultShader();
        var old = Terrain("old");
        var next = Terrain("next");
        var overflow = Terrain("overflow");
        try
        {
            set.Add(old, AuthoredTerrainDocument.Load(old), shader);
            set.MarkSaved();
            var entity = Assert.Single(level.Entities);
            long before = level.RenderData.AuthoredTerrainReservedTextureBytes;
            Assert.True(before > 0);
            level.RenderData.AuthoredTerrainTextureBudgetBytes = 2 * before;
            Assert.Throws<InvalidOperationException>(() => set.Replace([next, overflow], shader));
            Assert.False(set.IsDirty);
            Assert.Equal(old, Assert.Single(set.Paths));
            Assert.Same(entity, Assert.Single(level.Entities));
            Assert.Equal(before, level.RenderData.AuthoredTerrainReservedTextureBytes);
            File.WriteAllText(overflow, "{}");
            Assert.Throws<InvalidDataException>(() => set.Replace([next, overflow], shader));
            Assert.Same(entity, Assert.Single(level.Entities));
            Assert.Throws<FileNotFoundException>(() => set.Replace([Path.Combine(_directory, "missing.vanta-terrain.json")], shader));
            Assert.Same(entity, Assert.Single(level.Entities));
            Assert.Equal(before, level.RenderData.AuthoredTerrainReservedTextureBytes);
            set.Replace([next], shader);
            Assert.Equal(next, Assert.Single(set.Paths));
            Assert.NotSame(entity, Assert.Single(level.Entities));
            Assert.False(set.IsDirty);
            Assert.Equal(before, level.RenderData.AuthoredTerrainReservedTextureBytes);
        }
        finally { level.Dispose(); }
    }

    public void Dispose() => Directory.Delete(_directory, true);
}
