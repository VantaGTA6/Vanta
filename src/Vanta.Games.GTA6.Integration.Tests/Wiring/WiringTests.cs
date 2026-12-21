using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;
using Vanta.Games.GTA6.Integration.Tests.Ped;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Wiring;

/// <summary>
/// Fiacao das features no Vanta: tudo entra por GTA6Game.CreateFileManager (Integrations.RegisterAll) e pelo Rpf9File, nao por
/// TestEnv.OpenArchive + offset de mao. Valores esperados vem da referencia (contagens/nomes) ou do jogo (bytes, golden de geometria).
/// </summary>
public class WiringTests
{
    readonly ITestOutputHelper _out;
    public WiringTests(ITestOutputHelper o) => _out = o;

    static readonly object Gate = new();

    /// <summary>Cria o gerenciador pelo caminho do produto e devolve-o. Re-registra a cada teste (estado estatico).</summary>
    static Rpf9FileManager Boot()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        lock (Gate)
        {
            GTA6Game.GameFolderSetting.Set(TestEnv.GameDir);
            GTA6Game.DumpsFolderSetting.Set(TestEnv.DumpsDir);
            return (Rpf9FileManager)new GTA6Game().CreateFileManager();
        }
    }

    static (Rpf9File Arc, Rpf9DirectoryEntry Root) Tree(string name)
    {
        var rel = name + ".rpf";
        var arc = new Rpf9File(Path.Combine(TestEnv.GameDir, rel), rel) { IsConsoleTiled = true, AllEntries = new List<GameArchiveEntry>() };
        var root = new Rpf9DirectoryEntry { Archive = arc, Name = arc.Name, Path = arc.Path };
        arc.Root = root;
        var provider = new JsonTocProvider(TestEnv.DumpsDir) { PopulateTree = true };
        Assert.True(provider.TryReadToc(arc, null, root), $"{rel}: TryReadToc com PopulateTree=true devolveu false");
        return (arc, root);
    }

    // ---------------- registro ----------------

    [SkippableFact]
    public void CreateFileManager_RegistersEveryFeature()
    {
        var m = Boot();
        Assert.NotNull(m);
        Assert.NotNull(NamesIntegration.Dictionary);
        Assert.NotNull(MaterialsIntegration.Db);
        Assert.NotNull(MapIntegration.Dump);
        Assert.NotNull(PedIntegration.Instance);
        Assert.IsType<JsonTocProvider>(Rpf9File.TocProvider);
        Assert.False(((JsonTocProvider)Rpf9File.TocProvider).PopulateTree);           // padrao: carving segue montando a arvore
        // a Setting vence quando a variavel de ambiente nao existe; a variavel vence a Setting
        Assert.Equal(TestEnv.DumpsDir, GTA6Game.DumpsFolderSetting.GetString());
        Assert.False(GTA6Game.TocTreeSetting.GetBool());
        Assert.Equal(".ycd9", m.GetFileType(".ycd9")?.Extension);
    }

    [Fact]
    public void MissingDumpsFolder_RegistersWithoutThrowing()
    {
        var bogus = Path.Combine(Path.GetTempPath(), "sem_dumps_" + Guid.NewGuid().ToString("N"));
        lock (Gate)
        {
            var ex = Record.Exception(() => Integrations.RegisterAll(null, bogus, null));
            Assert.Null(ex);
            Assert.Null(Integrations.Toc);
            Assert.Null(Rpf9File.TocProvider);
            // sem dados de effect o resolver cai na heuristica antiga (null = "use ClassifySlots")
            var rec = new ShaderRecord(0, 0xDEADBEEFu, new uint[] { 1, 2 });
            Assert.Null(Gta6ShaderResolver.ClassifyByEffect(rec, new Dictionary<int, ulong> { [0] = 1, [1] = 2 }));
            Assert.Null(Gta6ShaderResolver.ClassifyByEffect(null, new Dictionary<int, ulong>()));
        }
    }

    // ---------------- TOC -> arvore, convencao de offset ----------------

    [SkippableTheory]
    [InlineData("common", 418, 149)]   // common.rpf: 418 arquivos, 149 protegidos
    [InlineData("packs", 172, 11)]     // contagens da tabela raiz no dump (01_02_toc_names.md)
    [InlineData("data", 699, 276)]
    public void TocTree_RootEntries_MatchReference(string name, int files, int prot)
    {
        Boot();
        var (_, root) = Tree(name);
        var f = root.Files.Cast<Rpf9FileEntry>().ToList();
        Assert.Equal(files, f.Count);
        Assert.Equal(prot, f.Count(e => e.IsEncrypted));
        Assert.DoesNotContain(f, e => e.Name.StartsWith("carved_"));       // o carving foi pulado
        Assert.True(f.All(e => e.Size > 0));
    }

    // Offset do TOC e offset de recurso diferem em 0x10 (cabecalho zerado antes do primeiro zlib). A arvore guarda o do TOC.
    [SkippableFact]
    public void OffsetConvention_TocEntryPlus0x10_IsWhatLoadResourceSegmentsExpects()
    {
        Boot();
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("packs.rpf");
        Assert.NotNull(toc);
        var arc = TestEnv.OpenArchive("packs.rpf");
        // goldens: ped_tshirt (0x0C89D2010) e o esqueleto owl_skel (0x0456E9010) estao em packs.rpf
        foreach (var golden in new long[] { 0x0C89D2010, 0x0456E9010, 0x45404010 })
        {
            var hits = toc.Tables.SelectMany(t => t.Entries.Select(e => (Abs: (long)(t.Base + e.Offset), E: e)))
                .Where(x => x.Abs + 0x10 == golden).ToList();
            Assert.True(hits.Count == 1, $"0x{golden:X}: {hits.Count} entradas do TOC com offset+0x10 == golden (esperado 1)");
            var (abs, e) = hits[0];
            Assert.True(e.ResourceType.HasValue && !e.IsProtected, $"0x{golden:X}: o golden deveria ser recurso nao protegido");
            var (d1, d2) = arc.LoadResourceSegments(abs + 0x10);
            Assert.True(d1.Length > 0, $"0x{golden:X}: sem dados em offset+0x10");
            // sem o +0x10 nao ha zlib: a convencao errada falha em vez de ler lixo
            var (z1, z2) = arc.LoadResourceSegments(abs);
            Assert.True(z1.Length == 0 && z2.Length == 0, $"0x{golden:X}: offset sem +0x10 tambem carregou ({z1.Length}/{z2.Length} bytes)");
        }
        // e a arvore montada do TOC (PopulateTree) usa o mesmo offset do TOC: nenhum +0x10 embutido
        var (_, root) = Tree("common");
        var first = (Rpf9FileEntry)root.Files[0];
        Assert.Equal(4411392UL, first.Offset);                  // entrada 0 de common: offset 4411392 (referencia)
    }

    // ---------------- materiais, ponta a ponta ----------------

    [SkippableFact]
    public void Materials_FoodTrailer_RolesFollowDrawablePositions()
    {
        Boot();
        var arc = TestEnv.OpenArchive("levels.rpf");
        var (d1, d2) = arc.LoadResourceSegments(0x220E64010);
        var d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, "food_trailer_02a");
        Assert.Equal(33, d.Geometries.Count);                    // golden de geometria continua igual
        Assert.Equal(53454, d.Geometries.Sum(g => g.Positions.Length));
        int known = 0, differ = 0, checkedRecs = 0;
        foreach (var si in d.Geometries.Select(g => g.ShaderIndex).Distinct())
        {
            Assert.True(d.ShaderRecords.TryGetValue(si, out var rec), $"shader {si} sem registro 'atem'");
            Assert.True(d.ShaderSamplers.TryGetValue(si, out var samp));
            var fx = MaterialsIntegration.Db.Find(rec.EffectHash);
            if (fx == null) continue;
            known++;
            var byPos = MaterialRoles.Resolve(fx, rec.ParamHashes);
            var byReg = MaterialRoles.Resolve(fx);
            if (byPos.Albedo != byReg.Albedo || byPos.Normal != byReg.Normal) differ++;
            // referencia independente: a posicao do parametro no registro do jogo = indice do joaat do nome na referencia
            int expAlbedo = Array.IndexOf(rec.ParamHashes, NameHash.Joaat("diffusetex"));
            if (fx.Textures.Any(t => t.Name == "diffusetex"))
            {
                Assert.Equal(expAlbedo, byPos.Albedo);
                var pbr = Gta6ShaderResolver.ClassifyByEffect(rec, samp);
                Assert.NotNull(pbr);
                Assert.Equal(samp.TryGetValue(expAlbedo, out var h) ? h : 0UL, pbr.Value.AlbedoHash);
                checkedRecs++;
            }
        }
        _out.WriteLine($"food_trailer_02a: {d.ShaderRecords.Count} registros, {known} com effect conhecido, {differ} com ordem registrador != posicao, {checkedRecs} conferidos contra joaat(\"diffusetex\")");
        Assert.True(known >= d.ShaderRecords.Count * 9 / 10, "a maioria dos effects deve estar no shader_effects.json");
        Assert.True(differ > 0, "esperava registros em que registrador != posicao (7 de 34 no ref)");
        Assert.True(checkedRecs > 0);
    }

    [SkippableFact]
    public void Materials_PedTshirt_HasNoAlbedoSlot()
    {
        Boot();
        var arc = TestEnv.OpenArchive("packs.rpf");
        var (d1, d2) = arc.LoadResourceSegments(0x0C89D2010);
        var d = Gta6DrawableDecoder.DecodeDrawable(d1, d2, "ped_tshirt");
        Assert.Equal(7171, d.Geometries.Sum(g => g.Positions.Length));
        var rec = d.ShaderRecords[0];
        var fx = MaterialsIntegration.Db.Find(rec.EffectHash);
        Assert.NotNull(fx);
        Assert.Equal("ped_standard_muv", fx.Name);               // 0x401 do decoder antigo era so o cabecalho da tabela
        var pbr = Gta6ShaderResolver.ClassifyByEffect(rec, d.ShaderSamplers[0]);
        Assert.NotNull(pbr);
        Assert.Equal(0UL, pbr.Value.AlbedoHash);                 // ped_standard_muv nao declara diffusetex: nada de BC1/BC7 do slot 0
        Assert.NotEqual(0UL, pbr.Value.NormalHash);
        Assert.Equal(d.ShaderSamplers[0][Array.IndexOf(rec.ParamHashes, NameHash.Joaat("bumptex"))], pbr.Value.NormalHash);
    }

    // ---------------- personagem + animacao + mapa ----------------

    [SkippableFact]
    public void Lucia_Hair_Skeleton_AndClip_ThroughTheTree()
    {
        Boot();
        PedRef.Require("outfit.log");
        var ped = PedIntegration.Instance;
        var look = ped.LoadLook("player_story000_00");
        var outfit = look.Outfits[0];
        var hairParts = outfit.Parts.Where(p => p.Strands && p.Slot == "hair").ToList();
        Assert.NotEmpty(hairParts);                              // o look do jogo tem cabelo; os 8 grooms vem do outfit.log (6 slot hair + 2)

        var pieces = PedRef.LuciaHair();
        var grooms = pieces.Select(p => ped.LoadGroom(p.Offset)).ToList();
        Assert.Equal(27268, grooms.Sum(g => g.Coat(1f).Strands));

        // esqueleto do ped (fragmento ambient_femalebody, 596 ossos), carregado pela entrada do TOC com offset+0x10
        var packs = new JsonTocProvider(TestEnv.DumpsDir).Get("packs.rpf");
        var skelEntry = packs.Tables.SelectMany(t => t.Entries.Select(e => (Abs: (long)(t.Base + e.Offset), E: e))).Single(x => x.Abs + 0x10 == 0x45404010);
        var (sd1, _) = TestEnv.OpenArchive("packs.rpf").LoadResourceSegments(skelEntry.Abs + 0x10);
        var sk = Gta6SkeletonDecoder.DecodeSkeleton(sd1, "ambient_femalebody");
        Assert.NotNull(sk);
        Assert.Equal(596, sk.Bones.Count);
        // os ossos a que os fios se prendem existem no esqueleto
        var boneHashes = sk.Bones.Select(b => b.Hash32).ToHashSet();
        foreach (var g in grooms) Assert.All(g.Bones, h => Assert.Contains(h, boneHashes));

        // dicionario de clipes pela entrada do TOC de anim.rpf (nao por offset de mao)
        var anim = new JsonTocProvider(TestEnv.DumpsDir).Get("anim.rpf");
        var ent = anim.Tables.SelectMany(t => t.Entries.Select(e => (Abs: (long)(t.Base + e.Offset), E: e))).Single(x => x.Abs + 0x10 == 0x6f548010);
        var animPath = Path.Combine(TestEnv.GameDir, "anim.rpf");
        Assert.Equal("gameplay@ai_combat@lucia@unarmed@base@standing@hold@walk@stance_n@crossing", ClipDictionaryLoader.PeekName(animPath, ent.Abs + 0x10, (long)ent.E.StoredSize));
        var dict = ClipDictionaryLoader.Load(animPath, ent.Abs + 0x10, (long)ent.E.StoredSize);
        var clip = Assert.Single(dict.Clips);
        var player = new ClipPlayer(dict, clip, sk);
        Assert.True(player.MatchedBones >= 0.9 * player.ClipBones);
        var p0 = player.Evaluate(0f);
        var pm = player.Evaluate(clip.Duration / 2);
        var moved = Enumerable.Range(0, sk.Bones.Count).Max(i => Vector3.Distance(p0.World[i].Translation, pm.World[i].Translation));
        _out.WriteLine($"Lucia: {hairParts.Count} pecas de cabelo, {grooms.Sum(g => g.Coat(1f).Strands)} fios, esqueleto {sk.Bones.Count} ossos, clipe {clip.ShortName} {clip.Duration:F2}s ossos {player.MatchedBones}/{player.ClipBones}, maior deslocamento {moved:F3} m");
        Assert.True(moved > 0.05f);
    }

    [SkippableFact]
    public void Map_StreamerLoadsTheCellLikeTheReferenceCount()
    {
        Boot();
        var streamer = new MapStreamer(MapIntegration.Dump);
        var sw = Stopwatch.StartNew();
        long before = GC.GetTotalMemory(true);
        Assert.True(streamer.Update(new Vector3(-20.59557f, -934.90796f, 0f)));
        sw.Stop();
        long after = GC.GetTotalMemory(false);
        Assert.Equal((-1, -16), streamer.Cell);
        Assert.Equal(210, streamer.Files.Count);                 // arquivos de mundo que cruzam a celula (cartao da referencia)
        var inCell = streamer.EntitiesInCell().ToList();
        Assert.Equal(5120, inCell.Count);
        Assert.False(streamer.Update(new Vector3(-20f, -934f, 0f)));    // mesma celula: nada recarrega
        _out.WriteLine($"celula (-1,-16): {streamer.Files.Count} arquivos, {inCell.Count} entidades em {sw.ElapsedMilliseconds} ms, +{(after - before) / (1024 * 1024)} MiB");
        Assert.True(sw.ElapsedMilliseconds < 120_000);

        // ModelId -> drawable no jogo (levels.rpf)
        var levels = TestEnv.OpenArchive("levels.rpf");
        int decoded = 0;
        foreach (var e in inCell.Where(e => e.ModelId != null).GroupBy(e => e.ModelId).Select(g => g.First()).Take(5))
        {
            var d = MapStreamer.LoadDrawable(levels, e);
            if (d != null && d.Geometries.Count > 0) decoded++;
        }
        _out.WriteLine($"ModelId -> drawable: {decoded}/5 decodificados");
        Assert.True(decoded >= 3, "ao menos 3 de 5 ModelId distintos devem virar geometria");
        // celula vizinha troca o conjunto
        Assert.True(streamer.Update(new Vector3(-20.59557f + 60f, -934.90796f, 0f)));
        Assert.Equal((0, -16), streamer.Cell);
    }

    // A arvore de anim.rpf com nomes de dicionario (.ycd9): ~45 s por causa da leitura do nome de cada recurso, so com ANIM_FULL=1.
    [SkippableFact]
    public void AnimTree_ListsEveryDictionaryByName()
    {
        Boot();
        Skip.IfNot(Environment.GetEnvironmentVariable("ANIM_FULL") == "1", "defina ANIM_FULL=1 (leva ~45 s)");
        var (_, root) = Tree("anim");
        var files = root.Files.Cast<Rpf9FileEntry>().ToList();
        int dicts = files.Count(f => f.Name.EndsWith(".ycd9"));
        _out.WriteLine($"anim.rpf: {files.Count} entradas na raiz, {dicts} dicionarios .ycd9");
        Assert.Equal(61510, dicts);                              // referencia: 61.510 dicionarios
        var lucia = files.Single(f => f.Name == "gameplay@ai_combat@lucia@unarmed@base@standing@hold@walk@stance_n@crossing.ycd9");
        Assert.Equal(0x6f548010UL, lucia.Offset + 0x10);
        Assert.True(lucia.IsResource);
    }

    [Fact]
    public void ModelOffset_ParsesTheReferenceId()
    {
        Assert.Equal(0x1ecb29010L, MapStreamer.ModelOffset("levels.rpf@1ecb29010"));
        Assert.Throws<FormatException>(() => MapStreamer.ModelOffset("levels.rpf"));
        Assert.Throws<FormatException>(() => MapStreamer.ModelOffset(null));
    }
}

