using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

public sealed class TextureAliasTests
{
    [Fact]
    public void InvalidCatalogDoesNotPartiallyRegisterAliases()
    {
        var direct = new Rpf9FileEntry { TextureInfo = new EtpfTextureInfo { Hash64 = 25 } };
        var index = new Dictionary<ulong, Rpf9FileEntry> { [25] = direct };
        byte[] buffer = new byte[24];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, 0x50554445);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(8), 20);
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(16), 25);

        Assert.Equal(0, EtpfTextureAliases.Apply(buffer, index));
        Assert.Single(index);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4), 1);
        Assert.Equal(1, EtpfTextureAliases.Apply(buffer, index));
        Assert.Same(direct, index[20]);
        Assert.Equal(0, EtpfTextureAliases.Apply(buffer, index));
    }

    [SkippableFact]
    public void ArchiveInitializationLoadsOriginalAliasesAsPhysicalTextures()
    {
        var catalog = TestEnv.OpenArchive("textures.rpf");
        var maps = TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_maps_5_7"));
        var fileManager = new Rpf9FileManager(new GTA6Game());
        fileManager.RootArchives.Add(catalog);
        fileManager.AllArchives.Add(catalog);
        fileManager.AllArchives.Add(maps);
        fileManager.InitArchivesComplete();

        const ulong alias = 0x0002BA7633C913E2;
        const ulong target = 0xCC8DA8FBB0369B55;
        Assert.Same(fileManager.TexturesByHash[target], fileManager.TexturesByHash[alias]);
        var physical = fileManager.TryLoadTextureByHash(target);
        var resolved = fileManager.TryLoadTextureByHash(alias);
        Assert.NotNull(physical);
        Assert.NotNull(resolved);
        Assert.Equal(32, (int)resolved.Width);
        Assert.Equal(32, (int)resolved.Height);
        Assert.Equal(physical.Data, resolved.Data);
    }
}
