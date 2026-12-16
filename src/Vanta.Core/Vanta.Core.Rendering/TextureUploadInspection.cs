using System;
using Vanta.Core.Engine;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

// Isolated D3D11 resource creation probe. Does not draw, bind a shader or read the live cache.
public sealed class TextureUploadInspection : IDisposable
{
    private readonly Device device;
    public string Driver { get; }
    public sealed record Result(string State, string Detail);

    public TextureUploadInspection(DriverType driver = DriverType.Hardware)
    {
        device = new Device(driver, DeviceCreationFlags.None);
        Driver = driver.ToString();
    }

    public Result Check(MaterialInspectionRow row)
    {
        if (row?.LoadTexture == null) return new("Unavailable", row?.Status ?? "");
        var renderable = new RenderableTexture();
        try
        {
            var texture = row.LoadTexture();
            if (TextureUploadLayout.TryCreate(texture, texture?.Data, out string state, out string detail) == null)
                return new(state, detail);
            if (texture.Data.LongLength > 128L * 1024 * 1024)
                return new("Not checked", "Payload exceeds 128 MiB inspection limit");
            renderable.Init(texture);
            renderable.Load(device);
            if (renderable.Texture2D == null || renderable.ShaderResourceView == null)
                return new("D3D11 upload failed", renderable.UploadError ?? "Texture or SRV not created");
            var desc = renderable.Texture2D.Description;
            return new("D3D11 upload OK", $"{Driver}: {desc.Width} x {desc.Height}, {desc.MipLevels} mips, {desc.ArraySize} slices, {TextureInspectionValidation.DescribeFormat(row, texture)}");
        }
        catch (Exception ex)
        {
            return new("Upload error", $"{ex.GetType().Name}: {ex.Message}");
        }
        finally { renderable.Unload(); }
    }

    public void Dispose() => device.Dispose();
}
