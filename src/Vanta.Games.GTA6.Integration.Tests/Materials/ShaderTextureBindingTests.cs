using System;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX.Direct3D11;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class ShaderTextureBindingTests
{
    [Fact]
    public void SlotClearsPreviousBindingForMissingPendingAndFailedUpload()
    {
        using var srv = new ShaderResourceView(IntPtr.Zero);
        using var sampler = new SamplerState(IntPtr.Zero);
        var slot = new ShaderTexture("Albedo");
        var good = new RenderableTexture { IsLoaded = true, ShaderResourceView = srv, Sampler = sampler };
        void Bind()
        {
            Assert.Equal(ShaderTextureStatus.Loaded, slot.Update(good));
            Assert.Same(srv, slot.ShaderResourceView);
            Assert.Same(sampler, slot.SamplerState);
        }
        void AssertCleared()
        {
            Assert.Null(slot.ShaderResourceView);
            Assert.Null(slot.SamplerState);
        }
        Bind();
        Assert.Equal(ShaderTextureStatus.Missing,slot.Update((RenderableTexture)null));
        AssertCleared();
        Bind();
        Assert.Equal(ShaderTextureStatus.NotLoaded,slot.Update(new RenderableTexture()));
        AssertCleared();
        Bind();
        Assert.Equal(ShaderTextureStatus.Missing,slot.Update(new RenderableTexture { IsLoaded = true }));
        AssertCleared();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void DefaultShader_ClearsUnusedSlotsAndFailedAlbedo(int slots)
    {
        using var srv = new ShaderResourceView(IntPtr.Zero);
        using var sampler = new SamplerState(IntPtr.Zero);
        var shader = new DefaultShader();
        var maps = new[] { shader.AlbedoMap, shader.NormalMap, shader.ParamsMap, shader.NoiseMap,
            shader.TintMap, shader.AlbedoMap2, shader.NormalMap2, shader.ParamsMap2 };
        foreach(var map in maps) map.Update(srv,sampler);
        var mesh = new RenderableMesh { TextureCount = slots, Textures = new RenderableTexture[slots] };
        if (slots>0) mesh.Textures[0] = new RenderableTexture { IsLoaded = true };
        Assert.True(shader.UpdateMeshVars(mesh));
        Assert.All(maps, map=> {
            Assert.Null(map.ShaderResourceView);
            Assert.Null(map.SamplerState);
        });
    }
}
