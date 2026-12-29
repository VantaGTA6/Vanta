using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class MapProjectsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("vanta-recovery-").FullName;
    private static readonly CameraView View = new(new Vector3(1.5f, -2f, 3f), new Vector2(0.5f, -0.25f));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Recent_projects_come_back_newest_first_with_their_view()
    {
        var list = MapRecentProjects.With([], @"C:\a.vanta-map.json", View);
        list = MapRecentProjects.With(list, @"C:\b.vanta-map.json", null);
        list = MapRecentProjects.With(list, @"c:\A.vanta-map.json", null); // the same file: it moves up and keeps its view
        var read = MapRecentProjects.Read(MapRecentProjects.Write(list));
        Assert.Equal([@"c:\A.vanta-map.json", @"C:\b.vanta-map.json"], read.Select(p => p.Path));
        Assert.Equal(View, read[0].View);
        Assert.Null(read[1].View);
    }

    [Fact]
    public void The_recent_list_is_short_and_bad_text_is_an_empty_list()
    {
        var list = MapRecentProjects.Read("");
        for (int i = 0; i < 20; i++)
            list = MapRecentProjects.With(list, $"{i}.vanta-map.json", null);
        Assert.Equal(MapRecentProjects.Most, list.Count);
        Assert.Equal("19.vanta-map.json", list[0].Path);
        Assert.Empty(MapRecentProjects.Read("{ not a list"));
        Assert.Empty(MapRecentProjects.Read("[null,{\"Path\":\"\"}]"));
    }

    [Fact]
    public void Work_is_lost_work_only_after_the_app_that_kept_it_is_gone()
    {
        using var running = new MapRecovery(_folder);
        running.Write(path => File.WriteAllText(path, "copy"), @"C:\meu.vanta-map.json", View);
        Assert.Empty(MapRecovery.Find(_folder));

        running.Dispose(); // what Windows does with the lock when a process ends
        var copy = Assert.Single(MapRecovery.Find(_folder));
        Assert.Equal((running.CopyPath, @"C:\meu.vanta-map.json", (CameraView?)View), (copy.Path, copy.Project, copy.View));
        Assert.Equal("copy", File.ReadAllText(copy.Path));

        MapRecovery.Discard(copy.Path);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void Saving_leaves_nothing_to_recover()
    {
        using (var app = new MapRecovery(_folder))
        {
            app.Write(path => File.WriteAllText(path, "copy"), null, null);
            app.Clear();
        }
        Assert.Empty(MapRecovery.Find(_folder));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void A_copy_without_its_notes_is_still_offered()
    {
        File.WriteAllText(Path.Combine(_folder, "x.vanta-map.json"), "copy");
        var copy = Assert.Single(MapRecovery.Find(_folder));
        Assert.Null(copy.Project);
        Assert.Null(copy.View);
        Assert.Empty(MapRecovery.Find(Path.Combine(_folder, "missing")));
    }
}
