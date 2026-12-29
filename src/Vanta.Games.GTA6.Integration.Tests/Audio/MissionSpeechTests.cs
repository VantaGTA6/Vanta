using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Forms.Explorer;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;
using Xunit.Abstractions;

namespace Vanta.Games.GTA6.Integration.Tests.Audio;

/// <summary>What is said in the missions: the conversation files, the names, the sound of each line and how the list is searched.</summary>
public class MissionSpeechTests(ITestOutputHelper output)
{
    const ulong Hole = 0xaaaa_aaaa_aaaa_aaaa;

    /// <summary>A conversation file: one conversation of two speakers, with a line for each entry.</summary>
    static byte[] File(uint mission, uint[] speakers, params (string Voice, string Label, int Take, int Speaker)[] lines)
    {
        // the blocks: a pointer is the number of its block (from 1) in the low 12 bits and the place in it from bit 20
        static ulong To(int block, int at) => (ulong)(uint)((at << 20) | block);
        var text = new MemoryStream();
        int Text(string s) { int at = (int)text.Length; text.Write(Encoding.ASCII.GetBytes(s + "\0")); return at; }
        byte[] Block(int size, Action<BinaryWriter, Action<int>> write)
        {
            var b = new MemoryStream(new byte[size]);
            var w = new BinaryWriter(b);
            write(w, at => b.Position = at);
            return b.ToArray();
        }
        var line = Block(64 * lines.Length, (w, at) =>
        {
            for (int i = 0; i < lines.Length; i++)
            {
                at(64 * i); w.Write(To(4, 40 * i)); w.Write(1);
                at(64 * i + 0x18); w.Write(lines[i].Speaker);
                at(64 * i + 0x3c); w.Write((ushort)lines[i].Take);
            }
        });
        var conversation = Block(88, (w, at) =>
        {
            at(0x10); w.Write(To(3, 0)); w.Write(speakers.Length);
            at(0x20); w.Write(To(1, 0)); w.Write(lines.Length);
            at(0x30); w.Write(77u); w.Write(mission);
        });
        var speaker = Block(20 * speakers.Length, (w, at) => { for (int i = 0; i < speakers.Length; i++) { at(20 * i); w.Write(speakers[i]); w.Write(i); } });
        var subtitle = Block(40 * lines.Length, (w, at) =>
        {
            for (int i = 0; i < lines.Length; i++) { at(40 * i); w.Write(To(5, Text(lines[i].Voice))); w.Write(To(5, Text(lines[i].Label))); }
        });
        var blocks = new (uint Hash, byte[] Data)[] { (0x06a04d25, line), (0xedaf33b4, conversation), (0x1638fdaa, speaker), (0x7622c7f9, subtitle), (0x10, text.ToArray()) };
        var psin = new MemoryStream();
        var o = new BinaryWriter(psin);
        o.Write(0L);
        foreach (var (hash, data) in blocks) { o.Write(hash); o.Write(data.Length); o.Write(Hole); }
        foreach (var (_, data) in blocks) { while (psin.Length % 16 != 0) o.Write((byte)0); o.Write(data); }
        var lsch = new MemoryStream();
        o = new BinaryWriter(lsch);
        foreach (var (hash, size) in new[] { (0x06a04d25u, 64), (0xedaf33b4u, 88), (0x1638fdaau, 20), (0x7622c7f9u, 40) }) { o.Write((ulong)hash); o.Write(0L); o.Write(Hole); o.Write(size); o.Write(0); }
        var file = new MemoryStream();
        void Section(string magic, ReadOnlySpan<byte> data)
        {
            file.Write(Encoding.ASCII.GetBytes(magic));
            file.Write(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(data.Length + 8)));
            file.Write(data);
        }
        Section("PSIN", psin.ToArray().AsSpan(8));
        Section("LSCH", lsch.ToArray());
        return file.ToArray();
    }

    [Fact]
    public void A_conversation_file_gives_its_lines_with_who_says_them()
    {
        uint[] who = { NameHash.Joaat("lucia"), NameHash.Joaat("mis_guard") };
        var lines = MissionSpeech.Read(Meta7a.ParsePso(File(9, who, ("MIS_ONEAU_AAAA", "MIS_ONE_HI_1", 1, 1), ("MIS_ONEAU_AAAB", "MIS_ONE_HI_02", 2, 0), ("MIS_ONEAU_AAAC", "MIS_ONE_HI_3", 1, 5))));
        Assert.Equal(new[]
        {
            new MissionSpeech.Entry("MIS_ONEAU_AAAA", "MIS_ONE_HI_1", 1, who[1], 77, 9),
            new MissionSpeech.Entry("MIS_ONEAU_AAAB", "MIS_ONE_HI_02", 2, who[0], 77, 9),
            new MissionSpeech.Entry("MIS_ONEAU_AAAC", "MIS_ONE_HI_3", 1, 0, 77, 9),
        }, lines);
        Assert.Empty(MissionSpeech.Read(null));
    }

    [Fact]
    public void A_mission_is_named_after_its_voice_codes()
    {
        static MissionSpeech.Entry Line(string voice, uint mission) => new(voice, "X", 1, 0, 0, mission);
        uint one = NameHash.Joaat("MIS_ONEAU");
        var names = MissionSpeech.Missions(new[] { Line("SHARED_AAAA", one), Line("SHARED_AAAB", one), Line("MIS_ONEAU_AAAA", one), Line("MIS_TWOAUD_AAAA", 5), Line("ALONE", 6) });
        Assert.Equal("MIS_ONE", names[one]);
        Assert.Equal("MIS_TWO", names[5]);
        Assert.Equal("ALONE", names[6]);
    }

    [Fact]
    public void Speakers_get_the_names_of_actors_and_the_names_said()
    {
        var wanted = new[] { "brian_heder", "judd_beaven", "cs_vogel", "zach", "the_man" }.Select(NameHash.Joaat).ToHashSet();
        var names = MissionSpeech.SpeakerNames(wanted, new[] { "cts_brian_heder", "vogel" }, new[] { "Ask Judd Beaven. The man is with Zach's brother." });
        Assert.Equal("brian_heder", names[NameHash.Joaat("brian_heder")]);
        Assert.Equal("vogel", names[NameHash.Joaat("cs_vogel")]);
        Assert.Equal("judd_beaven", names[NameHash.Joaat("judd_beaven")]);
        Assert.False(names.ContainsKey(NameHash.Joaat("the_man")));
    }

    [Theory]
    [InlineData("ie_lgtow_manny", "manny")]
    [InlineData("ie_lgtower", "ie_lgtower")]
    [InlineData("lucia", "lucia")]
    public void A_minor_character_loses_the_name_of_its_mission(string name, string shown) =>
        Assert.Equal(shown, MissionSpeech.WithoutMission(name, new[] { "IE", "IE_LGTOW", "LUCIA" }.Skip(1)));

    static readonly SpeechLine[] Lines =
    {
        new("MIS_ONE_HI_1", "MIS_ONE", "brian_heder", 1, "Hey there", "Oi, você", 10, 20, 1),
        new("MIS_ONE_HI_2", "MIS_ONE", "mis_one_guard", 1, "Stop!", "Parado!", 0, 0, 2),
        new("MIS_TWO_HI_1", "MIS_TWO", null, 2, "Only English here", null, 30, 5, 3),
    };

    [Fact]
    public void Lines_are_found_by_text_character_mission_or_code()
    {
        static string[] Find(string search, string? mission = null, string? speaker = null, bool sound = false, bool pt = true) =>
            SpeechText.Find(Lines, search, mission, speaker, sound, pt).Select(l => l.Label).ToArray();
        Assert.Equal(new[] { "MIS_ONE_HI_1" }, Find("VOCÊ brian"));
        Assert.Empty(Find("você", pt: false));
        Assert.Equal(new[] { "MIS_TWO_HI_1" }, Find("english"));
        Assert.Equal(new[] { "MIS_ONE_HI_1", "MIS_TWO_HI_1" }, Find("", sound: true));
        Assert.Equal(new[] { "MIS_ONE_HI_2" }, Find("", "MIS_ONE", "Guard"));
        Assert.Equal(new[] { "MIS_TWO_HI_1" }, Find("two_hi"));
    }

    [Fact]
    public void Names_are_shown_as_one_reads_them()
    {
        Assert.Equal(new[] { "Brian Heder", "Guard", "" }, Lines.Select(SpeechText.Speaker));
        Assert.Equal("Ie", SpeechText.Speaker(Lines[0] with { Speaker = "ie", Mission = "IE_X" }));
    }

    [Fact]
    public void The_list_is_kept_as_it_was_read()
    {
        string path = Path.GetTempFileName();
        try
        {
            MissionSpeech.Save(path, Lines);
            Assert.Equal(Lines, MissionSpeech.Load(path));
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public void A_sound_is_found_in_the_first_bank_that_has_it_and_read_from_there()
    {
        uint id = MissionSpeech.SoundId("MIS_ONEAU_AAAA", 1);
        Assert.Equal(NameHash.Joaat("mis_oneau_aaaa_01") & 0x1fffffff, id);
        static byte[] Bank(params uint[] ids) => AwcTests.BuildBank(ids.Select(i => (i, new List<(byte, byte[])> { (AwcBank.ChData, new byte[64]) })).ToList());
        // the second bank has more sounds than the usual read covers
        byte[] a = Bank(5), b = Bank(Enumerable.Range(100, 1500).Select(i => (uint)i).Append(id).ToArray()), c = Bank(id);
        string path = Path.GetTempFileName();
        try
        {
            System.IO.File.WriteAllBytes(path, a.Concat(b).Concat(c).ToArray());
            var banks = new List<(long, long)> { (0, a.Length), (a.Length, b.Length), (a.Length + b.Length, c.Length) };
            Assert.Equal((a.Length, b.Length), Assert.Single(AudioBankIndex.Find(path, banks, new HashSet<uint> { id })).Value);
            Assert.Null(MissionSpeech.Open(path, Lines[1]));
        }
        finally { System.IO.File.Delete(path); }
    }

    [SkippableFact]
    public void Game_lines_have_a_text_and_most_a_sound_as_long_as_it()
    {
        TestEnv.RequireGame();
        Skip.If(IndexStore.Find(MissionSpeech.FileName()) == null, "the lines were not read yet");
        var lines = MissionSpeech.Load(IndexStore.Find(MissionSpeech.FileName())!);
        output.WriteLine($"{lines.Count} lines, {lines.Count(l => l.HasSound)} with sound, {lines.Count(l => l.Speaker != null)} with a speaker");
        Assert.True(lines.Count > 100_000);
        Assert.True(lines.Count(l => l.English != null) > 0.95 * lines.Count);
        Assert.True(lines.Count(l => l.HasSound) > 0.8 * lines.Count);
        string archive = Path.Combine(TestEnv.GameDir!, CutsceneCatalog.StoryArchive);
        var letters = new List<double>();
        foreach (var line in lines.Where(l => l.HasSound && l.English?.Length > 20).Where((_, i) => i % 3000 == 0))
        {
            var sound = MissionSpeech.Open(archive, line);
            Assert.True(sound?.CanPlay);
            Assert.Equal(line.Label, sound!.Name);
            letters.Add(line.English.Length / sound.Duration);
        }
        letters.Sort();
        // people say some 15 letters a second
        Assert.InRange(letters[letters.Count / 2], 10, 22);
    }
}
