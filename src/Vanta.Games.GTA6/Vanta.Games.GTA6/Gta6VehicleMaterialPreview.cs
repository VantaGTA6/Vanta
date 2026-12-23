using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>Editor preview for the Marquis prop whose HD vehicle material needs runtime part colours.</summary>
internal static class Gta6VehicleMaterialPreview
{
    internal const long MarquisOffset = 0x108A237010L;
    internal const long MarquisLodOffset = 0x1089C92010L;
    internal const ulong MarquisLodPalette = 0xE80ABAE7B8C369F8UL;
    private const long MarquisPropVariationOffset = 0xB2A4010L;
    private const long MarquisPartSetsOffset = 0xB2AD010L;
    private const long VehicleColourLibraryOffset = 0x1C396010L;
    private const string MarquisPropAsset = "750430caa43f9875";
    private const int LodPaletteWidth = 20;
    private const int AuthoredPartCount = 64;
    private const int AuthoredTintStart = 128;
    private const uint VehiclePropEffect = 0xF25D4644u;
    private const uint VehicleDecalPropEffect = 0x4EA57893u;
    private const uint BatchLodEffect = 0x32036843u;
    private static readonly ConditionalWeakTable<Rpf9File, PaletteSource> PalettesByArchive = new();
    private static readonly ConditionalWeakTable<Texture, Texture> DetailTextures = new();
    private static readonly Texture White = Texture.Create("Marquis paint base", 1, 1, TextureFormat.A8R8G8B8,
        [255, 255, 255, 255], genmips: false, TextureSamplerPreset.PointClamp);

    internal enum Material
    {
        None, Hull, Deck, Rigging, Hardware, Decal, BatchLod,
        /// <summary>A vehicle's part colours: the look's entry at the part id (vertex colour alpha), on a white base.</summary>
        Parts
    }

    private sealed record PaletteSource(Gta6EmbeddedTexture Texture);

