using System;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

internal static class Gta6WindowPreview
{
    // Verified curtain and frame atlas shared by the HD and LOD Pegassi materials.
    internal const ulong CurtainAtlasHash = 0x7CDA8CB6C3AAF33FUL;
    internal const uint InteriorDiffuseParameter = 0x17D3B5C2;
    private static readonly ConditionalWeakTable<Texture, ConditionalWeakTable<Texture, Texture>> Cache = new();

    internal static Texture Apply(Texture atlas, Texture interior)
    {
        if (atlas is not { Width: 1024, Height: 512, Format: TextureFormat.BC7, IsCube: false, Depth: 1,
                Data.Length: >= 1024 * 512 }
            || interior is not { Width: 512, Height: 512, Format: TextureFormat.BC1, IsCube: false, Depth: 1,
                Data.Length: >= 512 * 512 / 2 })
            return atlas;

        return Cache.GetValue(atlas, static _ => new())
            .GetValue(interior, room => Composite(atlas, room));
    }

    private static Texture Composite(Texture atlas, Texture interior)
    {
        const int maxWindowAlpha = 4;
        const int maxWindowColour = 32;
        int width = atlas.Width;
        int height = atlas.Height;
        byte[] exterior = DDSIO.GetPixels(atlas, 0);
        byte[] room = DDSIO.GetPixels(interior, 0);
        var visited = new bool[width * height];
        var window = new int[visited.Length];
        bool changed = false;

        for (int pixel = 0; pixel < visited.Length; pixel++)
        {
            int count = 0;
            Enqueue(pixel);
            if (count == 0)
                continue;

            int left = width, right = 0, top = height, bottom = 0;
            for (int i = 0; i < count; i++)
            {
                int index = window[i];
                int x = index % width;
                int y = index / width;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
                if (x > 0) Enqueue(index - 1);
                if (x + 1 < width) Enqueue(index + 1);
                if (y > 0) Enqueue(index - width);
                if (y + 1 < height) Enqueue(index + width);
            }

            int windowWidth = right - left + 1;
            int windowHeight = bottom - top + 1;
            if (windowWidth < 8 || windowHeight < 32 || count * 2 < windowWidth * windowHeight)
                continue;

            changed = true;
            for (int i = 0; i < count; i++)
            {
                int index = window[i];
                int dst = index * 4;
                int u = (index % width - left) * interior.Width / windowWidth;
                int v = (index / width - top) * interior.Height / windowHeight;
                int src = (v * interior.Width + u) * 4;
                // Keep the room darker than the sunlit exterior and retain mask-edge antialiasing.
                float weight = 1f - exterior[dst + 3] / (maxWindowAlpha + 1f);
                for (int channel = 0; channel < 3; channel++)
                {
                    byte frame = exterior[dst + channel];
                    exterior[dst + channel] = (byte)(frame + (room[src + channel] * 0.42f - frame) * weight);
                }
            }

            void Enqueue(int index)
            {
                if (visited[index])
                    return;
                visited[index] = true;
                int offset = index * 4;
                if (exterior[offset + 3] <= maxWindowAlpha && exterior[offset] <= maxWindowColour
                    && exterior[offset + 1] <= maxWindowColour && exterior[offset + 2] <= maxWindowColour)
                    window[count++] = index;
            }
        }

        // DDSIO.GetPixels returns BGRA. Keep the original alpha mask and regenerate mips for the viewer.
        return changed
            ? Texture.Create($"{atlas.Name}+{interior.Name}", atlas.Width, atlas.Height, TextureFormat.A8R8G8B8,
                exterior, genmips: true, TextureSamplerPreset.AnisotropicWrap)
            : atlas;
    }
}
