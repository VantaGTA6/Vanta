#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Names;

/// <summary>The local learned-name cache, on invented words only (no game files, no third-party name lists).</summary>
public class LocalNameCacheTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "vanta_names_" + Guid.NewGuid().ToString("N"));

    string CachePath => Path.Combine(_dir, "names.local.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void Candidate_NamesAWantedHash_InEitherOrder()
    {
        var c = new LocalNameCache(CachePath);
        Assert.Equal(0, c.AddCandidate("vanta_alpha_prop", "xml"));
        Assert.Equal(1, c.AddWanted(NameHash.Joaat("vanta_alpha_prop"), "pso"));
        Assert.Equal(0, c.AddWanted(NameHash.Joaat("vanta_beta_prop"), "pso")); // no word for it yet
        Assert.Equal(1, c.AddCandidate("VANTA_BETA_PROP", "xml", sameFile: true));
        Assert.Equal("vanta_alpha_prop", c.Lookup(NameHash.Joaat("vanta_alpha_prop")));
        Assert.Equal("VANTA_BETA_PROP", c.Lookup(NameHash.Joaat("vanta_beta_prop")));
        Assert.Equal(LocalNameCache.EvidenceSameFile, c.Names.Single(n => n.Name == "VANTA_BETA_PROP").Evidence);
        // a word that matches nothing wanted is not a name
        c.AddCandidate("vanta_unwanted_word", "xml");
        Assert.Equal(2, c.Count);
    }

    [Fact]
    public void ExactCaseHash_IsMatched()
    {
        var c = new LocalNameCache(CachePath);
        uint exact = NameHash.JoaatExact("VantaFieldName");
        Assert.NotEqual(NameHash.Joaat("VantaFieldName"), exact);
        c.AddWanted(exact, "pso");
        Assert.Equal(1, c.AddCandidate("VantaFieldName", "pso", sameFile: true));
        Assert.Equal("VantaFieldName", c.Lookup(exact));
    }

    [Fact]
    public void Wanted29_MatchesAudioIds()
    {
        var c = new LocalNameCache(CachePath);
        uint full = NameHash.Joaat("vanta_door_squeak_02");
        c.AddWanted29(full & 0x1FFF_FFFF, "audio");
        Assert.Equal(1, c.AddCandidate("vanta_door_squeak_02", "meta"));
        Assert.Equal("vanta_door_squeak_02", c.Lookup(full));
    }

    [Fact]
    public void TwoWordsOnOneHash_AreDropped_UnlessVerified()
    {
        var c = new LocalNameCache(CachePath);
        uint h = NameHash.Joaat("vanta_one");
        c.AddWanted(h, "pso");
        c.AddCandidate("vanta_one", "xml");
        Assert.NotNull(c.Lookup(h));
        // simulate the collision directly through the private path: a second, different name for the same hash
        var collide = typeof(LocalNameCache).GetMethod("Set", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        collide.Invoke(c, new object[] { h, "vanta_other", "xml", LocalNameCache.EvidenceElsewhere });
        Assert.Null(c.Lookup(h));
        // a later plain candidate does not bring it back...
        c.AddCandidate("vanta_one", "xml");
        Assert.Null(c.Lookup(h));
        // ...a verified name does
        c.AddVerified("vanta_one", "audio");
        Assert.Equal("vanta_one", c.Lookup(h));
    }

    [Fact]
    public void SaveAndLoad_RoundTrip_AndRejectsEditedEntries()
    {
        var c = new LocalNameCache(CachePath);
        c.AddVerified("vanta_saved_name", "audio");
        c.Save();
        Assert.True(File.Exists(CachePath));
        var json = File.ReadAllText(CachePath);
        Assert.Contains("vanta_saved_name", json);
        // a hand-edited entry whose name no longer hashes to its key is skipped on load
        File.WriteAllText(CachePath, json.Replace("vanta_saved_name", "vanta_edited_nam"));
        Assert.Equal(0, LocalNameCache.Load(CachePath).Count);
        File.WriteAllText(CachePath, json);
        var back = LocalNameCache.Load(CachePath);
        Assert.Equal("vanta_saved_name", back.Lookup(NameHash.Joaat("vanta_saved_name")));
        Assert.Equal(LocalNameCache.EvidenceVerified, back.Names.Single().Evidence);
        // a missing or broken file gives an empty cache
        File.WriteAllText(CachePath, "{ not json");
        Assert.Equal(0, LocalNameCache.Load(CachePath).Count);
        Assert.Equal(0, LocalNameCache.Load(Path.Combine(_dir, "missing.json")).Count);
    }

    [Fact]
    public void Merge_AddsLocalNamesAfterNamesJson()
    {
        Directory.CreateDirectory(_dir);
        uint kept = NameHash.Joaat("vanta_json_name");
        var namesJson = Path.Combine(_dir, "names.json");
        File.WriteAllText(namesJson, $"{{\"names\":{{\"{kept:x8}\":[[\"vanta_json_name\",\"common\"]]}},\"exact\":{{}}}}");
        var cache = new LocalNameCache(CachePath);
        cache.AddVerified("vanta_local_only", "audio");
        cache.AddVerified("vanta_json_name", "audio");
        var d = NameDictionary.Load(namesJson);
        Assert.Equal(1, d.Merge(cache)); // the names.json hash is not counted again
        Assert.Equal("vanta_local_only", d.Lookup(NameHash.Joaat("vanta_local_only")));
        Assert.Equal("vanta_json_name", d.Lookup(kept));
        Assert.Equal(new[] { ("vanta_json_name", "common") }, d.All(kept).ToArray());

        var empty = NameDictionary.Empty();
        empty.Merge(cache);
        Assert.Equal(2, empty.NameCount);
    }

    [Fact]
    public void Integration_LoadsCacheWithoutNamesJson()
    {
        var cache = new LocalNameCache(CachePath);
        cache.AddVerified("vanta_integration_name", "audio");
        cache.Save();
        // with the real dumps folder (or none), so later tests still see names.json when it exists
        new NamesIntegration { DumpsDir = TestEnv.DumpsDir, CachePath = CachePath }.Register(null);
        Assert.Equal(1, NamesIntegration.LocalCache.Count);
        Assert.Equal("vanta_integration_name", NamesIntegration.Dictionary?.Lookup(NameHash.Joaat("vanta_integration_name")));
        Assert.Equal("vanta_integration_name", Vanta.Core.Utilities.JenkIndex.TryGetString(NameHash.JoaatExact("vanta_integration_name")));
    }

    [Fact]
    public void LearnBytes_ScansIdentifiersAndTextTables()
    {
        var c = new LocalNameCache(CachePath);
        c.AddWanted(NameHash.Joaat("vanta_scanned_word"), "pso");
        var bytes = Encoding.ASCII.GetBytes("\x01\x02vanta_scanned_word\0ab\0x/y/vanta_path.ext\0\xff");
        Assert.Equal(1, c.LearnBytes(bytes, "bin"));
        Assert.Contains("vanta_scanned_word", LocalNameCache.Identifiers(bytes));
        Assert.Contains("x/y/vanta_path.ext", LocalNameCache.Identifiers(bytes));
        Assert.DoesNotContain("ab", LocalNameCache.Identifiers(bytes));
        Assert.Equal(0, c.LearnBytes(null, "bin"));
    }

    [Fact]
    public void StoreApi_LearnSavesNewNames()
    {
        LearnedNameStore store = new LocalNameCache(CachePath);
        ((LocalNameCache)store).AddWanted(NameHash.Joaat("vanta_store_word"), "pso");
        Assert.Equal(1, store.Learn(null!, Encoding.ASCII.GetBytes("vanta_store_word\0")));
        Assert.True(File.Exists(store.FilePath));
        Assert.Contains("1 names", store.Status);
    }
}
