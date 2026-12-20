using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class MapSceneAuditTests
{
    private readonly ITestOutputHelper _out;
    public MapSceneAuditTests(ITestOutputHelper o) => _out = o;

    [SkippableFact]
    public void MapSceneAudit_DumpDowntownSpawn()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();

        var mapDir = Path.Combine(TestEnv.DumpsDir, "map");
        Skip.IfNot(File.Exists(Path.Combine(mapDir, "placements", "levels", "index.jsonl")), "No map dump");
        // The audit writes export\scene_audit.txt; a fresh checkout or worktree has no export folder.
        var exportDir = Path.Combine(TestEnv.RepoRoot, "export");
        Skip.IfNot(Directory.Exists(exportDir), $"No export folder at {exportDir} (create it to write the scene audit)");

        new NamesIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);
        new MaterialsIntegration { DumpsDir = TestEnv.DumpsDir }.Register(null);

        var levels = TestEnv.OpenArchive("levels.rpf");

        // Load all .ttpf texture dictionaries (fast now with lazy FixMipCounts!)
        var ttdbDir = Path.Combine(TestEnv.GameDir, "data", "ttdb");
        var texturesByHash = new Dictionary<ulong, Rpf9FileEntry>();
        foreach (var tf in Directory.EnumerateFiles(ttdbDir, "*.ttpf", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(TestEnv.GameDir, tf);
            var arc = TestEnv.OpenArchive(rel);
            if (arc.AllEntries == null) continue;
            foreach (var entry in arc.AllEntries)
            {
                if (entry is Rpf9FileEntry fe && fe.TextureInfo != null && fe.TextureInfo.Hash64 != 0)
                    texturesByHash[fe.TextureInfo.Hash64] = fe;
            }
        }

        var dump = new MapDump(mapDir);
        var streamer = new MapStreamer(dump) { RadiusCells = 3, FarLodDistance = 1200f };
        var camPos = new Vector3(-80f, -930f, 60f);
        streamer.Update(camPos);

        var sb = new StringBuilder();
        sb.AppendLine($"=== SCENE AUDIT @ {camPos} ===");
        sb.AppendLine($"Loaded MapFiles: {streamer.Files.Count}, Indexed TTPF textures: {texturesByHash.Count}");

        float cellSpan = (streamer.RadiusCells + 0.5f) * 60f;
        float maxDrawDist = 1200f;

        var byLevelTotal = new Dictionary<string, int>();
        var byLevelPass = new Dictionary<string, int>();
        var candidates = new List<(MapEntity E, float Dist, float Dist2D, bool Pass, float Eff)>();

        foreach (var mf in streamer.Files)
        {
            foreach (var e in mf.Entities)
            {
                if (e == null || !e.Render || string.IsNullOrEmpty(e.ModelId)) continue;
                string lvl = e.Lod?.Level ?? "(null)";
                byLevelTotal[lvl] = byLevelTotal.GetValueOrDefault(lvl) + 1;

                float dx = camPos.X - e.Position.X;
                float dy = camPos.Y - e.Position.Y;
                float dist2d = MathF.Sqrt(dx * dx + dy * dy);
                float dist = Vector3.Distance(camPos, e.Position);
                bool isSlod = lvl.Contains("SLOD", StringComparison.OrdinalIgnoreCase);
                bool isLod = !isSlod && lvl.Contains("LOD", StringComparison.OrdinalIgnoreCase);
                bool isOrphan = string.Equals(lvl, "ORPHAN_HD", StringComparison.OrdinalIgnoreCase);

                float baseEff = (e.Lod != null && e.Lod.EffectiveLodDist > 0f) ? e.Lod.EffectiveLodDist : 250f;
                float effLodDist = MathF.Min(baseEff, maxDrawDist);

                bool pass = true;
                if (isOrphan)
                {
                    if (dist2d > effLodDist) pass = false;
                }
                else if (isLod || isSlod)
                {
                    if (dist > effLodDist) pass = false;
                    float childDist = e.Lod?.ChildLodDist ?? 0f;
                    if (isSlod)
                    {
                        if (childDist > 0f && dist < childDist * 0.78f) pass = false;
                    }
                    else
                    {
                        if (childDist > 0f && dist2d < cellSpan && dist < childDist * 0.90f) pass = false;
                    }
                }
                else
                {
                    float evalDist = MathF.Min(dist, MathF.Max(dist2d, dist * 0.65f));
                    if (evalDist > effLodDist) pass = false;
                }

                if (pass) byLevelPass[lvl] = byLevelPass.GetValueOrDefault(lvl) + 1;

                // Collect major buildings/roads near spawn (HD or LOD with Eff >= 120m and dist2d < 220m)
                if (dist2d < 220f && (baseEff >= 120f || (e.Name != null && (e.Name.Contains("bk_04") || e.Name.Contains("road") || e.Name.Contains("park") || e.Name.Contains("bk_04_building_02")))))
                    candidates.Add((e, dist, dist2d, pass, effLodDist));
            }
        }

        sb.AppendLine("--- Entity counts by LOD level (pass / total) ---");
        foreach (var kv in byLevelTotal.OrderByDescending(k => k.Value))
            sb.AppendLine($"  {kv.Key,-12}: {byLevelPass.GetValueOrDefault(kv.Key),6} / {kv.Value,6}");

        // Inspect 30 closest HD/ORPHAN_HD passing models (prioritizing bk_04_building_02 facades & major shells) + 15 major LOD/SLOD models
        var seenModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toInspect = new List<(MapEntity E, float Dist, float Dist2D, bool Pass, float Eff)>();
        foreach (var c in candidates.Where(x => x.Pass && x.E.Name != null && x.E.Name.Contains("bk_04_building_02", StringComparison.OrdinalIgnoreCase) && (x.E.Lod?.Level == "HD" || x.E.Lod?.Level == "ORPHAN_HD")).OrderBy(x => x.Dist2D))
        {
            if (seenModels.Add(c.E.ModelId))
            {
                toInspect.Add(c);
                if (toInspect.Count >= 8) break;
            }
        }
        foreach (var c in candidates.Where(x => x.Pass && (x.E.Lod?.Level == "HD" || x.E.Lod?.Level == "ORPHAN_HD")).OrderByDescending(x => x.Eff).ThenBy(x => x.Dist2D))
        {
            if (seenModels.Add(c.E.ModelId))
            {
                toInspect.Add(c);
                if (toInspect.Count >= 30) break;
            }
        }
        foreach (var c in candidates.Where(x => x.E.Lod?.Level != null && x.E.Lod.Level.Contains("LOD")).OrderBy(x => x.Dist2D))
        {
            if (seenModels.Add(c.E.ModelId))
            {
                toInspect.Add(c);
                if (toInspect.Count >= 45) break;
            }
        }

        int texTried = 0, texOk = 0, texNullExtract = 0, texNullDds = 0;
        var texCache = new Dictionary<ulong, Texture>();
        var texFailed = new List<string>();
        Texture ResolveTex(ulong h)
        {
            if (h == 0) return null;
            if (texCache.TryGetValue(h, out var cached)) return cached;
            texTried++;
            if (!texturesByHash.TryGetValue(h, out var fe))
            {
                texFailed.Add($"0x{h:X16}: not_in_texturesByHash");
                texCache[h] = null;
                return null;
            }
            var ti = fe.TextureInfo;
            var dds = fe.Archive?.ExtractFile(fe);
            if (dds == null || dds.Length < 148)
            {
                texNullExtract++;
                uint dxgi = (ti.FormatCode >> 3) & 0x7Fu;
                texFailed.Add($"0x{h:X16}: nullExtract fmt=0x{ti.FormatCode:X3}(dxgi={dxgi}) {ti.Width}x{ti.Height} tm={ti.TileMode} mips={ti.EffectiveMipCount}/{ti.MipCount} kind={ti.ResourceKind} gap={ti.VirtGap} arc={fe.Archive?.Name}");
                texCache[h] = null;
                return null;
            }
            Texture t = null;
            try { t = Vanta.Core.Utilities.DDSIO.GetTexture(dds); } catch { }
            if (t == null)
            {
                texNullDds++;
                uint dxgi = (ti.FormatCode >> 3) & 0x7Fu;
                texFailed.Add($"0x{h:X16}: nullDds fmt=0x{ti.FormatCode:X3}(dxgi={dxgi}) {ti.Width}x{ti.Height} tm={ti.TileMode} ddsLen={dds.Length}");
            }
            else texOk++;
            texCache[h] = t;
            return t;
        }

        sb.AppendLine();
        sb.AppendLine("--- Top 45 nearby major HD/LOD models (dist2d < 220m) ---");
        var dictCache = new Dictionary<string, (byte[] D1, byte[] D2, Dictionary<string, int> M)>(StringComparer.OrdinalIgnoreCase);

        foreach (var (e, dist, dist2d, pass, eff) in toInspect)
        {
            GTA6MapFileCache.TryParseModelId(e.ModelId, out var arcName, out var off, out var member);
            if (!string.Equals(arcName, "levels.rpf", StringComparison.OrdinalIgnoreCase)) continue;

            byte[] d1, d2;
            Dictionary<string, int> dictM = null;
            if (!string.IsNullOrEmpty(member))
            {
                var dk = $"{arcName}@{off:x}";
                if (!dictCache.TryGetValue(dk, out var cd))
                {
                    var segs = levels.LoadResourceSegments(off);
                    var m = segs.VirtualData.Length > 0 ? Gta6DrawableDecoder.FindDictionaryMembers(segs.VirtualData) : new Dictionary<string, int>();
                    cd = (segs.VirtualData, segs.PhysicalData, m);
                    dictCache[dk] = cd;
                }
                (d1, d2, dictM) = cd;
            }
            else
            {
                (d1, d2) = levels.LoadResourceSegments(off);
            }

            var dr = Gta6DrawableDecoder.DecodeDrawable(d1, d2, e.Name ?? e.ModelId, member, dictM);
            Piece piece = dr != null ? Gta6DrawableDecoder.BuildPiece(dr, ResolveTex, texturesByHash) : null;
            int meshCount = piece?.AllModels?.Sum(m => m?.Meshes?.Length ?? 0) ?? 0;

            sb.AppendLine($"MODEL {e.Name} [{e.ModelId}] lvl={e.Lod?.Level} pass={pass} d2d={dist2d:F0}m eff={eff:F0}m child={e.Lod?.ChildLodDist:F0}m | d1={d1.Length} d2={d2.Length} | layout={dr?.LayoutKind ?? "NULL"} geoms={dr?.Geometries.Count ?? 0} -> meshes={meshCount} embTex={dr?.EmbeddedTextures?.Count ?? 0}");

            if (dr != null && (meshCount < dr.Geometries.Count || pass || (e.Name != null && (e.Name.Contains("park") || e.Name.Contains("bk_04_high") || e.Name.Contains("road") || e.Name.Contains("bk_04_building_02")))))
            {
                foreach (var g in dr.Geometries.Take(8))
                {
                    dr.ShaderRecords.TryGetValue(g.ShaderIndex, out var srec);
                    var fx = srec != null ? MaterialsIntegration.Db?.Find(srec.EffectHash) : null;
                    string fxName = fx?.Name ?? $"0x{(srec?.EffectHash ?? 0):X8}";
                    dr.ShaderSamplers.TryGetValue(g.ShaderIndex, out var samp);
                    var byEff = Gta6ShaderResolver.ClassifyByEffect(srec, samp);
                    ulong albH = byEff?.AlbedoHash ?? 0;
                    string albFmt = "-";
                    if (albH != 0 && texturesByHash.TryGetValue(albH, out var ae) && ae.TextureInfo != null)
                        albFmt = $"{Gta6TextureDecoder.LookupFormat(ae.TextureInfo.FormatCode, 0, ae.TextureInfo.Width, ae.TextureInfo.Height).Kind}({ae.TextureInfo.Width}x{ae.TextureInfo.Height},tm={ae.TextureInfo.TileMode})";
                    bool albOk = albH != 0 && ResolveTex(albH) != null;

                    string palInfo = "-";
                    if (srec?.ParamHashes != null && samp != null && dr.EmbeddedTextures != null)
                    {
                        for (int pi = 0; pi < srec.ParamHashes.Length; pi++)
                        {
                            if (srec.ParamHashes[pi] == 0x2C8D7182u && samp.TryGetValue(pi, out ulong ph) && dr.EmbeddedTextures.TryGetValue(ph, out var pal))
                            {
                                var p0 = pal.Rgba.Length >= 4 ? $"({pal.Rgba[0]},{pal.Rgba[1]},{pal.Rgba[2]},{pal.Rgba[3]})" : "";
                                var p1 = pal.Rgba.Length >= 8 ? $"({pal.Rgba[4]},{pal.Rgba[5]},{pal.Rgba[6]},{pal.Rgba[7]})" : "";
                                uint c0 = g.Colors0 != null && g.Colors0.Length > 0 ? g.Colors0[0] : 0u;
                                palInfo = $"PAL({pal.Width}x{pal.Height} p0={p0} p1={p1} c0=0x{c0:X8})";
                                break;
                            }
                        }
                    }

                    sb.AppendLine($"    g{g.GeomIndex} L{g.LodIndex} sh={g.ShaderIndex} bkt=0x{g.RenderBucket:X2} fx={fxName} alb=0x{albH:X16}({albFmt},ok={albOk}) {palInfo} vc={g.Positions.Length}");
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine($"--- Texture Decode Summary: tried={texTried}, ok={texOk}, nullExtract={texNullExtract}, nullDds={texNullDds} ---");
        if (texFailed.Count > 0)
        {
            sb.AppendLine($"--- Failed Textures ({texFailed.Count}) ---");
            foreach (var f in texFailed.Take(40))
                sb.AppendLine("  " + f);
        }

        var outPath = Path.Combine(exportDir, "scene_audit.txt");
        File.WriteAllText(outPath, sb.ToString());
        _out.WriteLine($"Wrote {outPath} ({sb.Length} chars)");
        _out.WriteLine($"Textures: tried={texTried}, ok={texOk}, nullExtract={texNullExtract}, nullDds={texNullDds}");
    }
}