    internal static Gta6EmbeddedTexture LoadPalette(Rpf9File archive, long offset)
    {
        if (offset != MarquisOffset || archive == null || !string.Equals(archive.Name, "levels.rpf", StringComparison.OrdinalIgnoreCase))
            return null;

        return PalettesByArchive.GetValue(archive, static rpf =>
        {
            var (d1, d2) = rpf.LoadResourceSegments(MarquisLodOffset);
            var decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, "prop_am_boat_marquis_brians_01a_batchlod");
            return new PaletteSource(decoded != null && decoded.EmbeddedTextures.TryGetValue(MarquisLodPalette, out var palette)
                ? AddAuthoredPaint(Path.GetDirectoryName(rpf.FilePath), palette) : null);
        }).Texture;
    }

    private static Gta6EmbeddedTexture AddAuthoredPaint(string gameFolder, Gta6EmbeddedTexture palette)
    {
        const uint PropVariation = 0xF9749148u, PartSet = 0xF14244FDu, ColourRecord = 0xF1379639u;
        static JsonNode Field(JsonNode record, uint hash) => (record as JsonObject)?[Meta7a.FieldName(hash)];
        static IEnumerable<JsonObject> ReadRecords(string path, long offset, uint type, int streamCount = 1)
        {
            var meta = Meta7a.Parse(PedResource.Load(path, offset, maxStreams: streamCount, sysOnly: true));
            return meta == null ? [] : meta.Objects(type).Select(index => meta.Object(type, index, 0)).OfType<JsonObject>();
        }

        if (gameFolder == null || palette is not { Width: LodPaletteWidth, Height: 1, Rgba.Length: LodPaletteWidth * 4 })
            return palette;

        try
        {
            string packs = Path.Combine(gameFolder, "packs.rpf");
            uint propsField = NameHash.Joaat("props");
            var binding = ReadRecords(packs, MarquisPropVariationOffset, PropVariation, streamCount: 2).FirstOrDefault(record =>
                Field(record, propsField) is JsonArray props && props.Any(prop => Wardrobe.Str(prop) == MarquisPropAsset));
            string variation = Wardrobe.Str(Field(binding, NameHash.Joaat("variation")));
            if (string.IsNullOrEmpty(variation))
                return palette;

            var set = ReadRecords(packs, MarquisPartSetsOffset, PartSet)
                .FirstOrDefault(record => Wardrobe.Str(record["name"]) == variation);
            if (Field(set, 0x78476477) is not JsonArray variants || variants.Count == 0)
                return palette;

            var partTables = variants.Select(variant => Field(variant, 0x2EFFF0AE) as JsonArray).ToArray();
            if (partTables.Any(table => table?.Count != AuthoredPartCount))
                return palette;

            string data = Path.Combine(gameFolder, "data.rpf");
            var colours = new Dictionary<uint, uint>();
            foreach (var record in ReadRecords(data, VehicleColourLibraryOffset, ColourRecord))
            {
                if (Wardrobe.U64(record["name"]) is ulong name && Wardrobe.U64(Field(record, 0x5BDC13E3)) is ulong colour)
                    colours.TryAdd((uint)name, (uint)colour);
            }

            var rgba = new byte[256 * 4];
            palette.Rgba.CopyTo(rgba, 0);
            for (int part = 0; part < AuthoredPartCount; part++)
            {
                ulong? id = Wardrobe.U64(Field(partTables[0][part], 0x4F9F7603));
                // Records with no RGB use a palette ramp. Different variant records require
                // resolving the active colour set. Both keep the existing preview for now.
                if (id == null || partTables.Any(table => Wardrobe.U64(Field(table[part], 0x4F9F7603)) != id) ||
                    !colours.TryGetValue((uint)id.Value, out uint packed) || (packed & 0xFFFFFFu) == 0)
                    continue;
                int i = (AuthoredTintStart + part) * 4;
                rgba[i] = (byte)packed;
                rgba[i + 1] = (byte)(packed >> 8);
                rgba[i + 2] = (byte)(packed >> 16);
                rgba[i + 3] = 255;
            }
            return new Gta6EmbeddedTexture(palette.Hash, 256, 1, rgba);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return palette;
        }
    }

    internal static Material Classify(uint effect, ulong diffuse, Gta6EmbeddedTexture palette)
    {
        if (palette is not { Hash: MarquisLodPalette, Height: 1, Width: LodPaletteWidth or 256 } ||
            palette.Rgba?.Length != palette.Width * 4)
            return Material.None;

        return (effect, diffuse) switch
        {
            (VehiclePropEffect, 0x791610A0630895EBUL) => Material.Hull,
            (VehiclePropEffect, 0xAAEFABEDD120FC08UL) => Material.Deck,
            (VehiclePropEffect, 0x162C3AE44608AE28UL) => Material.Rigging,
            (VehiclePropEffect, 0x6661CC66C740AD81UL) => Material.Hardware,
            (VehicleDecalPropEffect, 0x33473A34F7B740E2UL) => Material.Decal,
            (BatchLodEffect, 0x1E2C9340E14A7D07UL) => Material.BatchLod,
            _ => Material.None,
        };
    }

    internal static byte TintIndex(Material material, uint color, Gta6EmbeddedTexture palette)
    {
        // Projected the HD surfaces onto the corresponding batch LOD triangles and matched
        // the HD part byte (COLOR0.a) to the dominant authored LOD colour for each material.
        // The LOD already stores the palette index directly in COLOR0.b.
        byte part = (byte)(color >> 24);
        if (material is Material.Hull or Material.Deck or Material.Rigging or Material.Hardware &&
            palette.Width == 256 && part < AuthoredPartCount && palette.Rgba[(AuthoredTintStart + part) * 4 + 3] != 0)
            return (byte)(AuthoredTintStart + part);
        return material switch
        {
            Material.Hull => part switch { 1 => 0, 11 or 43 => 2, 46 => 3, _ => 1 },
            Material.Deck => 2,
            Material.Rigging => part switch { 1 => 0, 4 or 5 or 7 or 43 => 6, 46 => 3, _ => 1 },
            Material.Hardware => part is 3 or 18 ? (byte)2 : (byte)6,
            Material.Decal => 1,
            Material.BatchLod => (byte)(color >> 16),
            Material.Parts => part,
            _ => 1,
        };
    }

    internal static Texture GetAlbedo(Material material, Texture albedo)
    {
        if (material is Material.Parts)
            return White;
        if (material is Material.Hull or Material.BatchLod)
            return albedo ?? White;
        if (albedo is not { Depth: 1, IsCube: false, Data.Length: > 0 })
            return albedo;

        return DetailTextures.GetValue(albedo, static source =>
        {
            var bgra = DDSIO.GetPixels(source, 0);
            if (bgra == null || bgra.Length != source.Width * source.Height * 4)
                return source;

            // The vehicle atlas is packed shader data. Render a neutral detail signal from its
            // green channel for the editor's tint shader and keep the decal coverage from alpha.
            for (int i = 0; i < bgra.Length; i += 4)
            {
                int green = bgra[i + 1];
                byte detail = (byte)(green < 128 ? 160 + green * 72 / 128 : 232 + (green - 128) * 23 / 127);
                bgra[i] = bgra[i + 1] = bgra[i + 2] = detail;
            }
            return Texture.Create($"{source.Name}_marquis_detail", source.Width, source.Height, TextureFormat.A8R8G8B8,
                bgra, genmips: true, TextureSamplerPreset.AnisotropicWrap);
        });
    }
}
