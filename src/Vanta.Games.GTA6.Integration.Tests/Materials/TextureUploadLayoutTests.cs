using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class TextureUploadLayoutTests
{
    [Fact]
    public void RejectsIncompleteMipAndSliceLayoutsBeforeNativeUpload()
    {
        var texture = Texture.Create("fixture", 1, 4, TextureFormat.A8B8G8R8, new byte[55], false, TextureSamplerPreset.PointClamp);
        texture.MipLevels = 3;
        texture.Depth = 2;
        var render = new RenderableTexture();
        render.Init(texture);
        render.Load(null);
        Assert.Contains("Incomplete payload: Expected at least 56 bytes; got 55", render.UploadError);
        Assert.Null(render.Texture2D);
        Assert.Null(render.ShaderResourceView);

        // The old loader silently reduced the mip count on a single-slice texture.
        texture.Depth = 1;
        texture.Data = new byte[24];
        render.Load(null);
        Assert.Contains("Incomplete payload: Expected at least 28 bytes; got 24", render.UploadError);
        Assert.Null(render.Texture2D);

        texture.IsCube = true;
        texture.Width = texture.Height = 4;
        texture.Data = new byte[503];
        render.Load(null);
        Assert.Contains("Incomplete payload: Expected at least 504 bytes; got 503", render.UploadError);
        Assert.Null(render.ShaderResourceView);
    }

    [Fact]
    public void RejectsImpossibleMetadataAndPitchBeforeNativeUpload()
    {
        var texture = Texture.Create("fixture", 1, 1, TextureFormat.R32G32B32A32F, new byte[16], false, TextureSamplerPreset.PointClamp);
        var render = new RenderableTexture();
        render.Init(texture);

        texture.MipLevels = 0;
        render.Load(null);
        Assert.Contains("Invalid metadata", render.UploadError);
        texture.MipLevels = 2;
        render.Load(null);
        Assert.Contains("Mip count exceeds", render.UploadError);

        texture.MipLevels = 1;
        texture.Width = texture.Height = 16384; // 4 GiB for this format (previous unchecked overflow to zero)
        render.Load(null);
        Assert.Contains("Invalid texture pitch", render.UploadError);

        texture.Width = texture.Height = 1;
        texture.Depth = 2049;
        render.Load(null);
        Assert.Contains("Invalid metadata", render.UploadError);
        texture.IsCube = true;
        texture.Width = 2;
        render.Load(null);
        Assert.Contains("Invalid metadata", render.UploadError);
        Assert.Null(render.Texture2D);
        Assert.Null(render.ShaderResourceView);
    }

    [SkippableFact]
    public void WarpCompressedSubresourcesRetainBlockSizedMips()
    {
        Device device = null;
        try { device = new Device(DriverType.Warp, DeviceCreationFlags.None); }
        catch (Exception ex) { Skip.If(true, "WARP unavailable: " + ex.Message); }
        using (device)
        {
            // BC1 retains a full 8-byte block even for 2x2 and 1x1 mips.
            int[] lengths = [32, 8, 8, 8];
            var payload = lengths.SelectMany((length, mip) => Enumerable.Repeat((byte)(32 + mip), length)).ToArray();
            var texture = Texture.Create("fixture_bc1", 8, 8, TextureFormat.BC1, payload, false, TextureSamplerPreset.PointClamp);
            texture.MipLevels = 4;
            var render = new RenderableTexture();
            try
            {
                render.Init(texture);
                render.Load(device);
                Assert.Null(render.UploadError);
                Assert.NotNull(render.ShaderResourceView);
                var spec = render.Texture2D.Description;
                Assert.Equal(4, spec.MipLevels);
                spec.BindFlags = BindFlags.None;
                spec.OptionFlags = ResourceOptionFlags.None;
                spec.Usage = ResourceUsage.Staging;
                spec.CpuAccessFlags = CpuAccessFlags.Read;
                using var staging = new Texture2D(device, spec);
                var ctx = device.ImmediateContext;
                ctx.CopyResource(render.Texture2D, staging);
                for (int mip = 0; mip < 4; mip++)
                {
                    int blockRows = mip == 0 ? 2 : 1;
                    int rowLength = mip == 0 ? 16 : 8;
                    var map = ctx.MapSubresource(staging, mip, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
                    try
                    {
                        byte[] row = new byte[rowLength];
                        for (int y = 0; y < blockRows; y++)
                        {
                            Marshal.Copy(map.DataPointer + y * map.RowPitch, row, 0, row.Length);
                            Assert.All(row, b => Assert.Equal(32 + mip, (int)b));
                        }
                    }
                    finally { ctx.UnmapSubresource(staging, mip); }
                }
                texture.Data = payload[..^1];
                render.Load(device);
                Assert.Contains("Incomplete payload: Expected at least 56 bytes; got 55", render.UploadError);
                Assert.Null(render.ShaderResourceView);
            }
            finally { render.Unload(); }
        }
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarpPreservesEverySliceAndMipAndRejectsTruncationWithoutStaleResource(bool cube)
    {
        Device device = null;
        try { device = new Device(DriverType.Warp, DeviceCreationFlags.None); }
        catch (Exception ex) { Skip.If(true, "WARP unavailable: " + ex.Message); }
        using (device)
        {
            int width = cube ? 4 : 1;
            const int height = 4, mips = 3;
            int slices = cube ? 6 : 2;
            var payload = new List<byte>();
            for (int slice = 0; slice < slices; slice++)
                for (int mip = 0; mip < mips; mip++)
                {
                    int count = Math.Max(1, width >> mip) * Math.Max(1, height >> mip) * 4;
                    payload.AddRange(Enumerable.Repeat((byte)(17 + 7 * (slice * mips + mip)), count));
                }
            var texture = Texture.Create("fixture", (ushort)width, height, TextureFormat.A8B8G8R8, payload.ToArray(), false, TextureSamplerPreset.PointClamp);
            texture.IsCube = cube;
            texture.Depth = (ushort)slices;
            texture.MipLevels = mips;
            var render = new RenderableTexture();
            try
            {
                render.Init(texture);
                render.Load(device);
                Assert.Null(render.UploadError);
                Assert.NotNull(render.ShaderResourceView);
                var spec = render.Texture2D.Description;
                Assert.Equal(slices, spec.ArraySize);
                Assert.Equal(mips, spec.MipLevels);
                spec.BindFlags = BindFlags.None;
                spec.OptionFlags = ResourceOptionFlags.None;
                spec.Usage = ResourceUsage.Staging;
                spec.CpuAccessFlags = CpuAccessFlags.Read;
                using var staging = new Texture2D(device, spec);
                var ctx = device.ImmediateContext;
                ctx.CopyResource(render.Texture2D, staging);
                for (int slice = 0; slice < slices; slice++)
                    for (int mip = 0; mip < mips; mip++)
                    {
                        int index = slice * mips + mip;
                        int rowLength = Math.Max(1, width >> mip) * 4;
                        int rows = Math.Max(1, height >> mip);
                        var map = ctx.MapSubresource(staging, index, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
                        try
                        {
                            byte[] row = new byte[rowLength];
                            for (int y = 0; y < rows; y++)
                            {
                                Marshal.Copy(map.DataPointer + y * map.RowPitch, row, 0, row.Length);
                                Assert.All(row, b => Assert.Equal(17 + 7 * index, (int)b));
                            }
                        }
                        finally { ctx.UnmapSubresource(staging, index); }
                    }

                texture.Data = texture.Data[..^1];
                render.Load(device);
                Assert.Contains("Incomplete payload", render.UploadError);
                Assert.Null(render.Texture2D);
                Assert.Null(render.ShaderResourceView);
                texture.Data = payload.ToArray();
                render.Load(device);
                Assert.Null(render.UploadError);
                Assert.NotNull(render.ShaderResourceView);
            }
            finally { render.Unload(); }
        }
    }
}
