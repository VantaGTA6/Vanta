using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.RPF9;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Audio;

/// <summary>Audio banks found in an archive by their header (synthetic), and the Explorer's bank list from Vanta's index (game-gated).</summary>
public class AudioBankIndexTests(ITestOutputHelper output)
{
    static byte[] Bank(int body, bool first = false) =>
        AwcTests.BuildBank(new[] { (1u, new List<(byte, byte[])> { (AwcBank.ChData, new byte[body]) }) }, first);

    [Fact]
    public void Scan_FindsAlignedBanksWithTheirSize()
    {
        byte[] a = Bank(112), b = Bank(5008, first: true);
        // a bank kept inside another one's samples is not a bank of the archive
        var inner = AwcTests.BuildBank(new[] { (2u, new List<(byte, byte[])> { (AwcBank.ChData, Enumerable.Repeat(a, 40).SelectMany(x => x).ToArray()) }) });
        var file = new byte[0x40000];
        a.CopyTo(file, 0x1000);
        b.CopyTo(file, 0x3010);
        a.CopyTo(file, 0x8008); // not aligned
        inner.CopyTo(file, 0x10000);
        "ADAT"u8.CopyTo(file.AsSpan(0x30000)); // magic without a header
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, file);
            var found = AudioBankIndex.Scan(path);
            Assert.Equal(new[] { (0x1000L, (long)a.Length), (0x3010L, (long)b.Length), (0x10000L, (long)inner.Length) }, found);
            string table = path + ".json";
            AudioBankIndex.Save(table, "audio.rpf", found);
            Assert.Equal(found, AudioBankIndex.Load(table));
            File.Delete(table);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void BankSize_AsksForTheWholeHeader()
    {
        byte[] a = Bank(112);
        int header = BitConverter.ToInt32(a, 12);
        Assert.Equal(-header, AudioBankIndex.BankSize(a.AsSpan(0, 20)));
        Assert.Equal(a.Length, AudioBankIndex.BankSize(a));
    }

    [SkippableFact]
    public void Game_BanksOfVantasIndexOpen()
    {
        TestEnv.RequireGame();
        Skip.If(IndexStore.Find("audio.audiobanks.json") == null, "audio bank table not built");
        var manager = new Rpf9FileManager(new GTA6Game()) { Folder = TestEnv.GameDir };
        var previous = Rpf9File.TocProvider;
        try
        {
            Rpf9File.TocProvider = new ArchiveIndexTree(new[] { IndexStore.Folder }, null);
            manager.InitArchives(new[] { Path.Combine(TestEnv.GameDir, "audio.rpf") });
        }
        finally { Rpf9File.TocProvider = previous; }
        var banks = manager.AllArchives.SelectMany(a => a.AllEntries).OfType<Rpf9FileEntry>().Where(e => e.Name.EndsWith(".awc")).ToList();
        Assert.True(banks.Count > 1000, $"{banks.Count} banks");
        // every 200th bank that fits in memory opens and lists its sounds
        int opened = 0, sounds = 0;
        var sample = banks.Where((e, i) => i % 200 == 0 && e.GetFileSize() < 64 << 20).ToList();
        foreach (var e in sample)
        {
            var pack = manager.LoadAudioPack(e);
            Assert.NotNull(pack);
            opened++;
            sounds += pack.Audios.Count;
        }
        output.WriteLine($"{banks.Count} banks; {opened} opened, {sounds} sounds");
        Assert.True(sounds > 0);
    }
}
