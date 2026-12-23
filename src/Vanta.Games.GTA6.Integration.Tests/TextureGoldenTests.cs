using System;
using System.Linq;
using System.Security.Cryptography;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

[Trait("Category", "Golden")]
public class TextureGoldenTests
{
    [SkippableTheory]
    [InlineData(0, "66DBFD85E89748D709A050C4780B1D9CDFD9E94BF16F3CF5BA84F31618958A87",
        "B06C9022AC42851915D6968D7042027FFBD08B9791D625DCD7E14C060E8F8DAA", "D960F53B743804B9B9091A1A2BEAA08A54B65BD5FFB6517ADFAD4EF68D536821")]
    [InlineData(19, "FACBCE9B2980E90F7EFEF1973A18AA7229913CF1B70ED150DE233D183F305F83",
        "E59B7F2F2DFABF1E47A863EECD98ECDCFB8F02A3DB16E6B2526ABC56D5014C67", "845FE78E4A3BDACC1FBAB5A88BF1AB614E24136E09286C16E4E03DDC747D293A")]
    [InlineData(31, "89406660B2B3B8B66E7615BB494FA9D6745F94071F3C57659BA428E89D79C5D0",
        "3023BC07B20343ECD2C2A07A0548C974901BE4BCC5DFA9778605671A6767E754", "53DD757FF69757BF97B811EFCD4943C80CF5172EFCAE75684F8B12FCE6CEE899")]
    public void GraphicsArraySlice_MatchesReference(int slice, string mipChainHash, string topMipHash, string secondMipHash)
    {
        var archive = TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_graphics"));
        var entry = Assert.Single(archive.AllEntries.OfType<RPF9.Rpf9FileEntry>(),
            item => item.TextureInfo?.Hash64 == 0x682239AA6044D0FAUL);
        Assert.Equal(32, entry.TextureInfo.Slices);
        var dds = archive.ExtractEtpfTextureWithMips(entry, slice);
        Assert.NotNull(dds);
        if (slice == 0)
            Assert.Equal(archive.ExtractEtpfTextureWithMips(entry), dds);
        Assert.Null(archive.ExtractEtpfTextureWithMips(entry, -1));
        Assert.Null(archive.ExtractEtpfTextureWithMips(entry, entry.TextureInfo.Slices));
        var texture = DDSIO.GetTexture(dds);
        Assert.Equal(TextureFormat.BC7, texture.Format);
        Assert.Equal(512, texture.Width);
        Assert.Equal(512, texture.Height);
        Assert.Equal(8, texture.MipLevels);
        Assert.Equal(mipChainHash, Convert.ToHexString(SHA256.HashData(texture.Data)));
        // Reference PNGs decoded as BGRA with no gamma transform.
        Assert.Equal(topMipHash, Convert.ToHexString(SHA256.HashData(DDSIO.GetPixels(texture, 0))));
        Assert.Equal(secondMipHash, Convert.ToHexString(SHA256.HashData(DDSIO.GetPixels(texture, 1))));
    }

    // Referencias de texturas: (ttpf, índice, largura, altura, prefixo SHA-256 de 16 hex)
    public static TheoryData<string, int, int, int, string> Cases => new()
    {
        { "ttdb_maps_6_7", 4418, 4096, 2048, "E4261260EB330BE3" },
        { "octa_imposters", 8, 4096, 4096, "700F866B9F6E01F5" },
        { "ttdb_interiors_0_3", 3570, 2048, 2048, "1072104805B8E113" },
        { "ttdb_interiors_1_3", 1340, 1024, 1024, "F6CA9A80966D3B8B" },
        { "ttdb_vehicles_loose_0_1", 2428, 2048, 2048, "3BFDD8EB938A2694" },
        { "lighting", 106, 2048, 1024, "24FD7A9A78ACF32B" },
        // Blocos BC7 do mip principal confirmados diretamente com a referencia.
        { "ttdb_terrain_0_7", 5703, 1024, 2048, "94AF3E01624D5BB9" },
    };

    [SkippableTheory]
    [MemberData(nameof(Cases))]
    public void Texture_Sha256(string ttpf, int index, int w, int h, string expectedPrefix)
    {
        var arc = TestEnv.OpenArchive(TestEnv.FindTtpf(ttpf));
        var entry = arc.AllEntries.OfType<RPF9.Rpf9FileEntry>()
            .FirstOrDefault(e => e.Name.StartsWith($"tex_{index:D5}_", StringComparison.Ordinal));
        Assert.NotNull(entry);
        Assert.Equal(w, entry.TextureInfo.Width);
        Assert.Equal(h, entry.TextureInfo.Height);

        var dds = arc.ExtractFile(entry);
        Assert.NotNull(dds);
        Assert.True(dds.Length > 148);
        string full = Convert.ToHexString(SHA256.HashData(dds));
        string payload = Convert.ToHexString(SHA256.HashData(dds.AsSpan(148)));
        // O log não diz se o hash cobre o DDS inteiro ou só os pixels; aceita qualquer um e informa qual bateu.
        Assert.True(full.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)
                    || payload.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase),
            $"{ttpf}[{index}] esperado {expectedPrefix}; DDS completo {full[..16]}; so pixels {payload[..16]}");
    }
}
