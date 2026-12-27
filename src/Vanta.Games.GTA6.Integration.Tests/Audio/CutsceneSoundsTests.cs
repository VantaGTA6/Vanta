using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Forms.Explorer;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Audio;

/// <summary>The sound of a cutscene: its track by name, the order of the pieces, and playing in step with the picture.</summary>
public class CutsceneSoundsTests
{
    static CutsceneLines.Piece Said(float length, params (float From, float To, int Number)[] lines) =>
        new(length, lines.Select(l => new CutsceneLine(l.From, l.To, "MIS_EXT_" + l.Number, 1)).ToList());

    /// <summary>50 values a second: loud in the given seconds, quiet elsewhere.</summary>
    static float[] Voice(float seconds, params (float From, float To)[] loud) =>
        Enumerable.Range(0, (int)(seconds * 50)).Select(i => loud.Any(l => i / 50f >= l.From && i / 50f < l.To) ? -20f : -60f).ToArray();

    [Fact]
    public void A_scene_belongs_to_the_longest_beginning_of_its_name_with_a_track()
    {
        var tracks = new[] { "mis_ext", "mis_ext_two" }.SelectMany(n => new[] { n + ".l", n + ".r" })
            .ToDictionary(n => NameHash.Joaat(n) & 0x1FFF_FFFF, n => new CutsceneSounds.Track(n.Length, 1));
        Assert.Equal("mis_ext", CutsceneSounds.CutsceneOf(tracks, "cin@mis_ext_p1_t05_x1"));
        Assert.Equal("mis_ext_two", CutsceneSounds.CutsceneOf(tracks, "cin@mis_ext_two_p1_t05"));
        Assert.Null(CutsceneSounds.CutsceneOf(tracks, "cin@other_ext_p1_t05"));
        Assert.Equal(new CutsceneSounds.Track(9, 1), CutsceneSounds.Find(tracks, "mis_ext"));
    }

    [Theory]
    [InlineData("_p1m2_t03", "_p1_t03")]
    [InlineData("_p4_t00_b", "_p4_t00")]
    [InlineData("_p1_0m1a1_t02", "_p1_0a1_t02")]
    [InlineData("_p1_t04_x1", "_p1_t04_x1")]
    public void Versions_of_a_moment_share_its_place(string part, string moment) => Assert.Equal(moment, CutsceneSounds.Moment(part));

    [Fact]
    public void Pieces_go_in_the_order_of_the_numbers_of_their_lines()
    {
        // _x1 was cut out of the middle of the first part
        var parts = new Dictionary<string, List<CutsceneLines.Piece>>
        {
            ["_p1_t01"] = new() { Said(10f, (1f, 3f, 1), (5f, 7f, 2)), Said(8f, (2f, 4f, 5)) },
            ["_p1_t01_x1"] = new() { Said(4f, (1f, 2f, 3)) },
            ["_p2_t01"] = new() { Said(6f, (1f, 5f, 6)) },
        };
        var voice = Voice(28f, (1f, 3f), (5f, 7f), (11f, 12f), (16f, 18f), (23f, 27f));
        var places = CutsceneSounds.Arrange(CutsceneSounds.Numbered(parts), voice, 28.5f);
        Assert.Equal(new[] { (0f, 0f), (10f, 14f) }, places["_p1_t01"].Select(p => (p.Scene, p.Track)));
        Assert.Equal(10f, Assert.Single(places["_p1_t01_x1"]).Track);
        Assert.Equal(22f, Assert.Single(places["_p2_t01"]).Track);
        Assert.All(places.Values.SelectMany(p => p), p => Assert.True(p.Next && p.Fit > 0.9f));
    }

    [Fact]
    public void Voices_tell_the_order_when_the_names_do_not()
    {
        var parts = new Dictionary<string, List<CutsceneSounds.Piece>>
        {
            ["_p1_t01"] = new() { new(10f, new[] { (6f, 9f) }) },
            ["_p2_t01"] = new() { new(12f, new[] { (1f, 4f) }) },
        };
        var places = CutsceneSounds.Arrange(parts, Voice(22f, (1f, 4f), (18f, 21f)), 22f);
        Assert.All(places.Values, p => Assert.True(CutsceneSounds.Fits(p)));
        Assert.Null(CutsceneSounds.Fits(new CutsceneSounds.Place[] { new(0f, 0f, 9f, float.NaN) }));
        Assert.False(CutsceneSounds.Fits(new CutsceneSounds.Place[] { new(0f, 0f, 9f, 0.1f), new(9f, 9f, 2f, 1f) }));
        Assert.True(CutsceneSounds.Fits(new CutsceneSounds.Place[] { new(0f, 0f, 9f, 0.1f, true), new(9f, 9f, 2f, 0f) }));
        Assert.Equal((0f, 12f), (places["_p2_t01"][0].Track, places["_p1_t01"][0].Track));
        // too little track for the only part
        Assert.Empty(CutsceneSounds.Arrange(new Dictionary<string, List<CutsceneSounds.Piece>> { ["_p1_t01"] = new() { new(10f, Array.Empty<(float, float)>()) } }, Voice(3f), 3f));
    }

