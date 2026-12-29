using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Forms.Explorer;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Map;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Anim;

/// <summary>The part of the map around a cutscene: where the scene is, what is seen of it and how much memory it takes.</summary>
public class CutsceneSceneryTests
{
    static Matrix4x4 Place(float x, float y, float z, float turn = 0f) => Matrix4x4.CreateRotationZ(turn) * Matrix4x4.CreateTranslation(x, y, z);

    [Fact]
    public void Places_are_kept_as_they_were_read()
    {
        var places = new Dictionary<uint, Matrix4x4> { [NameHash.Joaat("air_beach")] = Place(1548.4618f, 1262.8823f, 2.851196f, 0.7f), [7] = Place(-3f, 4f, 5f) };
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "places.json");
        try
        {
            CutscenePlaces.Save(file, places);
            Assert.Equal(places.OrderBy(p => p.Key), CutscenePlaces.Load(file).OrderBy(p => p.Key));
        }
        finally { Directory.Delete(Path.GetDirectoryName(file)!, true); }
    }

    [Fact]
    public void A_variant_happens_where_its_scene_does()
    {
        var places = new Dictionary<uint, Matrix4x4> { [NameHash.Joaat("scene_a")] = Place(1, 2, 3), [NameHash.Joaat("scene_a_x2")] = Place(4, 5, 6) };
        Assert.Equal(new Vector3(1, 2, 3), CutscenePlaces.Find(places, "cin@scene_a")!.Value.Translation);
        Assert.Equal(new Vector3(4, 5, 6), CutscenePlaces.Find(places, "cin@scene_a_x2")!.Value.Translation);
        Assert.Equal(new Vector3(1, 2, 3), CutscenePlaces.Find(places, "cin@scene_a_x1")!.Value.Translation);
        Assert.Null(CutscenePlaces.Find(places, "cin@scene_b"));
        Assert.Null(CutscenePlaces.Find(places, "cin@scene_a_xb"));
    }

    [Fact]
    public void A_scene_left_at_the_zero_point_or_scaled_has_no_place()
    {
        Assert.True(CutscenePlaces.IsPlace(Place(10, 20, 3, 1f)));
        Assert.False(CutscenePlaces.IsPlace(Matrix4x4.Identity));
        Assert.False(CutscenePlaces.IsPlace(Matrix4x4.CreateScale(2f) * Place(10, 20, 3)));
        Assert.False(CutscenePlaces.IsPlace(default));
    }

    [Fact]
    public void Only_what_a_camera_sees_is_large_in_the_picture()
    {
        var view = new SceneScenery.View(Vector3.Zero, Vector3.UnitY, MathF.Tan(MathF.PI / 8f));
        Assert.Equal(0f, SceneScenery.Shows(view, new Vector3(0, -50, 0), 2f)); // behind
        Assert.Equal(0f, SceneScenery.Shows(view, new Vector3(100, 10, 0), 2f)); // beside
        Assert.True(SceneScenery.Shows(view, new Vector3(0, 10, 0), 2f) > SceneScenery.Shows(view, new Vector3(0, 100, 0), 2f));
        Assert.Equal(10f, SceneScenery.Shows(view, new Vector3(0, -1, 0), 2f)); // the camera is inside it
        Assert.True(SceneScenery.Shows(view, new Vector3(0, -50, 0), 49.99f) == 0f);
        Assert.True(SceneScenery.Shows(view, new Vector3(30, 30, 0), 20f) > 0f); // its edge comes in
    }

    [Fact]
    public void A_smaller_texture_is_the_lower_mips_of_the_same_one()
    {
        // 16 x 16 in blocks of 8 bytes: 128, 32, 8, 8 and 8 bytes
        var data = Enumerable.Range(0, 184).Select(i => (byte)i).ToArray();
        var full = new Texture { Name = "t", Format = TextureFormat.BC1, Width = 16, Height = 16, Depth = 1, MipLevels = 5, Stride = 32, Data = data };
        var half = TextureReduction.Reduce(full, 8);
        Assert.Equal((8, 8, 4, 16), (half.Width, half.Height, half.MipLevels, half.Stride));
        Assert.Equal(data[128..], half.Data);
        Assert.Same(full, TextureReduction.Reduce(full, 16));
        Assert.Same(full, TextureReduction.Reduce(full, 2)); // not a whole block
        var single = new Texture { Format = TextureFormat.BC1, Width = 16, Height = 16, Depth = 1, MipLevels = 1, Data = data };
        Assert.Same(single, TextureReduction.Reduce(single, 8));
    }

    [Theory]
    [InlineData(1024, 512, 10)]
    [InlineData(512, 2048, 10)]
    [InlineData(16, 16, 5)]
    [InlineData(300, 200, 6)]
    public void Reading_only_the_lower_mips_stops_where_the_reduction_does(int width, int height, int mips)
    {
        int bytes = Enumerable.Range(0, mips).Sum(m => Math.Max(1, ((width >> m) + 3) / 4) * Math.Max(1, ((height >> m) + 3) / 4) * 8);
        var full = new Texture { Format = TextureFormat.BC1, Width = (ushort)width, Height = (ushort)height, Depth = 1, MipLevels = (byte)mips, Stride = (ushort)((width + 3) / 4 * 8), Data = new byte[bytes] };
        foreach (int size in new[] { 1, 4, 8, 64, 512, 4096 })
        {
            int first = Rpf9File.FirstMip(width, height, mips - 1, size);
            var reduced = TextureReduction.Reduce(full, size);
            Assert.Equal((reduced.Width, reduced.Height, reduced.MipLevels), (width >> first, height >> first, mips - first));
        }
    }

    [Fact]
    public void Results_come_in_the_order_asked_and_a_slow_one_does_not_stop_the_others()
    {
        int reading = 0, most = 0, done = 0;
        using var others = new ManualResetEventSlim();
        int Read(int i)
        {
            int now = Interlocked.Increment(ref reading);
            lock (others) most = Math.Max(most, now);
            // the first waits until the rest of what may be read ahead is ready
            if (i == 0) Assert.True(others.Wait(TimeSpan.FromSeconds(20)));
            else if (Interlocked.Increment(ref done) == 11) others.Set();
            Interlocked.Decrement(ref reading);
            return i * 2;
        }
        Assert.Equal(Enumerable.Range(0, 50).Select(i => (i, i * 2)), OrderedReading.Run(Enumerable.Range(0, 50), Read, 3, CancellationToken.None));
        Assert.InRange(most, 2, 3);
    }

    [Fact]
    public void Nothing_is_still_being_read_after_the_caller_stops()
    {
        int reading = 0;
        int Read(int i) { Interlocked.Increment(ref reading); Thread.Sleep(5); Interlocked.Decrement(ref reading); return i; }
        Assert.Equal([0, 1], OrderedReading.Run(Enumerable.Range(0, 1000), Read, 4, CancellationToken.None).Take(2).Select(r => r.Result));
        Assert.Equal(0, Volatile.Read(ref reading));
        using var cancel = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() => { foreach (var r in OrderedReading.Run(Enumerable.Range(0, 1000), Read, 4, cancel.Token)) if (r.Item == 3) cancel.Cancel(); });
        Assert.Equal(0, Volatile.Read(ref reading));
        Assert.Throws<InvalidDataException>(() => OrderedReading.Run<int, int>([1], _ => throw new InvalidDataException(), 2, CancellationToken.None).ToList());
    }

    [Fact]
    public void Scenery_textures_are_shared_and_keep_the_sizes_the_effects_need()
    {
        var asked = new List<(ulong, int)>();
        var textures = new SceneryTextures((hash, size) => { asked.Add((hash, size)); return hash == 9 ? null : new Texture { Width = 8, Height = 8, Data = new byte[8] }; });
        var small = textures.For(64);
        var one = small(1);
        Assert.Same(one, small(1));
        Assert.Same(one, textures.For(256)(1)); // both take it whole up to the same size
        Assert.NotSame(one, textures.For(2048)(1));
        Assert.Null(small(9));
        Assert.Null(small(0));
        Assert.Equal([(1ul, SceneryTextures.Whole), (1ul, 2048), (9ul, SceneryTextures.Whole)], asked);
        Assert.True(SceneryTextures.MayReduce(1, 98)); // BC7
        Assert.False(SceneryTextures.MayReduce(1, 65)); // A8: its pixels are checked one by one
        Assert.False(SceneryTextures.MayReduce(0x7CDA8CB6C3AAF33F, 98)); // the curtains of the lit windows
    }

    [Fact]
    public void The_colours_of_a_texture_read_without_its_larger_mips_are_still_corrected()
    {
        var info = new EtpfTextureInfo { Width = 1024, Height = 512, Slices = 1, W1 = 99u << 3 };
        Texture Read(int w, int h) => new() { Name = "t", Format = TextureFormat.BC7, Width = (ushort)w, Height = (ushort)h, Depth = 1, MipLevels = 1, Data = new byte[16] };
        Assert.Equal(TextureFormat.BC7SRGB, AlbedoColorSpacePreview.RestoreSrgb(Read(1024, 512), info).Format);
        Assert.Equal(TextureFormat.BC7SRGB, AlbedoColorSpacePreview.RestoreSrgb(Read(256, 128), info).Format);
        Assert.Equal(TextureFormat.BC7, AlbedoColorSpacePreview.RestoreSrgb(Read(256, 256), info).Format);
        Assert.Equal(TextureFormat.BC7, AlbedoColorSpacePreview.RestoreSrgb(Read(2048, 1024), info).Format);
    }

    [Fact]
    public void A_stand_in_row_of_colours_gives_way_to_the_first_real_one()
    {
        static byte[] Rgba(IEnumerable<uint> colours) => colours.SelectMany(c => new[] { (byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)255 }).ToArray();
        uint[] standIn = [0x663f57, 0x7e7700, 0x6d5549, 0x0000ff, 0x00ff00, 0x00fefe, 0x00ffff, 0xff0000, 0xff00ff, 0xff8000, 0x818181, 0xda949a, 0xffbbff, 0xffbbff, 0xffbbff, 0xffbbff];
        uint[] real = Enumerable.Range(0, 16).Select(i => 0x303030u + (uint)i).ToArray();
        var shop = Gta6DrawableDecoder.WithoutMarkerColours(new Gta6EmbeddedTexture(1, 48, 1, Rgba([.. standIn, .. real, .. standIn]))).Rgba;
        Assert.Equal(Rgba(real), shop.Take(64));
        var alone = Gta6DrawableDecoder.WithoutMarkerColours(new Gta6EmbeddedTexture(1, 16, 1, Rgba(standIn))).Rgba;
        Assert.All(alone.Take(40), b => Assert.Equal(255, b));
        Assert.Equal(0x81, alone[40]);
    }

    [Fact]
    public void Marker_colours_of_a_room_become_white_and_the_others_stay()
    {
        static byte[] Rgba(params uint[] colours) => colours.SelectMany(c => new[] { (byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)255 }).ToArray();
        var room = new Gta6EmbeddedTexture(1, 6, 1, Rgba(0x663f57, 0x0000ff, 0x00ff00, 0xff0000, 0xff00ff, 0xff8000));
        Assert.Equal(Rgba(0x663f57, 0xffffff, 0xffffff, 0xffffff, 0xffffff, 0xffffff), Gta6DrawableDecoder.WithoutMarkerColours(room).Rgba);
        var painted = new Gta6EmbeddedTexture(1, 4, 1, Rgba(0x663f57, 0xff0000, 0x0000ff, 0x202020));
        Assert.Same(painted, Gta6DrawableDecoder.WithoutMarkerColours(painted));
    }

    [Fact]
    public void A_flat_sheet_with_bones_is_a_marker_not_a_body()
    {
        static Piece With(int bones, Vector3 half) => new()
        {
            Skeleton = bones == 0 ? null : new Skeleton { Bones = new Bone[bones] },
            BoundingBox = new BoundingBox(-half, half),
        };
        Assert.True(CutsceneViewerForm.IsPlaceholder(With(179, new Vector3(12.5f, 12.5f, 0f))));
        Assert.False(CutsceneViewerForm.IsPlaceholder(With(179, new Vector3(0.6f, 0.4f, 0.9f))));
        Assert.False(CutsceneViewerForm.IsPlaceholder(With(0, new Vector3(12.5f, 12.5f, 0f))));
    }

    [SkippableFact]
    public void The_beach_scene_is_in_the_ice_cream_shop()
    {
        string archive = Path.Combine(TestEnv.GameDir ?? "", "pack", "story000", "story000.rpf");
        Skip.IfNot(File.Exists(archive), "story pack not present");
        string index = IndexStore.Find(IndexStore.Stem(CutsceneCatalog.StoryArchive) + ".json");
        var map = new MapDump(MapIntegration.FindMapDir(TestEnv.DumpsDir) ?? "");
        Skip.If(index == null || !File.Exists(map.InteriorsPath), "no index of the story pack and the map");
        var known = IndexStore.Find(CutscenePlaces.FileName());
        var place = CutscenePlaces.Find(known != null ? CutscenePlaces.Load(known) : CutscenePlaces.Scan(archive, ArchiveIndex.Load(index)), "cin@air_beach_ext_p1_t05");
        Assert.NotNull(place);
        Assert.True(Vector3.Distance(place.Value.Translation, new Vector3(1548.46f, 1262.88f, 2.85f)) < 0.1f);
        var parts = new SceneScenery(map).Around([Vector3.Transform(new Vector3(8.6f, 2.8f, 0.6f), place.Value)]);
        Assert.Contains(parts, p => p.Name == "int_del_15_room_shell" && p.Distance < 10f);
        Assert.Equal(parts.Count, parts.Distinct().Count());
        Assert.DoesNotContain(parts, p => p.Name.EndsWith("_slod") && p.Distance < 60f);
    }

    [Fact]
    public void The_words_tell_the_language_of_the_texts()
    {
        uint a = NameHash.Joaat("LINE_1"), b = NameHash.Joaat("LINE_2"), other = NameHash.Joaat("MENU");
        var tables = new List<IReadOnlyDictionary<uint, string>>
        {
            new Dictionary<uint, string> { [a] = "Were you at the shop?" }, new Dictionary<uint, string> { [b] = "~z~What is this?~n~You!", [other] = "x" }, new Dictionary<uint, string> { [other] = "the you and" },
            new Dictionary<uint, string> { [a] = "Você foi na loja?" }, new Dictionary<uint, string> { [b] = "O que é isso?~n~Você!" },
            new Dictionary<uint, string> { [a] = "¿Fuiste a la tienda?" }, new Dictionary<uint, string> { [b] = "¿Qué es esto?" },
        };
        var (english, portuguese) = CutsceneLines.Texts(tables, new HashSet<uint> { a, b });
        Assert.Equal(("Were you at the shop?", "What is this? You!", 2), (english[a], english[b], english.Count));
        Assert.Equal(("Você foi na loja?", "O que é isso? Você!", 2), (portuguese[a], portuguese[b], portuguese.Count));
    }

    [Fact]
    public void Lines_are_kept_and_shown_at_their_time_in_the_language_of_the_window()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "lines.json");
        var scenes = new Dictionary<uint, List<CutsceneLines.Piece>> { [NameHash.Joaat("scene_a")] = new() { new(10f, new() { new(2f, 3f, "LINE_0", 7) }), new(4f, new() { new(1.5f, 3.25f, "LINE_1", 7, "Hey!", "Oi!") }) } };
        try
        {
            CutsceneLines.Save(file, scenes);
            var again = CutsceneLines.Load(file);
            // the second piece starts where the first ends; a line without text is not shown
            Assert.Equal(new CutsceneLine(11.5f, 13.25f, "LINE_1", 7, "Hey!", "Oi!"), Assert.Single(CutsceneLines.Find(again, "cin@scene_a")));
            Assert.Empty(CutsceneLines.Find(again, "cin@scene_b"));
        }
        finally { Directory.Delete(Path.GetDirectoryName(file)!, true); }

        CutsceneSubtitle[] lines = { new(1f, 3f, "lucia", "Hey!", "Oi!"), new(2f, 4f, null, "Only English", null) };
        Assert.Equal("", PreviewForm.SubtitleAt(lines, 0.5f, true));
        Assert.Equal("Lucia: Oi!", PreviewForm.SubtitleAt(lines, 1f, true));
        Assert.Equal("Lucia: Hey!", PreviewForm.SubtitleAt(lines, 1f, false));
        Assert.Equal("Lucia: Oi!\nOnly English", PreviewForm.SubtitleAt(lines, 2.5f, true));
        Assert.Equal("", PreviewForm.SubtitleAt(lines, 4f, true));
    }

    [SkippableFact]
    public void What_is_said_in_the_beach_scene_fits_its_length()
    {
        string archive = Path.Combine(TestEnv.GameDir ?? "", "pack", "story000", "story000.rpf");
        Skip.IfNot(File.Exists(archive), "story pack not present");
        string index = IndexStore.Find(IndexStore.Stem(CutsceneCatalog.StoryArchive) + ".json");
        Skip.If(index == null, "no index of the story pack");
        var lines = CutsceneLines.Find(CutsceneLines.Scan(archive, ArchiveIndex.Load(index)), "cin@air_beach_ext_p1_t05");
        Assert.Equal(20, lines.Count);
        Assert.Equal(("AIR_BEACH_EXT_1", "Hey guys!", "Oi, gente!"), (lines[0].Label, lines[0].English, lines[0].Portuguese));
        // the scene is three parts of 5.7, 35.4 and 7.4 seconds: 48.57 in all
        Assert.Equal(5.7f + 0.9167f, lines[0].Start, 2);
        Assert.All(lines.Zip(lines.Skip(1)), p => Assert.True(p.Second.Start >= p.First.End));
        Assert.InRange(lines[^1].End, 48f, 48.57f);
    }
}
