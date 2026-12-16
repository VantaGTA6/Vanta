using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Materials;

public static class DrawableMaterialInspection
{
    public static MaterialInspectionRow[] Describe(Gta6DecodedDrawable drawable,
        IReadOnlyDictionary<ulong, Rpf9FileEntry> index, Func<ulong, Texture> resolve = null,
        IReadOnlyDictionary<ulong, EmbeddedTextureDescriptors.Descriptor> embeddedDescriptors = null)
    {
        if (drawable == null) return [];
        var rows = new List<MaterialInspectionRow>();
        foreach (var material in drawable.ShaderSamplers.OrderBy(x => x.Key))
        {
            drawable.ShaderRecords.TryGetValue(material.Key, out var record);
            var effect = record == null ? null : MaterialsIntegration.Db?.Find(record.EffectHash);
            string effectName = effect?.Name ?? (record == null ? "Unknown" : $"0x{record.EffectHash:X8}");
            foreach (var slot in material.Value.OrderBy(x => x.Key))
            {
                uint param = record?.ParamHashes != null && slot.Key >= 0 && slot.Key < record.ParamHashes.Length
                    ? record.ParamHashes[slot.Key] : 0;
                var binding = effect?.Textures.FirstOrDefault(t => t.ParamHash == param);
                string parameter = binding?.Name ?? $"slot {slot.Key} / 0x{param:X8}";
                string role = MaterialRoles.Classify(record?.EffectHash ?? 0, param, binding).ToString();
                ulong hash = slot.Value;
                string source = "", size = "", format = "", status;
                Func<Texture> load = null;
                uint? sourceDxgi = null;
                if (hash == 0) status = "Unbound";
                else if (drawable.EmbeddedTextures.TryGetValue(hash, out var embedded))
                {
                    source = "Embedded";
                    size = $"{embedded.Width} x {embedded.Height}";
                    format = "RGBA8 (decoded)";
                    status = "Decoded embedded";
                    load = () =>
                    {
                        var bgra = (byte[])embedded.Rgba.Clone();
                        for (int i = 0; i + 3 < bgra.Length; i += 4)
                            (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
                        return Texture.Create($"0x{hash:X16}", (ushort)embedded.Width, (ushort)embedded.Height,
                            TextureFormat.A8R8G8B8, bgra, genmips: false, TextureSamplerPreset.PointClamp);
                    };
                }
                else if (index != null && index.TryGetValue(hash, out var entry) && entry.TextureInfo is { } info)
                {
                    source = entry.Archive?.Path ?? entry.Path;
                    size = $"{info.Width} x {info.Height}";
                    sourceDxgi = info.DxgiFormat;
                    format = $"DXGI {info.DxgiFormat} ({(SharpDX.DXGI.Format)info.DxgiFormat})";
                    status = "Indexed (decode not tested)";
                    if (resolve != null) load = () => resolve(hash);
                }
                else if (embeddedDescriptors != null && embeddedDescriptors.TryGetValue(hash, out var descriptor))
                {
                    source = $"Embedded candidate @ gfx+0x{descriptor.GraphicsOffset:X}";
                    size = $"{descriptor.Width} x {descriptor.Height}";
                    sourceDxgi = descriptor.DxgiFormat;
                    format = $"DXGI {descriptor.DxgiFormat} ({(SharpDX.DXGI.Format)descriptor.DxgiFormat})";
                    status = "Embedded descriptor (pixels not decoded)";
                }
                else status = "Not indexed / not decoded";
                rows.Add(new(material.Key, effectName, parameter, role, $"0x{hash:X16}", source, size, format, status, load) { SourceDxgiFormat = sourceDxgi });
            }
        }
        return rows.ToArray();
    }
}
