using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticCascadeControlAuditTests
{
    [SkippableFact]
    public void ControlGeometry_AllOpaqueLodsAndExactA8()
    {
        TestEnv.RequireGame(); TestEnv.RequireDumps();
        new MaterialsIntegration{ DumpsDir=TestEnv.DumpsDir }.Register(null);
        foreach(var (name,offset,mask) in new[]{
            ("prop_am_rob_lockbox_03b",0x103fb0d010L,"_sh00"),
            ("prop_am_fence_wire_01a",0x105da68010L,"_sh06")}){
            var(s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var meshes=d.Geometries.Where(x=>x.Name.EndsWith(mask,StringComparison.Ordinal)).ToArray();
            Assert.NotEmpty(meshes);
            foreach(var mesh in meshes){
                var p=mesh.Positions;
                var lo=new System.Numerics.Vector3(p.Min(x=>x.X),p.Min(x=>x.Y),p.Min(x=>x.Z));
                var hi=new System.Numerics.Vector3(p.Max(x=>x.X),p.Max(x=>x.Y),p.Max(x=>x.Z));
                Assert.NotEmpty(mesh.Indices);
                System.Console.WriteLine($"CSM_GEOM {name} {mesh.Name} lod={mesh.LodIndex} verts={p.Length} triangles={mesh.Indices.Length/3} bounds={lo}..{hi}");
            }
            Assert.Equal(name.Contains("lockbox")?new[]{0,1,2,3}:new[]{0,1,2},meshes.Select(x=>x.LodIndex).Distinct().OrderBy(x=>x));
        }
    }

    [SkippableFact]
    public void SecondaryHashes_AllLocalArchiveMetadata()
    {
        TestEnv.RequireGame();
        var ids=new[]{0x98413178265AACF1UL,0xF0ABE4823DE743DAUL};
        int files=0,failed=0;long entries=0,textureEntries=0;
        foreach(var file in Directory.EnumerateFiles(TestEnv.GameDir,"*",SearchOption.AllDirectories).Where(p=>p.EndsWith(".rpf",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".ttpf",StringComparison.OrdinalIgnoreCase))){
            var rel=Path.GetRelativePath(TestEnv.GameDir,file);
            try{
                var arc=TestEnv.OpenArchive(rel); files++;
                var list=arc.AllEntries.OfType<Rpf9FileEntry>().ToArray();
                var tex=list.Where(x=>x.TextureInfo!=null).ToArray();
                entries+=list.Length;textureEntries+=tex.Length;
                var hits=tex.Where(x=>ids.Contains(x.TextureInfo.Hash64)).ToArray();
                foreach(var hit in hits)System.Console.WriteLine($"SECONDARY_EXACT {rel} {hit.Name} {hit.TextureInfo.Hash64:X16}");
                foreach(var e in list.Where(e=>ids.Any(id=>e.Name?.Contains(id.ToString("X16"),StringComparison.OrdinalIgnoreCase)==true)))
                    System.Console.WriteLine($"SECONDARY_NAME {rel} {e.Name}");
                System.Console.WriteLine($"ARCHIVE_COVERAGE {rel} entries={list.Length} textures={tex.Length} exact={hits.Length}");
            }catch(Exception e){failed++;System.Console.WriteLine($"ARCHIVE_BLOCKED {rel} {e.GetType().Name}: {e.Message}");}
        }
        Assert.True(files>=57);
        System.Console.WriteLine($"SECONDARY_COVERAGE files={files} failed={failed} entries={entries} textureEntries={textureEntries}");
    }
}
