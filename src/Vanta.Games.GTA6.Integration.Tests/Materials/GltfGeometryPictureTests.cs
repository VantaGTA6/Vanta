using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public sealed class GltfGeometryPictureTests
{
    [Fact]
    public void Geometries_of_one_shader_keep_their_own_colour()
    {
        var d = new Gta6DecodedDrawable { Name = "bag" };
        foreach (var name in new[] { "bag#0", "bag#1", "bag#2", "strap" })
            d.Geometries.Add(new Gta6DecodedGeometry
            {
                Name = name, Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Indices = [0, 1, 2], Uv0 = new Vector2[3],
            });
        var red = Pixel("red", 10, 20, 200);
        var blue = Pixel("blue", 200, 20, 10);
        string dir = Path.Combine(Path.GetTempPath(), "vanta-glb-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string glb = Path.Combine(dir, "bag.glb");
            Gta6GltfConverter.ExportGlb(d, glb, new Gta6GltfConverter.GlbExportOptions
            {
                GeometryPicture = g => g.Name switch { "bag#0" => red, "bag#1" => blue, "bag#2" => red, _ => null },
            });
            using var file = new BinaryReader(File.OpenRead(glb));
            file.ReadBytes(12);
            int length = file.ReadInt32();
            file.ReadInt32();
            using var json = JsonDocument.Parse(file.ReadBytes(length));
            var root = json.RootElement;
            int[] material = root.GetProperty("meshes").EnumerateArray()
                .Select(m => m.GetProperty("primitives")[0].GetProperty("material").GetInt32()).ToArray();

            Assert.Equal(material[0], material[2]);
            Assert.Equal(3, material.Distinct().Count());
            Assert.False(root.GetProperty("materials")[material[3]].GetProperty("pbrMetallicRoughness").TryGetProperty("baseColorTexture", out _));
            var images = root.GetProperty("images").EnumerateArray().Select(i => i.GetProperty("uri").GetString()!).ToArray();
            Assert.Equal(2, images.Length);
            Assert.All(images, uri => Assert.True(File.Exists(Path.Combine(dir, uri))));
        }
        finally { Directory.Delete(dir, true); }
    }

    static Texture Pixel(string name, byte b, byte g, byte r) =>
        Texture.Create(name, 1, 1, TextureFormat.A8R8G8B8, [b, g, r, 255], genmips: false, TextureSamplerPreset.AnisotropicWrap);
}
