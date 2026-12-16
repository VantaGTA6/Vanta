using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Collections.Generic;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class GroundHeightResourceTests
{
    [SkippableFact]
    public void RealDpmMaterials_ResolveSwitchesAndDataMaps()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var sb=new StringBuilder();
        var resources=new HashSet<ulong>();
        int count=0, active=0;
        foreach(var (name,offset) in new[]{("s11_w05_012_hd",0xf01484010L),("s11_w05_013_hd",0xf0157d010L),("s02_w01_016_hd",0xd37492010L)})
        {
            var (v,p)=arc.LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
            foreach(var (index,record) in d.ShaderRecords.Where(x=>x.Value.EffectHash==0x0ad54cb9u))
            {
                Assert.True(d.FourLayerHeight.TryGetValue(index,out var h),$"{name} shader {index}: height constants");
                var bindings=LayeredMaterialBindings.Resolve(MaterialsIntegration.Db.Find(record.EffectHash),record.ParamHashes,d.ShaderSamplers[index]);
                Assert.NotNull(bindings);
                Assert.All(bindings.Layers,l=>Assert.NotEqual(0UL,l.MaterialA));
                sb.AppendLine($"{name} sh{index}: offset={h.Offset} scale={h.Scale} softness={h.Softness} enabled={h.Enabled}");
                sb.AppendLine("  data: "+string.Join(", ",bindings.Layers.Select(l=>l.MaterialA.ToString("X16"))));
                count++;
                if(h.Enabled!=Vector4.Zero){active++;foreach(var l in bindings.Layers) resources.Add(l.MaterialA);}
            }
        }
        Assert.True(count>0);
        sb.AppendLine($"Materials={count} Active={active}");
        if(resources.Count>0)
        {
            var textures=new Dictionary<ulong,Rpf9FileEntry>();
            foreach(string path in Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir,"data","ttdb"),"*.ttpf",SearchOption.AllDirectories))
            {
                var archive=TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,path));
                foreach(var e in archive.AllEntries.OfType<Rpf9FileEntry>())
                    if(e.TextureInfo?.Hash64 is ulong h && resources.Contains(h)) textures[h]=e;
            }
            foreach(var h in resources.OrderBy(x=>x))
            {
                if(!textures.TryGetValue(h,out var e)){sb.AppendLine($"{h:X16}: not indexed");continue;}
                var data=e.Archive?.ExtractFile(e);
                var t=data==null?null:DDSIO.GetTexture(data);
                sb.AppendLine($"{h:X16}: "+(t==null?"decode failed":$"{t.Format} {t.Width}x{t.Height}"));
            }
        }
        var dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","key-lento-ground"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"height-resource-audit.txt"),sb.ToString());
    }
}
