using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class RenderableCacheBudgetTests
{
    private static Texture TextureOf(string name) => Texture.Create(name,1,1,
        TextureFormat.R32G32B32A32F,new byte[16],false,TextureSamplerPreset.PointClamp);

    [Fact]
    public void BudgetRejectedSnapshotsExpireWithoutDiscardingActiveRetry()
    {
        var lookup=new RenderableCacheLookup<Texture,RenderableTexture>(8,1,new Renderer());
        var active=TextureOf("active");
        var stale=TextureOf("stale");
        lookup.RenderThreadSync(0);
        lookup.Get(stale);lookup.Get(active);
        lookup.LoadProc(null,100);
        Assert.Equal(0,lookup.CacheUse);
        Assert.Equal(2,lookup.CurrentCacheCount);
        lookup.RenderThreadSync(.9);
        var current=lookup.Get(active);
        lookup.LoadProc(null,100);
        lookup.RenderThreadSync(1.1);
        Assert.False(lookup.CacheItems.ContainsKey(stale));
        Assert.Same(current,lookup.CacheItems[active]);
        lookup.RenderThreadSync(2);
        Assert.Empty(lookup.CacheItems);
        Assert.Equal(0,lookup.CacheUse);
    }

    [Fact]
    public void ExactCapacityLoadsTextureAndAllowsSafeRetirement()
    {
        using var device=new Device(DriverType.Warp);
        var lookup=new RenderableCacheLookup<Texture,RenderableTexture>(16,1,new Renderer());
        var texture=TextureOf("exact budget");
        lookup.RenderThreadSync(0);
        var rendered=lookup.Get(texture);
        try
        {
            lookup.LoadProc(device,100);
            Assert.True(rendered.IsLoaded);
            Assert.NotNull(rendered.ShaderResourceView);
            Assert.Equal(16,lookup.CacheUse);
            lookup.RenderThreadSync(2);
            lookup.UnloadProc();
            lookup.RenderThreadSync(2);
            Assert.Empty(lookup.CacheItems);
            Assert.Equal(0,lookup.CacheUse);
        }
        finally{lookup.Clear();}
    }

    [Fact]
    public void RepeatedBudgetPressureDoesNotAccumulateExpiredEntriesAndRetrySucceeds()
    {
        using var device=new Device(DriverType.Warp);
        var lookup=new RenderableCacheLookup<Texture,RenderableTexture>(16,1,new Renderer());
        var active=TextureOf("retained");
        lookup.RenderThreadSync(0);
        var retained=lookup.Get(active);
        lookup.LoadProc(device,100);
        Assert.NotNull(retained.ShaderResourceView);
        double time=0;
        try
        {
            // 600 steps: ten seconds of repeated replacement/eviction at 60 fps.
            for(int frame=1;frame<=600;frame++)
            {
                time=frame/60.0;
                lookup.RenderThreadSync(time);
                Assert.Same(retained,lookup.Get(active));
                lookup.Get(TextureOf($"transient {frame}"));
                lookup.LoadProc(device,100);
                lookup.UnloadProc();
                Assert.Equal(16,lookup.CacheUse);
                Assert.InRange(lookup.CurrentCacheCount,1,63);
            }
            var retry=TextureOf("retry");
            var pending=lookup.Get(retry);
            lookup.LoadProc(device,100);
            Assert.False(pending.IsLoaded);
            lookup.RenderThreadSync(time+.95);
            Assert.Same(pending,lookup.Get(retry));
            lookup.LoadProc(device,100);
            lookup.RenderThreadSync(time+1.1);
            lookup.UnloadProc();
            lookup.RenderThreadSync(time+1.1);
            Assert.Equal(0,lookup.CacheUse);
            Assert.Same(pending,lookup.Get(retry));
            lookup.LoadProc(device,100);
            Assert.NotNull(pending.ShaderResourceView);
            Assert.Equal(16,lookup.CacheUse);
            Assert.Single(lookup.CacheItems);
        }
        finally{lookup.Clear();}
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClearReleasesTexturesStillWaitingInTransferQueues(bool preload)
    {
        using var device=new Device(DriverType.Warp);
        var lookup=new RenderableCacheLookup<Texture,RenderableTexture>(64,1,new Renderer());
        var texture=TextureOf("device reset");
        lookup.RenderThreadSync(0);
        lookup.LoadProc(device,100); // Set device for immediate uploads.
        var item=preload?lookup.GetImmediate(texture):lookup.Get(texture);
        if(!preload)
        {
            lookup.LoadProc(device,100);
            lookup.RenderThreadSync(2);
            lookup.UnloadProc(); // Removed from LoadedItems, awaiting render owner.
        }
        Assert.True(item.IsLoaded);
        Assert.NotNull(item.ShaderResourceView);
        try
        {
            lookup.Clear();
            Assert.Null(item.ShaderResourceView);
            Assert.False(item.IsLoaded);
            Assert.False(item.LoadQueued);
            lookup.LoadProc(device,100);
            Assert.Equal(0,lookup.CacheUse);
            Assert.Equal(0,lookup.CurrentLoadedCount);
            Assert.Empty(lookup.CacheItems);
        }
        finally{lookup.Clear();item.Unload();}
    }
}
