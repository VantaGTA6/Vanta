#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Text;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Text;

/// <summary>Cria o gerenciador pelo caminho do produto (GTA6Game.CreateFileManager), como os testes de fiacao.</summary>
internal static class WorldBoot
{
    static readonly object Gate = new();

    public static Rpf9FileManager Manager()
    {
        TestEnv.RequireGame();
        lock (Gate)
        {
            GTA6Game.GameFolderSetting.Set(TestEnv.GameDir);
            GTA6Game.DumpsFolderSetting.Set(TestEnv.DumpsDir);
            return (Rpf9FileManager)new GTA6Game().CreateFileManager();
        }
    }
}

/// <summary>
/// Game text tables against reference results in Data\text_ref.json (count, SHA-256 of "hash=text\n" in hash order,
/// 5 samples per table). The tables are found from the archive index of data.rpf (or an imported table of contents).
/// </summary>
[Trait("Category", "World")]
public class TextTests
{
    readonly ITestOutputHelper _out;
    public TextTests(ITestOutputHelper o) => _out = o;

    static string DataDir([CallerFilePath] string p = "") => TestEnv.FixtureDir(p);

    static JsonElement Ref() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir(), "text_ref.json"), Encoding.UTF8)).RootElement;

    static TextCatalog? _catalog;

    static TextCatalog Catalog()
    {
        TestEnv.RequireGame();
        var path = Path.Combine(TestEnv.GameDir, "data.rpf");
        Skip.IfNot(File.Exists(path), "data.rpf missing");
        if (_catalog != null) return _catalog;
        var c = TextIntegration.Open(TestEnv.GameDir, TestEnv.DumpsDir);
        Skip.If(c == null, "No archive index of data.rpf (build the index) and no toc_data.json");
        return _catalog = c!;
    }

    /// <summary>The archive index finds the same tables as the imported table of contents.</summary>
    [SkippableFact]
    public void IndexCatalog_MatchesTocCatalog()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var path = Path.Combine(TestEnv.GameDir, "data.rpf");
        var ix = Vanta.Games.GTA6.Integration.Index.ArchiveIndexes.Get("data.rpf", path);
        Skip.If(ix == null, "No archive index of data.rpf");
        var toc = new JsonTocProvider(TestEnv.DumpsDir).Get("data.rpf");
        Skip.If(toc == null, "toc_data.json missing");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var fromIndex = new TextCatalog(path, ix!);
        _out.WriteLine($"index: {fromIndex.CandidateCount} tables in {sw.ElapsedMilliseconds} ms");
        var fromToc = new TextCatalog(path, toc!);
        Assert.Equal(fromToc.Offsets, fromIndex.Offsets);
    }

    static string Sha(SortedDictionary<uint, string> s)
    {
        var sb = new StringBuilder();
        foreach (var kv in s) sb.Append(kv.Key.ToString("x8")).Append('=').Append(kv.Value).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    // ---- without the game ----

    [Fact]
    public void Plain_StripsMarkup()
    {
        Assert.Equal("I said you'll need gears. Find them.", TextTable.Plain("~sl:0:3.15~I said you'll need gears.~sl:0.01~Find them."));
        Assert.Equal("AUTO SHOTGUN", TextTable.Plain("~b~AUTO SHOTGUN~b~"));
        Assert.Equal("a b", TextTable.Plain("a ~n~b"));
        Assert.Equal("x ~oops", TextTable.Plain("x ~oops")); // til sem fechamento fica como esta
    }

    /// <summary>Um ref de string nomeia a pagina do blob: tabelas grandes dividem o blob em varios blocos 0x10.</summary>
    [Fact]
    public void Strings_InTheSecondBlobPage()
    {
        var b = new byte[0x200];
        Encoding.ASCII.GetBytes("0DRPz").CopyTo(b, 0x10);
        const int t = 0x60;
        BitConverter.GetBytes(0x5000_0000UL | t).CopyTo(b, 0x38);
        BitConverter.GetBytes((ushort)4).CopyTo(b, 0x4C);
        var blocks = new (uint H, ulong At, uint Size)[] { (0xa8478889, 0x100, 32), (0x101, 0x120, 32), (0x10, 0x140, 8), (0x10, 0x160, 8) };
        for (int i = 0; i < blocks.Length; i++)
        {
            int o = t + 16 * i;
            BitConverter.GetBytes(blocks[i].H).CopyTo(b, o);
            BitConverter.GetBytes(blocks[i].Size).CopyTo(b, o + 4);
            BitConverter.GetBytes(0x5000_0000UL | blocks[i].At).CopyTo(b, o + 8);
        }
        BitConverter.GetBytes((2UL << 20) | 3).CopyTo(b, 0x108); // ref 0: offset 2 no bloco 3 (pagina 1)
        BitConverter.GetBytes(4UL).CopyTo(b, 0x118);            // ref 1: offset 0 no bloco 4 (pagina 2)
        var slots = new (uint H, ulong I)[] { (0xaaaa_aaaa, 0), (0xbbbb_bbbb, 1) };
        for (int k = 0; k < slots.Length; k++)
        {
            int o = 0x120 + 16 * k;
            BitConverter.GetBytes(slots[k].H).CopyTo(b, o);
            BitConverter.GetBytes((slots[k].I << 24) | 1).CopyTo(b, o + 8);
        }
        Encoding.ASCII.GetBytes("x\0One\0").CopyTo(b, 0x140);
        Encoding.ASCII.GetBytes("Two\0").CopyTo(b, 0x160);
        Assert.True(TextTable.IsTextTable(b));
        var m = TextTable.Parse(b);
        Assert.Equal("One", m[0xaaaa_aaaa]);
        Assert.Equal("Two", m[0xbbbb_bbbb]);
        Assert.False(TextTable.IsTextTable(new byte[0x100]));
        Assert.Throws<InvalidDataException>(() => TextTable.Parse(new byte[0x100]));
    }

    [Fact]
    public void LabelHash_IsJoaatOfLowercase() =>
        Assert.Equal(TextCatalog.LabelHash("ag_sur_gear_first1_01"), TextCatalog.LabelHash("AG_SUR_GEAR_FIRST1_01"));

    [Fact]
    public void LabelHash_MatchesReference() =>
        // label hash of AG_SUR_GEAR_FIRST1_01 in the reference output
        Assert.Equal(0x405d49eeu, TextCatalog.LabelHash("AG_SUR_GEAR_FIRST1_01"));

    // ---- com jogo ----

    [SkippableFact]
    public void Catalog_CandidateCount_MatchesReference()
    {
        var c = Catalog();
        var r = Ref();
        Assert.Equal(r.GetProperty("totalTables").GetInt32(), c.CandidateCount); // 14,482 tables
    }

    [SkippableFact]
    public void Tables_MatchReference_CountHashAndSamples()
    {
        var c = Catalog();
        foreach (var t in Ref().GetProperty("tables").EnumerateArray())
        {
            long off = Convert.ToInt64(t.GetProperty("offset").GetString(), 16);
            var d = c.Read(off);
            Assert.NotNull(d);
            Assert.Equal(t.GetProperty("id").GetString(), d!.Id);
            Assert.Equal(t.GetProperty("strings").GetInt32(), d.Strings.Count);
            Assert.Equal(t.GetProperty("sha256").GetString(), Sha(d.Strings));
            foreach (var s in t.GetProperty("samples").EnumerateArray())
                Assert.Equal(s.GetProperty("text").GetString(), d.Strings[Convert.ToUInt32(s.GetProperty("hash").GetString(), 16)]);
            _out.WriteLine($"{d.Id}: {d.Strings.Count} strings, sha ok");
        }
    }

    /// <summary>Every table: 14,482 tables and 4,207,881 strings in the reference (only with TEXT_FULL=1: takes minutes).</summary>
    [SkippableFact]
    public void AllTables_TotalsMatchReference()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("TEXT_FULL") == "1", "defina TEXT_FULL=1");
        var c = Catalog();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var all = c.ReadAll(out int errors);
        var r = Ref();
        _out.WriteLine($"{all.Count} tabelas, {all.Sum(t => (long)t.Strings.Count)} strings, {errors} erros, {sw.Elapsed.TotalSeconds:F0} s");
        Assert.Equal(0, errors);
        Assert.Equal(r.GetProperty("totalTables").GetInt32(), all.Count);
        Assert.Equal(r.GetProperty("totalStrings").GetInt64(), all.Sum(t => (long)t.Strings.Count));
    }

    /// <summary>Fiacao: o gerenciador sai de GTA6Game.CreateFileManager e a feature se registra nele.</summary>
    [SkippableFact]
    public void Wiring_CreateFileManager_RegistersText()
    {
        var m = WorldBoot.Manager();
        Assert.NotNull(m);
        var f = new TextIntegration { DumpsDir = TestEnv.DumpsDir, GameDir = TestEnv.GameDir };
        f.Register(m);
        Assert.Equal("Text", f.Name);
        Skip.If(TextIntegration.Catalog == null, "No archive index of data.rpf and no toc_data.json");
        Assert.Equal(14482, TextIntegration.Catalog!.CandidateCount);
        var t = TextIntegration.Catalog.Read(0x11f4010);
        Assert.Equal(1895, t!.Strings.Count);
        // o dicionario de nomes registrado pelo Vanta nao e afetado
        Assert.Equal(0x405d49eeu, NameHash.Joaat("ag_sur_gear_first1_01"));
    }
}
