using System;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class KeyLentoGroundAuditTests
{
    [SkippableFact]
    public void GroundMeshes_IdentifyEffectsAndBindings()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        Skip.IfNot(File.Exists(Path.Combine(TestEnv.DumpsDir,"shader_effects.json")), "Bindings missing.");
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var sb=new StringBuilder();
        foreach(var (name,offset) in new[] {("s11_w05_012_hd",0xf01484010L),("s11_w05_013_hd",0xf0157d010L)})
        {
            var (v,p)=arc.LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
            Assert.NotNull(d);
            var piece=Gta6DrawableDecoder.BuildPiece(d,_=>new Texture {Width=1024,Height=1024,Format=TextureFormat.BC7});
            foreach(var g in d.Geometries.Where(g=>g.LodIndex==0))
            {
                if(!d.ShaderRecords.TryGetValue(g.ShaderIndex,out var rec)) continue;
                var fx=MaterialsIntegration.Db?.Find(rec.EffectHash);
                if(!d.ShaderSamplers.TryGetValue(g.ShaderIndex,out var samplers)) continue;
                sb.AppendLine($"{name} g{g.GeomIndex} sh{g.ShaderIndex} {fx?.Name} bucket={g.RenderBucket:X} verts={g.Positions.Length}");
                sb.AppendLine($"  uv0={g.Uv0?.Length} uv1={g.Uv1?.Length} color0={g.Colors0?.Length} color1={g.Colors1?.Length}");
                if(d.FourLayerUv.TryGetValue(g.ShaderIndex,out var uv))
                    sb.AppendLine($"  transforms first={uv.First} second={uv.Second} selectors={uv.Selectors} fixed={uv.FixedUv1}");
                if(g.Uv0?.Length>0) sb.AppendLine($"  uv0 range {g.Uv0.Min(u=>u.X):F3}..{g.Uv0.Max(u=>u.X):F3}, {g.Uv0.Min(u=>u.Y):F3}..{g.Uv0.Max(u=>u.Y):F3}");
                if(g.Colors0?.Length>0) sb.AppendLine($"  alpha={g.Colors0.Min(c=>c>>24)}..{g.Colors0.Max(c=>c>>24)} blue={g.Colors0.Min(c=>(c>>16)&255)}..{g.Colors0.Max(c=>(c>>16)&255)}");
                if(g.Uv1?.Length>0) sb.AppendLine($"  uv1 range {g.Uv1.Min(u=>u.X):F3}..{g.Uv1.Max(u=>u.X):F3}, {g.Uv1.Min(u=>u.Y):F3}..{g.Uv1.Max(u=>u.Y):F3}");
                foreach(var s in samplers) if(s.Key>=0 && s.Key<rec.ParamHashes.Length)
                {
                    sb.AppendLine($"  {rec.ParamHashes[s.Key]:X8} = {s.Value:X16}");
                    if(rec.ParamHashes[s.Key]==0x2C8D7182u && d.EmbeddedTextures?.TryGetValue(s.Value,out var pal)==true)
                    {
                        sb.AppendLine($"    palette {pal.Width}x{pal.Height}");
                        foreach(var idx in (g.Colors0??Array.Empty<uint>()).Select(c=>(int)((c>>16)&255)).Distinct().OrderBy(c=>c).Take(16))
                            if(idx*4+3<pal.Rgba.Length) sb.AppendLine($"    idx {idx} rgba {Convert.ToHexString(pal.Rgba.AsSpan(idx*4,4))}");
                    }
                }
            }
        }
        var dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","key-lento-ground"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"mesh-audit.txt"),sb.ToString());
    }
}
