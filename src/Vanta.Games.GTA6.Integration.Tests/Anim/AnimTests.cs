using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Toc;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>
/// Feature 05: leitor de crClipDictionary contra o SixNG (9a248114) rodando no mesmo arquivo.
/// As referencias em Data\ saem de Data\animref (exemplo Rust que chama sixng_core::anim, a mesma funcao do `sixng clips`).
/// </summary>
[Trait("Category", "Anim")]
public class AnimTests
{
    readonly ITestOutputHelper _out;
    public AnimTests(ITestOutputHelper o) => _out = o;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);
    static string AnimRpf => Path.Combine(TestEnv.GameDir, "anim.rpf");

    static long OffsetOf(string id) => Convert.ToInt64(id[(id.IndexOf('@') + 1)..], 16);

    static ClipDictionary Load(string id)
    {
        TestEnv.RequireGame();
        Skip.IfNot(File.Exists(AnimRpf), "anim.rpf ausente");
        return ClipDictionaryLoader.Load(AnimRpf, OffsetOf(id));
    }

    // ---- sem jogo: dados sinteticos (portados dos testes de anim.rs) ----

    static Animation Ramp(uint hash, int frames, float duration, float baseVal)
    {
        float dt = duration / (frames - 1);
        var rot = new AnimTrack { Bone = 7, Kind = TrackKind.Rotation, Value = TrackValueType.Quaternion };
        var mv = new AnimTrack { Bone = 0, Kind = TrackKind.MoverTranslation, Value = TrackValueType.Vector3 };
        for (int f = 0; f < frames; f++)
        {
            rot.Frames.Add(new[] { baseVal + f * dt, 0f, 0f, 1f });
            mv.Frames.Add(new[] { baseVal + f * dt, 0f, 0f, 0f });
        }
        return new Animation { Hash = hash, Name = $"a{hash}", Frames = frames, Duration = duration, Tracks = { rot, mv } };
    }

    [Fact]
    public void Mover_IsMeasuredFromClipStart()
    {
        float h = 1f / MathF.Sqrt(2f);
        var m = new List<ClipTrack>
        {
            new() { Kind = TrackKind.MoverTranslation, Times = { 0, 1, 2 }, Values = { new[] { -2f, 0, 0, 0 }, new[] { -3f, 0, 0, 0 }, new[] { -4f, 0, 0, 0 } } },
            new() { Kind = TrackKind.MoverRotation, Times = { 0, 2 }, Values = { new[] { 0f, 0, h, h }, new[] { 0f, 0, h, h } } },
        };
        var (p, q) = ClipSampling.MoverAt(m, 1.5f);
        Assert.True(MathF.Abs(p[0]) < 1e-5f && MathF.Abs(p[1] - 1.5f) < 1e-5f && MathF.Abs(p[2]) < 1e-5f, string.Join(",", p));
        Assert.True(MathF.Abs(q[2]) < 1e-5f && MathF.Abs(q[3] - 1f) < 1e-5f, string.Join(",", q));
        var (p0, q0) = ClipSampling.MoverAt(new List<ClipTrack>(), 1f);
        Assert.Equal(new float[] { 0, 0, 0 }, p0);
        Assert.Equal(new float[] { 0, 0, 0, 1 }, q0);
    }

    [Fact]
    public void Sections_JoinIntoOneTimeLine()
    {
        var pending = new List<PendingWindow>
        {
            new() { Animation = 10, Start = 2f, End = 3f, Rate = 1f, Offset = 0f },
            new() { Animation = 11, Start = 0f, End = 1f, Rate = 1f, Offset = 1f },
        };
        var d = new ClipDictionary { Name = "cin@s", Clips = { new Clip { Hash = 1, Kind = 1, Name = "pack:/lucia.clip", Duration = 2f, Pending = pending, Sections = 2 } } };
        Assert.Empty(ClipSampling.GetClipTracks(d, d.Clips[0]));
        var s1 = new ClipDictionary { Name = "cin@s-1", Animations = { Ramp(10, 31, 3f, 0f) } };
        var s2 = new ClipDictionary { Name = "cin@s-2", Animations = { Ramp(11, 11, 1f, 3f), Ramp(12, 2, 1f, 9f) } };
        Assert.Equal(2, d.Join(new[] { s1, s2 }));
        var c = d.Clips[0];
        Assert.Empty(c.Pending);
        var tr = ClipSampling.GetClipTracks(d, c);
        Assert.Single(tr);
        var t = tr[0];
        Assert.Equal(21, t.Times.Count); // 11 chaves da secao 1 e 10 da 2 (a primeira e a fronteira compartilhada)
        Assert.True(MathF.Abs(t.Times[0]) < 1e-5f && MathF.Abs(t.Times[20] - 2f) < 1e-5f);
        for (int i = 0; i < t.Times.Count; i++) Assert.True(MathF.Abs(t.Values[i][0] - (t.Times[i] + 2f)) < 1e-4f);
        var mv = ClipSampling.GetClipMover(d, c);
        Assert.Single(mv);
        Assert.True(MathF.Abs(mv[0].Values[20][0] - 4f) < 1e-4f);
    }

    [Fact]
    public void ShortName_StripsPackAndSuffix()
    {
        Assert.Equal("walk", new Clip { Name = "pack:/walk.clip" }.ShortName);
        Assert.Equal("a", new Clip { Name = "a" }.ShortName);
        Assert.Equal("clip_0000abcd", new Clip { Name = "clip_0000abcd" }.ShortName);
    }

    // ---- contra o jogo ----

    /// <summary>451 dicionarios (1 a cada 150 da lista do SixNG + 40 da Lucia): contagens iguais as do SixNG.</summary>
    [SkippableFact]
    public void Census_MatchesSixng()
    {
        TestEnv.RequireGame();
        int n = 0, withClips = 0, withFrames = 0;
        long totClips = 0, totAnims = 0, totFrames = 0;
        var bad = new List<string>();
        foreach (var line in File.ReadLines(Path.Combine(DataDir(), "census.jsonl")))
        {
            using var j = JsonDocument.Parse(line);
            var r = j.RootElement;
            string id = r.GetProperty("id").GetString()!;
            Assert.False(r.TryGetProperty("error", out _), $"SixNG falhou em {id}; a referencia deveria ter 0 erros");
            ClipDictionary d;
            try { d = Load(id); }
            catch (Exception e) { bad.Add($"{id}: {e.Message}"); continue; }
            int tracks = 0, bones = 0, bindings = 0, pending = 0;
            double dur = 0;
            foreach (var c in d.Clips)
            {
                var all = ClipSampling.AllTracks(d, c);
                tracks += all.Count;
                bones += all.Where(t => t.Bone != 0).Select(t => t.Bone).Distinct().Count();
                bindings += c.Bindings.Count;
                pending += c.Pending.Count;
                dur += c.Duration;
            }
            int frames = d.Animations.Sum(a => a.Frames);
            void Chk(string what, double exp, double act) { if (exp != act) bad.Add($"{id} {what}: SixNG {exp}, C# {act}"); }
            if (d.Name != r.GetProperty("name").GetString()) bad.Add($"{id} name: {r.GetProperty("name").GetString()} vs {d.Name}");
            Chk("clips", r.GetProperty("clips").GetInt32(), d.Clips.Count);
            Chk("animations", r.GetProperty("animations").GetInt32(), d.Animations.Count);
            Chk("anim_frames", r.GetProperty("anim_frames").GetInt32(), frames);
            Chk("tracks", r.GetProperty("tracks").GetInt32(), tracks);
            Chk("bones", r.GetProperty("bones").GetInt32(), bones);
            Chk("bindings", r.GetProperty("bindings").GetInt32(), bindings);
            Chk("pending", r.GetProperty("pending").GetInt32(), pending);
            // a soma das duracoes vem de f32 somados em f64 no Rust; aqui o mesmo (Duration e float)
            Chk("duration_sum", r.GetProperty("duration_sum").GetDouble(), dur);
            n++;
            totClips += d.Clips.Count; totAnims += d.Animations.Count; totFrames += frames;
            if (d.Clips.Count > 0) withClips++;
            if (frames > 0) withFrames++;
        }
        _out.WriteLine($"dicionarios={n} com_clipes={withClips} com_frames={withFrames} clipes={totClips} animacoes={totAnims} frames={totFrames} divergencias={bad.Count}");
        foreach (var b in bad.Take(20)) _out.WriteLine(b);
        Assert.Empty(bad);
        Assert.True(n >= 400);
        Assert.True(withFrames > 100, "a amostra deve incluir dicionarios com frames decodificados");
    }

    static float F(JsonElement e) => (float)e.GetDouble();

    static void AssertVec(JsonElement exp, float[] act, string what)
    {
        if (exp.ValueKind == JsonValueKind.Null) { Assert.Null(act); return; }
        Assert.NotNull(act);
        for (int i = 0; i < 4; i++) Assert.True(BitConverter.SingleToInt32Bits(F(exp[i])) == BitConverter.SingleToInt32Bits(act[i]), $"{what}[{i}]: SixNG {F(exp[i])}, C# {act[i]}");
    }

    /// <summary>Clipes, janelas, animacoes e valores de frame (bit a bit) de 4 dicionarios da Lucia, contra o SixNG.</summary>
    [SkippableTheory]
    [InlineData("anim.rpf@6f548010")] // gameplay@ai_combat@lucia@unarmed@base@standing@hold@walk@stance_n@crossing (1 clipe, 3 animacoes)
    [InlineData("anim.rpf@6f530010")] // ...@hold@idle@stance_lw
    [InlineData("anim.rpf@6732c010")] // face@face_human@lucia@faceposes (11 clipes)
    [InlineData("anim.rpf@6734b010")] // face@face_human@lucia@moods@base (26 clipes)
    [InlineData("anim.rpf@1025be010")] // walk@pa: clipe sem animacoes no dicionario
    public void Dictionary_MatchesSixngFrameByFrame(string id)
    {
        var d = Load(id);
        var file = Path.Combine(DataDir(), $"ref_{id.Replace('@', '_').Replace('.', '_')}.json");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        var r = doc.RootElement;
        Assert.Equal(r.GetProperty("dict").GetString(), d.Name);
        Assert.Equal(r.GetProperty("clips").GetInt32(), d.Clips.Count);
        Assert.Equal(r.GetProperty("animations").GetInt32(), d.Animations.Count);
        var detail = r.GetProperty("detail");
        long values = 0;
        for (int ci = 0; ci < d.Clips.Count; ci++)
        {
            var c = d.Clips[ci];
            var rc = detail[ci];
            Assert.Equal(rc.GetProperty("name").GetString(), c.Name);
            Assert.Equal(rc.GetProperty("short").GetString(), c.ShortName);
            Assert.Equal(rc.GetProperty("hash").GetUInt32(), c.Hash);
            Assert.Equal(rc.GetProperty("kind").GetUInt32(), c.Kind);
            Assert.Equal(F(rc.GetProperty("duration")), c.Duration);
            Assert.Equal(rc.GetProperty("sections").GetInt32(), c.Sections);
            var rb = rc.GetProperty("bindings");
            Assert.Equal(rb.GetArrayLength(), c.Bindings.Count);
            for (int bi = 0; bi < c.Bindings.Count; bi++)
            {
                var b = c.Bindings[bi];
                var a = d.Animations[b.Animation];
                var e = rb[bi];
                Assert.Equal(e.GetProperty("hash").GetUInt32(), a.Hash);
                Assert.Equal(e.GetProperty("name").GetString(), a.Name);
                Assert.Equal(e.GetProperty("frames").GetInt32(), a.Frames);
                Assert.Equal(F(e.GetProperty("duration")), a.Duration);
                Assert.Equal(e.GetProperty("ntracks").GetInt32(), a.Tracks.Count);
                Assert.Equal(F(e.GetProperty("start")), b.Start);
                Assert.Equal(F(e.GetProperty("end")), b.End);
                Assert.Equal(F(e.GetProperty("rate")), b.Rate);
                Assert.Equal(F(e.GetProperty("offset")), b.Offset);
                var th = e.GetProperty("tracks_head");
                for (int ti = 0; ti < th.GetArrayLength(); ti++)
                {
                    var tr = a.Tracks[ti];
                    var te = th[ti];
                    Assert.Equal(te.GetProperty("bone").GetUInt32(), tr.Bone);
                    Assert.Equal(te.GetProperty("kind").GetUInt32(), tr.Kind);
                    Assert.Equal(te.GetProperty("vt").GetString(), tr.Value.ToString());
                    int nf = te.GetProperty("nf").GetInt32();
                    Assert.Equal(nf, tr.Frames.Count);
                    if (nf == 0) continue;
                    AssertVec(te.GetProperty("f0"), tr.Frames[0], "f0");
                    AssertVec(te.GetProperty("fmid"), tr.Frames[nf / 2], "fmid");
                    AssertVec(te.GetProperty("flast"), tr.Frames[nf - 1], "flast");
                    values += 3;
                }
            }
            var ct = ClipSampling.GetClipTracks(d, c);
            Assert.Equal(rc.GetProperty("clip_tracks").GetInt32(), ct.Count);
            Assert.Equal(rc.GetProperty("mover_tracks").GetInt32(), ClipSampling.GetClipMover(d, c).Count);
            Assert.Equal(rc.GetProperty("all_tracks").GetInt32(), ClipSampling.AllTracks(d, c).Count);
            var t0 = rc.GetProperty("clip_track0");
            if (t0.ValueKind == JsonValueKind.Null) { Assert.Empty(ct); continue; }
            var x = ct[0];
            Assert.Equal(t0.GetProperty("bone").GetUInt32(), x.Bone);
            Assert.Equal(t0.GetProperty("kind").GetUInt32(), x.Kind);
            Assert.Equal(t0.GetProperty("n").GetInt32(), x.Times.Count);
            Assert.Equal(F(t0.GetProperty("t0")), x.Times[0]);
            Assert.Equal(F(t0.GetProperty("tn")), x.Times[^1]);
            AssertVec(t0.GetProperty("v0"), x.Values[0], "v0");
            AssertVec(t0.GetProperty("vmid"), x.Values[x.Values.Count / 2], "vmid");
            AssertVec(t0.GetProperty("vlast"), x.Values[^1], "vlast");
        }
        _out.WriteLine($"{d.Name}: {d.Clips.Count} clipes, {d.Animations.Count} animacoes, {values} valores de frame iguais bit a bit");
    }

    /// <summary>Lista pelo TOC os dicionarios de uma fatia de recursos e confere nomes e offsets com a lista completa do SixNG.</summary>
    [SkippableFact]
    public void TocListing_MatchesSixngNames()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var tocPath = Path.Combine(TestEnv.DumpsDir, "toc_anim.json");
        Skip.IfNot(File.Exists(tocPath), "toc_anim.json ausente");
        var sixng = new Dictionary<long, string>();
        using (var gz = new GZipStream(File.OpenRead(Path.Combine(DataDir(), "dict_names.tsv.gz")), CompressionMode.Decompress))
        using (var sr = new StreamReader(gz))
            for (string? l; (l = sr.ReadLine()) != null;) { var p = l.Split('\t'); sixng[OffsetOf(p[0])] = p[1]; }
        var toc = JsonTocProvider.Load(tocPath);
        int resources = toc.Tables.Sum(t => t.Entries.Count(e => e.ResourceType.HasValue));
        var got = ClipDictionaryLoader.List(AnimRpf, toc, skip: 20000, take: 3000);
        _out.WriteLine($"tabelas={toc.Tables.Count} recursos_no_toc={resources} SixNG={sixng.Count} dicionarios_na_fatia={got.Count}");
        Assert.True(got.Count > 100);
        foreach (var g in got)
        {
            Assert.True(sixng.TryGetValue(g.Offset, out var name), $"{g.Id()} ({g.Name}) nao esta na lista do SixNG");
            Assert.Equal(name, g.Name);
        }
        // sentido inverso: todo dicionario do SixNG cujo offset cai na fatia do TOC aparece na lista
        var slice = toc.Tables.SelectMany(t => t.Entries.Select(e => (long)(t.Base + e.Offset) + 0x10)).ToHashSet();
        Assert.All(got, g => Assert.Contains(g.Offset, slice));
    }

    // ---- aplicar no esqueleto ----

    static Gta6DecodedSkeleton FemaleSkeleton()
    {
        var arc = TestEnv.OpenArchive("packs.rpf");
        var (d1, _) = arc.LoadResourceSegments(0x45404010); // fragmento ambient_femalebody (esqueleto de ped, 596 ossos)
        var sk = Gta6SkeletonDecoder.DecodeSkeleton(d1, "ambient_femalebody");
        Assert.NotNull(sk);
        return sk!;
    }

    [SkippableFact]
    public void Skeleton_BoneHashesAreJoaatOfNames()
    {
        var sk = FemaleSkeleton();
        int named = 0, ok = 0;
        foreach (var b in sk.Bones)
        {
            if (b.Name.StartsWith("bone_")) continue;
            named++;
            if (NameHash.Joaat(b.Name) == b.Hash32) ok++;
        }
        _out.WriteLine($"ossos={sk.Bones.Count} nomeados={named} hash==joaat(nome)={ok}");
        Assert.True(named > 100);
        Assert.Equal(named, ok);
    }

    [SkippableFact]
    public void RestPose_SkinMatricesAreIdentity()
    {
        var sk = FemaleSkeleton();
        var player = new ClipPlayer(new ClipDictionary(), new Clip { Name = "rest", Duration = 1f }, sk);
        var pose = player.Evaluate(0f);
        float worst = 0;
        foreach (var m in pose.Skin)
            worst = MathF.Max(worst, MaxDiff(m, Matrix4x4.Identity));
        _out.WriteLine($"{sk.Bones.Count} ossos, pior desvio da identidade na pose de repouso: {worst}");
        Assert.True(worst < 1e-2f, $"desvio {worst}: convencao de matriz/quaternion do esqueleto nao confere");
    }

    static float MaxDiff(Matrix4x4 a, Matrix4x4 b)
    {
        float m = 0;
        m = MathF.Max(m, MathF.Abs(a.M11 - b.M11)); m = MathF.Max(m, MathF.Abs(a.M12 - b.M12)); m = MathF.Max(m, MathF.Abs(a.M13 - b.M13)); m = MathF.Max(m, MathF.Abs(a.M14 - b.M14));
        m = MathF.Max(m, MathF.Abs(a.M21 - b.M21)); m = MathF.Max(m, MathF.Abs(a.M22 - b.M22)); m = MathF.Max(m, MathF.Abs(a.M23 - b.M23)); m = MathF.Max(m, MathF.Abs(a.M24 - b.M24));
        m = MathF.Max(m, MathF.Abs(a.M31 - b.M31)); m = MathF.Max(m, MathF.Abs(a.M32 - b.M32)); m = MathF.Max(m, MathF.Abs(a.M33 - b.M33)); m = MathF.Max(m, MathF.Abs(a.M34 - b.M34));
        m = MathF.Max(m, MathF.Abs(a.M41 - b.M41)); m = MathF.Max(m, MathF.Abs(a.M42 - b.M42)); m = MathF.Max(m, MathF.Abs(a.M43 - b.M43)); m = MathF.Max(m, MathF.Abs(a.M44 - b.M44));
        return m;
    }

    [SkippableFact]
    public void LuciaWalk_PosesTheSkeleton()
    {
        var sk = FemaleSkeleton();
        var d = Load("anim.rpf@6f548010");
        var clip = Assert.Single(d.Clips);
        var player = new ClipPlayer(d, clip, sk);
        _out.WriteLine($"clipe {clip.ShortName} dur={clip.Duration}s ossos_no_clipe={player.ClipBones} no_esqueleto={player.MatchedBones} rot={player.RotationTracks} pos={player.TranslationTracks} esc={player.ScaleTracks} tipos_ignorados={string.Join(",", player.SkippedKinds.Select(k => $"{k.Key:x8}x{k.Value}"))}");
        Assert.True(player.MatchedBones >= 0.9 * player.ClipBones, "a maioria dos ossos do clipe deve existir no esqueleto");
        Assert.True(player.RotationTracks > 50);

        var rest = new ClipPlayer(new ClipDictionary(), new Clip { Name = "rest", Duration = 1f }, sk).Evaluate(0f);
        var p0 = player.Evaluate(0f);
        var pm = player.Evaluate(clip.Duration / 2);
        var pe = player.Evaluate(clip.Duration);
        int changed = 0;
        float maxMove = 0;
        for (int i = 0; i < sk.Bones.Count; i++)
        {
            Assert.True(float.IsFinite(pm.World[i].M41) && float.IsFinite(pm.World[i].M42) && float.IsFinite(pm.World[i].M43), $"osso {i} nao finito");
            Assert.True(MathF.Abs(pm.LocalRotation[i].Length() - 1f) < 1e-3f, $"rotacao do osso {i} nao normalizada");
            if (MaxDiff(p0.Skin[i], rest.Skin[i]) > 1e-3f) changed++;
            maxMove = MathF.Max(maxMove, Vector3.Distance(p0.World[i].Translation, pm.World[i].Translation));
        }
        _out.WriteLine($"ossos que saem da pose de repouso em t=0: {changed}/{sk.Bones.Count}; maior deslocamento de um osso entre t=0 e t=dur/2: {maxMove:F3}");
        Assert.True(changed > 20, "o clipe deve mexer em varios ossos");
        Assert.True(maxMove > 0.05f, "um ciclo de caminhada tem de deslocar ossos entre o inicio e a metade");
        // ciclo: a pose do fim volta perto da do inicio
        float loop = 0;
        for (int i = 0; i < sk.Bones.Count; i++) loop = MathF.Max(loop, Vector3.Distance(p0.World[i].Translation, pe.World[i].Translation));
        _out.WriteLine($"desvio maximo entre t=0 e t=dur (ciclo): {loop:F3}");
        Assert.True(pe.MoverTranslation.Length() > 0.5f, "caminhada: o mover anda ao longo do clipe");
        _out.WriteLine($"mover em t=dur: {pe.MoverTranslation}");

        // plausibilidade anatomica: cabeca acima dos pes, pes na altura do chao de repouso, pernas alternadas
        Vector3 At(SkeletonPose p, string bone) => p.World[sk.Bones.First(b => b.Name == bone).Index].Translation;
        float ground = MathF.Min(At(rest, "SKEL_L_Foot").Z, At(rest, "SKEL_R_Foot").Z);
        foreach (var (label, p) in new[] { ("repouso", rest), ("t=0", p0), ("t=dur/2", pm) })
        {
            float h = At(p, "SKEL_Head").Z - MathF.Min(At(p, "SKEL_L_Foot").Z, At(p, "SKEL_R_Foot").Z);
            float low = MathF.Min(At(p, "SKEL_L_Foot").Z, At(p, "SKEL_R_Foot").Z);
            _out.WriteLine($"{label}: altura cabeca-pe {h:F3} m; pe esq {At(p, "SKEL_L_Foot")}, pe dir {At(p, "SKEL_R_Foot")}");
            Assert.InRange(h, 1.1f, 2.1f);
            Assert.InRange(low, ground - 0.2f, ground + 0.2f); // o pe mais baixo fica no chao (raiz = quadril)
        }
        float step0 = At(p0, "SKEL_L_Foot").Y - At(p0, "SKEL_R_Foot").Y;
        float stepM = At(pm, "SKEL_L_Foot").Y - At(pm, "SKEL_R_Foot").Y;
        _out.WriteLine($"passo (pe esq - pe dir em Y): t=0 {step0:F3}, t=dur/2 {stepM:F3}");
        Assert.True(MathF.Abs(step0) > 0.1f && MathF.Sign(step0) != MathF.Sign(stepM), "as pernas devem se alternar entre o inicio e a metade do ciclo");
    }
    /// <summary>Lista todo o anim.rpf pelo TOC (84 mil recursos; ~4 min). So roda com ANIM_FULL=1.</summary>
    [SkippableFact]
    public void TocListing_Full_MatchesSixngCount()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("ANIM_FULL") == "1", "defina ANIM_FULL=1");
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var toc = JsonTocProvider.Load(Path.Combine(TestEnv.DumpsDir, "toc_anim.json"));
        var got = ClipDictionaryLoader.List(AnimRpf, toc);
        var sixng = new Dictionary<long, string>();
        using (var gz = new GZipStream(File.OpenRead(Path.Combine(DataDir(), "dict_names.tsv.gz")), CompressionMode.Decompress))
        using (var sr = new StreamReader(gz))
            for (string? l; (l = sr.ReadLine()) != null;) { var p = l.Split('\t'); sixng[OffsetOf(p[0])] = p[1]; }
        var mine = got.ToDictionary(g => g.Offset, g => g.Name);
        int onlyMine = mine.Keys.Count(k => !sixng.ContainsKey(k)), onlySixng = sixng.Keys.Count(k => !mine.ContainsKey(k));
        int diffName = mine.Count(kv => sixng.TryGetValue(kv.Key, out var n) && n != kv.Value);
        _out.WriteLine($"TOC: {got.Count} dicionarios; SixNG: {sixng.Count}; so no TOC: {onlyMine}; so no SixNG: {onlySixng}; nomes diferentes: {diffName}");
        foreach (var k in sixng.Keys.Where(k => !mine.ContainsKey(k)).Take(15)) { var b = ClipDictionaryLoader.ReadResourceBytes(AnimRpf, k); _out.WriteLine($"ausente: anim.rpf@{k:x} {sixng[k]} bytes_lidos={b.Length} ptr08={(b.Length > 16 ? BitConverter.ToUInt64(b, 8):0):x} ptr48={(b.Length > 0x50 ? BitConverter.ToUInt64(b, 0x48):0):x}"); }
        Assert.Equal(0, diffName);
        Assert.Equal(sixng.Count, got.Count);
    }
}
