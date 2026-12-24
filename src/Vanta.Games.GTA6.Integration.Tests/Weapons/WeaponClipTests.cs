using System;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public class WeaponClipTests
{
    /// <summary>The first suggested search finds clips, and one that moves the weapon plays on the assembled weapon.</summary>
    [SkippableFact]
    public void AssembledWeapon_PlaysTheClipsOfItsFamily()
    {
        Skip.If(TestEnv.GameDir == null || !Directory.Exists(TestEnv.GameDir), "no game folder");
        var old = Rpf9File.TocProvider;
        try
        {
            var fm = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
            Rpf9File.TocProvider = new ArchiveIndexTree(new[] { IndexStore.Folder }, null);
            fm.InitArchives(Directory.GetFiles(TestEnv.GameDir, "*.*", SearchOption.AllDirectories));
            fm.InitArchivesComplete();
            var weapons = (IWeaponProvider)fm;
            Skip.If(weapons.WeaponsUnavailableReason != null, weapons.WeaponsUnavailableReason);
            var clips = (INativeClipProvider)fm;
            var session = weapons.OpenWeapon("w_ar_duke_01");
            var found = clips.ListClipDictionaries().Where(d => (d.Name ?? "").Contains(session.ClipHints[0], StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.NotEmpty(found);
            var dictionary = found.First(d => d.Name.Contains("carbine_01@racking", StringComparison.OrdinalIgnoreCase));
            var pack = session.Build().Pack;
            var clip = clips.ReadClipDictionary(dictionary).Clips.First(c => c.Name.Contains("w_rack"));
            Assert.NotNull(clips.CreateNativePreview(dictionary, clip.Index, pack, pack.Piece).Clip);
            Assert.Contains(pack.Piece.AllModels.SelectMany(m => m.Meshes), m => m.IsSkin);
        }
        finally { Rpf9File.TocProvider = old; }
    }
}
