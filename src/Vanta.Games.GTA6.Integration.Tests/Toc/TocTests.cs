using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Toc;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Toc;

public class TocTests
{
    readonly ITestOutputHelper _out;
    public TocTests(ITestOutputHelper o) => _out = o;

    // Somas dos cabecalhos "files"/"protected" por tabela nos dumps (contadas com o SixNG 9a248114).
    // archive: (tabelas, arquivos total, protegidos total, arquivos na raiz, protegidos na raiz)
    public static TheoryData<string, int, int, int, int, int> Expected => new()
    {
        { "common", 1, 418, 149, 418, 149 },
        { "packs", 60, 80470, 11, 172, 11 },
        { "data", 42, 23075, 335, 699, 276 },
        { "levels", 2051, 526538, 1, 2078, 1 },
    };

    static JsonTocProvider Provider()
    {
        TestEnv.RequireDumps();
        return new JsonTocProvider(TestEnv.DumpsDir);
    }

    static TocArchive Open(string name)
    {
        var a = Provider().Get(name + ".rpf");
        Xunit.Skip.If(a == null, $"toc_{name}.json ausente");
        return a;
    }

    [SkippableTheory]
    [MemberData(nameof(Expected))]
    public void Counts_MatchDump(string name, int tables, int files, int prot, int rootFiles, int rootProt)
    {
        var a = Open(name);
        Assert.Equal(tables, a.Tables.Count);
        Assert.Equal(files, a.Tables.Sum(t => t.Entries.Count));
        Assert.Equal(prot, a.Tables.Sum(t => t.Entries.Count(e => e.IsProtected)));
        Assert.Equal(rootFiles, a.Root.Entries.Count);
        Assert.Equal(rootProt, a.Root.Entries.Count(e => e.IsProtected));
        // as contagens do cabecalho de cada tabela batem com as entradas lidas
        foreach (var t in a.Tables)
        {
            Assert.Equal(t.DeclaredFiles, t.Entries.Count);
            Assert.Equal(t.DeclaredProtected, t.Entries.Count(e => e.IsProtected));
            Assert.Equal(t.DeclaredResources, t.Entries.Count(e => e.ResourceType.HasValue));
        }
        int nested = a.Tables.Sum(t => t.Entries.Count(e => e.IsNestedArchive));
        _out.WriteLine($"{name}: {a.Tables.Count} tabelas, {files} arquivos, {prot} protegidos (raiz {rootFiles}/{rootProt}), {nested} entradas apontam para archive aninhado");
        Assert.Equal(a.Tables.Count - 1, a.Tables.Count(t => t.Base != 0) );
        Assert.True(nested <= a.Tables.Count - 1);
    }

    [SkippableTheory]
    [InlineData("common")]
    [InlineData("data")]
    [InlineData("packs")]
    public void Sample20_MatchesRawJson(string name)
    {
        var a = Open(name);
        var rnd = new Random(20260225);
        // referencia independente: JsonDocument sobre o arquivo cru
        using var doc = JsonDocument.Parse(JsonTocProvider.ReadUtf8(Path.Combine(TestEnv.DumpsDir, $"toc_{name}.json")));
        var rawTables = doc.RootElement.GetProperty("tables").EnumerateArray().ToList();
        for (int i = 0; i < 20; i++)
        {
            int ti = rnd.Next(rawTables.Count);
            var raw = rawTables[ti].GetProperty("entries");
            int ei = rnd.Next(raw.GetArrayLength());
            var r = raw[ei];
            var e = a.Tables[ti].Entries[ei];
            Assert.Equal(rawTables[ti].GetProperty("base").GetUInt64(), a.Tables[ti].Base);
            Assert.Equal(r.GetProperty("offset").GetUInt64(), e.Offset);
            Assert.Equal(r.GetProperty("stored").GetUInt64(), e.StoredSize);
            Assert.Equal(r.GetProperty("unpacked").GetUInt64(), e.UnpackedSize);
            Assert.Equal(r.GetProperty("flags").GetUInt32(), e.Flags);
            Assert.Equal(r.GetProperty("row").GetInt32(), e.Row);
            var k = r.GetProperty("key_id");
            Assert.Equal(k.ValueKind == JsonValueKind.String, e.IsProtected);
            if (e.IsProtected) Assert.Equal(k.GetString(), e.KeyId.Value.ToString("x8"));
        }
    }

    [SkippableFact]
    public void Common_KnownEntries()
    {
        var e = Open("common").Root.Entries;
        Assert.Equal(4411392UL, e[0].Offset);
        Assert.Equal(752UL, e[0].StoredSize);
        Assert.Equal(2935UL, e[0].UnpackedSize);
        Assert.Equal(0x1000002eu, e[0].KeyId);
        Assert.False(e[1].IsProtected);
        Assert.Equal(6336512UL, e[1].Offset);
        Assert.Equal(23328UL, e[1].StoredSize);
    }

    [SkippableTheory]
    [InlineData("common")]
    [InlineData("data")]
    [InlineData("packs")]
    [InlineData("levels")]
    public void Coverage_OfCurrentCarving(string name)
    {
        TestEnv.RequireGame();
        var toc = Open(name).Root.Entries;
        var rpf = TestEnv.OpenArchive(name + ".rpf");
        var carved = new HashSet<ulong>(rpf.AllEntries.OfType<Rpf9FileEntry>().Where(f => f.Name.StartsWith("carved_")).Select(f => f.Offset));
        // recurso comeca com 16 bytes zero antes dos dados; o carving acha o zlib depois deles
        int hit = toc.Count(e => carved.Contains(e.Offset) || (e.ResourceType.HasValue && carved.Contains(e.Offset + 16)));
        int hitUnprot = toc.Count(e => !e.IsProtected && (carved.Contains(e.Offset) || (e.ResourceType.HasValue && carved.Contains(e.Offset + 16))));
        int unprot = toc.Count(e => !e.IsProtected);
        int extra = carved.Count - hit;
        // o carving so olha os primeiros 64 MiB do archive e para em 256 achados
        int inWindow = toc.Count(e => e.Offset < 64UL * 1024 * 1024);
        _out.WriteLine($"COBERTURA {name}: TOC raiz {toc.Count} entradas ({unprot} nao protegidas); carving achou {carved.Count} offsets; " +
            $"{hit}/{toc.Count} = {100.0 * hit / toc.Count:F2}% das entradas; {hitUnprot}/{unprot} = {(unprot == 0 ? 0 : 100.0 * hitUnprot / unprot):F2}% das nao protegidas; {extra} offsets carved sem entrada no TOC; {inWindow} entradas do TOC dentro da janela de 64 MiB");
        // regressao do carving atual: os numeros do relatorio 01_02 (so common tem achados; data/packs/levels ficam fora da janela de 64 MiB).
        // Se o carving melhorar (ou piorar) este teste falha de proposito: atualize junto com o relatorio.
        var (wantHit, wantUnprotHit, wantUnprot) = name switch { "common" => (124, 124, 269), _ => (0, 0, -1) };
        Assert.Equal(wantHit, hit);
        Assert.Equal(wantUnprotHit, hitUnprot);
        if (wantUnprot >= 0) Assert.Equal(wantUnprot, unprot);
    }

    [Fact]
    public void Provider_DefaultKeepsCarving()
    {
        var p = new JsonTocProvider(Path.Combine(Path.GetTempPath(), "nao_existe_" + Guid.NewGuid().ToString("N")));
        Assert.Null(p.Get("common.rpf"));
        Assert.False(p.PopulateTree);
    }
}
