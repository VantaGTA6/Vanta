#nullable enable
using System;
using System.IO;
using System.Linq;
using Vanta.Games.GTA6.Integration.Video;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Video;

public class BinkFilesTests
{
    static byte[] Video(string signature, int frames, int size)
    {
        var b = new byte[size];
        signature.Select(c => (byte)c).ToArray().CopyTo(b, 0);
        void U(int o, uint v) => BitConverter.TryWriteBytes(b.AsSpan(o), v);
        int at = signature.StartsWith("KB2") ? 48 : 44;
        foreach (var (o, v) in new[] { (4, (uint)size - 8), (8, (uint)frames), (16, (uint)frames), (20, 1920u), (24, 1080u), (28, 30u), (32, 1u), (40, 1u) }) U(o, v);
        U(at + 4, 48000 | 0x2000u << 16);
        U(at + 8, 5);
        U(at + 12, (uint)(at + 12 + 4 * (frames + 1)) | 1);
        for (int i = size - 16; i < size; i++) b[i] = (byte)i;
        return b;
    }

    [Fact]
    public void Scan_FindsEveryVideoAndSaveCopiesIt()
    {
        byte[] a = Video("KB2n", 60, 5000), c = Video("BIKi", 15, 4096);
        var file = new byte[4096 * 9];
        a.CopyTo(file, 4096 * 2);
        c.CopyTo(file, 4096 * 4);
        "KB2n"u8.CopyTo(file.AsSpan(4096 * 7)); // a signature alone is not a video
        using var s = new MemoryStream(file);
        var list = BinkFiles.Scan(s, "movies.rpf");
        Assert.Equal(new long[] { 4096 * 2, 4096 * 4 }, list.Select(v => v.Offset));
        Assert.Equal(TimeSpan.FromSeconds(2), list[0].Length);
        Assert.Equal((1920, 1080, 5000L, "video_2000_1920x1080.bk2"), (list[0].Width, list[0].Height, list[0].Size, list[0].Name));
        Assert.EndsWith(".bik", list[1].Name);
        var sound = Assert.Single(list[1].Sound);
        Assert.Equal((5u, 48000, true), (sound.Id, sound.SampleRate, sound.Stereo));

        string path = Path.Combine(Path.GetTempPath(), $"vanta-video-{Guid.NewGuid():N}.bk2");
        try
        {
            BinkFiles.Save(s, list[0], path);
            Assert.Equal(a, File.ReadAllBytes(path));
            Assert.False(File.Exists(path + ".part"));
        }
        finally { File.Delete(path); }
    }

    [SkippableFact]
    public void Game_MoviesAreListed()
    {
        TestEnv.RequireGame();
        string path = Path.Combine(TestEnv.GameDir, "movies.rpf");
        Skip.IfNot(File.Exists(path), "movies.rpf is not there");
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1);
        var list = BinkFiles.Scan(s, "movies.rpf");
        Assert.True(list.Count > 20, $"{list.Count}");
        Assert.True(list.Sum(v => v.Size) > 0.9 * s.Length, $"{list.Count} videos, {list.Sum(v => v.Size)} of {s.Length}");
        Assert.All(list, v => Assert.InRange(v.Length.TotalSeconds, 0.1, 3600));
    }
}
