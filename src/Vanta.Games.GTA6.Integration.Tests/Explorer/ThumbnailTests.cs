using System;
using System.Drawing;
using Vanta.Core.Engine;
using Vanta.Forms.Explorer;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Explorer;

public class ThumbnailTests
{
    [Fact]
    public void ModelIsDrawnCentredOnTransparency()
    {
        // A cross of two quads, seen the same from every side.
        float[] t = { -1,0,-1, 1,0,-1, 1,0,1, -1,0,-1, 1,0,1, -1,0,1, 0,-1,-1, 0,1,-1, 0,1,1, 0,-1,-1, 0,1,1, 0,-1,1 };
        using var image = ModelThumbnail.Render(t, 64);
        Assert.Equal(new Size(64, 64), image.Size);
        Assert.Equal(255, image.GetPixel(32, 32).A);
        Assert.Equal(0, image.GetPixel(0, 0).A);
    }

    [Fact]
    public void NothingToDrawGivesNoPicture()
    {
        Assert.Null(ModelThumbnail.Render((PiecePack)null!, 64));
        Assert.Null(ModelThumbnail.Render(ReadOnlySpan<float>.Empty, 64));
        Assert.Null(ModelThumbnail.Render(new float[9], 64));
    }

    [Theory]
    [InlineData(2048, 1024, 12, 128, 4)]
    [InlineData(100, 100, 7, 128, 0)]
    [InlineData(2048, 2048, 1, 128, 0)]
    public void SmallestMipThatStillFills(int w, int h, int mips, int wanted, int mip) => Assert.Equal(mip, TextureBitmap.MipFor(w, h, mips, wanted));

    [Fact]
    public void LeastRecentlyUsedGivesItsSlotAway()
    {
        using var cache = new ThumbnailCache(2);
        cache.SetTheme(Theme.Get(Theme.Resolve("dark", false)));
        using var image = new Bitmap(ThumbnailCache.TileSize, ThumbnailCache.TileSize);
        int a = cache.Add("a", image), b = cache.Add("b", image);
        Assert.NotEqual(a, b);
        Assert.True(cache.TryGet("a", out _));
        Assert.Equal(b, cache.Add("c", image));
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out int slot));
        Assert.Equal(a, slot);
    }

    [Fact]
    public void FileWithoutPictureIsNotAskedAgain()
    {
        using var cache = new ThumbnailCache(2);
        Assert.Equal(-1, cache.Add("a", null!));
        Assert.True(cache.TryGet("a", out int slot));
        Assert.Equal(-1, slot);
    }
}
