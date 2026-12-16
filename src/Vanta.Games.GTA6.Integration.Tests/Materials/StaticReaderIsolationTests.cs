using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;
public class StaticReaderIsolationTests
{
    [SkippableFact]
    public void ViewerLayers_DoNotChangeNormalTextureLoader()
    {
        TestEnv.RequireGame();
        var arc=TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_graphics"));
        var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==0x682239AA6044D0FAUL);
        var manager=new Rpf9FileManager(new GTA6Game());
        var normal=manager.LoadTexturePack(e);
        Assert.Null(normal.LoadViewerSlice);
        var before=normal.Textures.Values.Single();
        var view=manager.LoadTexturePackForViewer(e);
        Assert.Equal(32,view.ViewerSliceCount);
        Assert.NotNull(view.LoadViewerSlice);
        Assert.Equal(8,view.Textures.Values.Single().MipLevels);
        for(int i=0;i<32;i++){
            var t=view.LoadViewerSlice(i);
            Assert.NotNull(t);
            Assert.Equal(8,t.MipLevels);
            Assert.Equal(arc.ExtractEtpfTextureWithMips(e,i),arc.ExtractEtpfTextureWithMips(e,i,true));
            Assert.Equal(arc.ExtractEtpfTextureWithMips(e,i),DDSIO.GetDDSFile(t),new DdsPayloadComparer());
        }
        Assert.Null(view.LoadViewerSlice(-1));Assert.Null(view.LoadViewerSlice(32));
        var after=manager.LoadTexturePack(e).Textures.Values.Single();
        Assert.Equal(before.Data,after.Data);Assert.Equal(before.MipLevels,after.MipLevels);
    }
    private sealed class DdsPayloadComparer : IEqualityComparer<byte[]>
    {
        public bool Equals(byte[] a,byte[] b)=>DDSIO.GetTexture(a).Data.AsSpan().SequenceEqual(DDSIO.GetTexture(b).Data);
        public int GetHashCode(byte[] a)=>0;
    }

    [SkippableFact]
    public void StaticReaders_MatrixMatchesDirectDecode()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var repo=Directory.GetParent(TestEnv.DumpsDir).Parent.FullName;
        using var audit=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(repo,"export","diagnostics","static-rc2-refine-2026-12-04","audit-final","sample.json")));
        var levels=TestEnv.OpenArchive("levels.rpf");
        var manager=new Rpf9FileManager(new GTA6Game());
        var result=new List<object>();var errors=new List<string>();
        foreach(var m in audit.RootElement.GetProperty("results").EnumerateArray()){
            string name=m.GetProperty("name").GetString(),kind=m.GetProperty("kind").GetString();
            long offset=m.GetProperty("offset").GetInt64();
            var(s,g)=levels.LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var expected=Gta6DrawableDecoder.BuildPiece(d,null,manager.TexturesByHash);
            string suffix=kind=="ft"?".yft":".ydr";
            var entry=new Rpf9FileEntry{Archive=levels,Name=name+suffix,Offset=(ulong)offset,IsResource=true};
            var pack=manager.LoadPiecePack(entry);
            var a=expected?.AllModels?.SelectMany(x=>x.Meshes).ToArray()??Array.Empty<Mesh>();
            var b=pack?.Piece?.AllModels?.SelectMany(x=>x.Meshes).ToArray()??Array.Empty<Mesh>();
            bool equal=pack?.Pieces?.Count==1 && a.Length>0 && a.Length==b.Length;
            if(equal)for(int i=0;i<a.Length;i++){
                equal &= a[i].Name==b[i].Name && a[i].VertexData.AsSpan().SequenceEqual(b[i].VertexData)
                  && a[i].Indices.AsSpan().SequenceEqual(b[i].Indices) && (a[i].ShaderInputs?.Data ?? Array.Empty<byte>()).AsSpan().SequenceEqual(b[i].ShaderInputs?.Data ?? Array.Empty<byte>());
            }
            if(!equal)errors.Add(name+" "+kind+" "+d?.LayoutKind+" "+a.Length+"/"+b.Length+" pieces="+pack?.Pieces?.Count);
            result.Add(new{name,kind,offset,layout=d?.LayoutKind,meshes=b.Length,pieces=pack?.Pieces?.Count,equal});
        }
        var output=Environment.GetEnvironmentVariable("VANTA_STATIC_READER_MATRIX");
        if(!string.IsNullOrEmpty(output))File.WriteAllText(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
        System.Console.WriteLine($"STATIC_READER_MATRIX {result.Count} errors={errors.Count} "+string.Join("; ",errors));
        Assert.Empty(errors);
    }
}