    [Fact]
    public void The_scene_gets_its_stretches_of_the_track_with_the_voices_in_the_middle()
    {
        var left = new AwcPcm(1, 48000, Enumerable.Repeat((short)1000, 48000 * 3).ToArray());
        var right = new AwcPcm(1, 48000, Enumerable.Repeat((short)2000, 48000 * 3).ToArray());
        var voice = new AwcPcm(1, 48000, Enumerable.Range(0, 48000 * 3).Select(i => (short)(i >= 96000 ? 10000 : 0)).ToArray());
        var mix = CutsceneSounds.Mix((left, right, voice), new CutsceneSounds.Place[] { new(0f, 2f, 1f, 1f), new(1f, 0f, 1f, 1f) });
        Assert.Equal((2, 48000, 96000), (mix.Channels, mix.SampleRate, mix.Frames));
        Assert.Equal(((short)8070, (short)9071), (mix.Samples[48000], mix.Samples[48001]));
        Assert.Equal(((short)1000, (short)2000), (mix.Samples[3 * 48000], mix.Samples[3 * 48000 + 1]));
        Assert.Equal(0, mix.Samples[0]); // starts without a click
    }

    [Fact]
    public void Sound_follows_the_picture()
    {
        // each sample says where it is: tenths of a millisecond
        var samples = new AudioSamples { Channels = 2, SampleRate = 48000, Samples = Enumerable.Range(0, 48000 * 3).SelectMany(i => new[] { (short)(i / 4.8), (short)(i / 4.8) }).ToArray() };
        var now = new SyncedSound.Clock(1.0, true, 1f);
        using var sound = new SyncedSound(samples, () => now, play: false);
        var chunk = new short[1920 * 2];
        void Hears(double seconds) { sound.Fill(chunk); Assert.InRange(chunk[^1] / 10000.0, seconds - 0.002, seconds + 0.002); }

        Hears(1.16); // three buffers of 40 ms wait before this one, which is 40 ms long itself
        now = now with { Time = 1.05 };
        Hears(1.20); // a little off: goes on without a jump
        now = now with { Time = 2.0 };
        Hears(2.16); // the user moved the timeline
        now = now with { Playing = false };
        sound.Fill(chunk);
        Assert.All(chunk, s => Assert.Equal(0, s));
        now = new(0.5, true, 2f);
        Hears(0.82); // twice as fast
        for (int i = 0; i < 8; i++) sound.Fill(chunk);
        Assert.All(chunk, s => Assert.Equal(0, s)); // the picture stands still
        now = now with { Time = 0.6 };
        sound.Muted = true;
        sound.Fill(chunk);
        Assert.All(chunk, s => Assert.Equal(0, s));
    }

    [SkippableFact]
    public void The_beach_scenes_fill_their_track()
    {
        string archive = Path.Combine(TestEnv.GameDir ?? "", "pack", "story000", "story000.rpf");
        Skip.IfNot(File.Exists(archive), "story pack not present");
        string banks = IndexStore.Find(AudioBankIndex.FileName(CutsceneCatalog.StoryArchive)), pieces = IndexStore.Find(CutsceneLines.FileName());
        Skip.If(banks == null || pieces == null, "no index of the sound of the story pack");
        var tracks = CutsceneSounds.Scan(archive, AudioBankIndex.Load(banks));
        var scenes = CutsceneLines.Load(pieces);
        var parts = new[] { "_p1_t05", "_p1_t05_x1", "_p2_t02", "_p3_t06" }.ToDictionary(p => p, p => scenes[NameHash.Joaat("air_beach_ext" + p)]);
        Assert.Equal("air_beach_ext", CutsceneSounds.CutsceneOf(tracks, "cin@air_beach_ext_p1_t05_x1"));
        var track = CutsceneSounds.Read(archive, CutsceneSounds.Find(tracks, "air_beach_ext"), "air_beach_ext");
        Assert.Equal(97.17, track.Left.Frames / 48000.0, 2);
        Assert.NotNull(track.Voice);
        var places = CutsceneSounds.Arrange(CutsceneSounds.Numbered(parts), CutsceneSounds.Loudness(track.Voice), track.Left.Frames / 48000f);
        Assert.Equal(4, places.Count);
        Assert.Equal(53f, places["_p3_t06"][0].Track, 1);
        Assert.All(places["_p1_t05"].Concat(places["_p3_t06"]).Where(p => p.Length > 20f), p => Assert.True(p.Fit > 0.8f));
    }
}
