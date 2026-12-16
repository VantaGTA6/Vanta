using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

/// <summary>Read-only, reproducible audit of actual assets around the house.</summary>
public class JasonPropMaterialAuditTests
{
    [SkippableFact]
    public void LocalProps_DecodeAndReportMaterialResources()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Shader bindings absent.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var levels = TestEnv.OpenArchive("levels.rpf");
        var assets = new (string Name,long Offset)[] {
            ("prop_am_tank_reptile_01b",0x10107e5010L),
            ("prop_am_punching_bag_01a",0x1048686010L),
            ("prop_am_punching_bag_yardsale_01a",0x10486dc010L),
            ("prop_am_door_res_01a_l",0x1007f93010L),
            ("prop_am_roadcone_02a",0x105a5ef010L),
            ("prop_am_roadcone_02b",0x105a5fb010L),
            ("prop_am_roadcone_02c",0x105a603010L),
            ("prop_am_roadcone_light_01a",0x105a621010L)
        };
        var textures = new Dictionary<ulong,Rpf9FileEntry>();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir,"data","ttdb"),"*.ttpf",SearchOption.AllDirectories))
        {
            var archive = TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,path));
            foreach (var e in archive.AllEntries.OfType<Rpf9FileEntry>())
                if (e.TextureInfo?.Hash64 is ulong h && h != 0) textures[h] = e;
        }
        var sb = new StringBuilder();
        foreach (var (name,offset) in assets)
        {
            var (v,p) = levels.LoadResourceSegments(offset);
            var d = Gta6DrawableDecoder.DecodeDrawable(v,p,name);
            Assert.NotNull(d);
            Assert.NotEmpty(d.Geometries);
            sb.AppendLine($"{name} @ {offset:x}: {d.Geometries.Count} geometries");
            foreach (var g in d.Geometries.Where(g=>g.LodIndex==0))
            {
                d.ShaderRecords.TryGetValue(g.ShaderIndex,out var record);
                d.ShaderSamplers.TryGetValue(g.ShaderIndex,out var samplers);
                var fx = record == null ? null : MaterialsIntegration.Db?.Find(record.EffectHash);
                var role = Gta6ShaderResolver.ClassifyByEffect(record,samplers);
                ulong hash=role?.AlbedoHash ?? 0;
                string status="no classified albedo";
                if (hash!=0)
                {
                    if(d.EmbeddedTextures?.ContainsKey(hash)==true) status="embedded";
                    else if(textures.TryGetValue(hash,out var e))
                    {
                        var data=e.Archive?.ExtractFile(e);
                        var tex=data==null?null:DDSIO.GetTexture(data);
                        status=tex==null?"decode failed":$"decoded {tex.Width}x{tex.Height}";
                    }
                    else status="not in data/ttdb index";
                }
                sb.AppendLine($"  g{g.GeomIndex} sh{g.ShaderIndex} {fx?.Name??"unknown"} albedo={hash:X16} {status}");
                if (record?.ParamHashes != null && samplers != null)
                {
                    int pi = Array.IndexOf(record.ParamHashes, 0x2C8D7182u);
                    if (pi >= 0 && samplers.TryGetValue(pi,out ulong ph))
                    {
                        sb.AppendLine($"    tint hash={ph:X16}");
                        if (d.EmbeddedTextures?.TryGetValue(ph,out var pal)==true)
                        {
                            sb.AppendLine($"    palette {pal.Width}x{pal.Height}");
                            foreach (var group in (g.Colors0 ?? Array.Empty<uint>()).GroupBy(c=>(int)((c>>16)&255)).OrderByDescending(x=>x.Count()).Take(12))
                            {
                                int i=group.Key*4;
                                sb.AppendLine($"      idx={group.Key} n={group.Count()} rgba={(i+3<pal.Rgba.Length?Convert.ToHexString(pal.Rgba.AsSpan(i,4)):"out-of-range")}");
                            }
                        }
                        else sb.AppendLine("    palette not decoded as embedded");
                    }
                }
            }
        }
        string dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","interior-preview-live"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"prop-material-audit.txt"),sb.ToString());
    }
}
