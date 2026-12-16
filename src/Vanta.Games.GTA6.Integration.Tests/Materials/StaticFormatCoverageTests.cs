using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StaticFormatCoverageTests
{
    [SkippableTheory]
    [InlineData(0x1d9d8f010L,"ap_01_blastfence_01_lod","ap_01_e_slod_children_ap_01_blastfence_06_lod_cln")]
    [InlineData(0x8c49b2010L,"n07_w04_037_lod","n07_w04_038_lod")]
    [InlineData(0xce62b4010L,"s03_e01_033_lod","s03_e01_034_lod")]
    [InlineData(0xfb7be3010L,"s17_w12_055_lod","s17_w12_056_lod")]
    public void DictionaryAllMembers_ExplorerPack(long offset,string known1,string known2)
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var levels=TestEnv.OpenArchive("levels.rpf");
        var (s,g)=levels.LoadResourceSegments(offset);
        var members=Gta6DrawableDecoder.FindDictionaryMembers(s);
        Assert.Contains(known1,members.Keys);Assert.Contains(known2,members.Keys);
        var valid=new Dictionary<string,int>();int verts=0,triangles=0;
        foreach(var name in members.Keys.OrderBy(x=>x,StringComparer.Ordinal)){
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name,name,members);
            if(d?.Geometries.Count>0){
                valid[name]=d.Geometries.Count;
                foreach(var mesh in d.Geometries){
                    Assert.All(mesh.Positions,p=>Assert.True(float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z)));
                    Assert.All(mesh.Indices,i=>Assert.True(i<mesh.Positions.Length));
                    verts+=mesh.Positions.Length;triangles+=mesh.Indices.Length/3;
                }
            }
        }
        Assert.Contains(known1,valid.Keys);Assert.Contains(known2,valid.Keys);
        var manager=new Rpf9FileManager(new GTA6Game());
        var entry=new Rpf9FileEntry{Archive=levels,Name=$"dictionary_{offset:x}.ydd",Offset=(ulong)offset,IsResource=true};
        var before=GC.GetAllocatedBytesForCurrentThread();var timer=Stopwatch.StartNew();
        var pack=manager.LoadPiecePack(entry,loadDependencies:false);timer.Stop();
        var actual=pack?.Pieces?.Values.Where(x=>x!=null).Select(x=>x.Name).ToArray()??Array.Empty<string>();
        System.Console.WriteLine($"YDD_COVERAGE {offset:X} members={members.Count} decoded={valid.Count} verts={verts} triangles={triangles} pack={actual.Length} milliseconds={timer.Elapsed.TotalMilliseconds:F2} threadAllocated={GC.GetAllocatedBytesForCurrentThread()-before} names={string.Join(",",actual)}");
        Assert.Equal(valid.Keys.OrderBy(x=>x),actual.OrderBy(x=>x));
        Assert.True(pack.NamedDrawableDictionary);
        var indexedName=offset switch {
            0x1d9d8f010L=>known2,0x8c49b2010L=>"n07_w04_045_lod",
            0xce62b4010L=>"s03_e01_041_lod",_=>"s17_w12_064_lod"
        };
        var direct=Gta6DrawableDecoder.DecodeDrawable(s,g,indexedName);
        System.Console.WriteLine($"YDD_INDEX {indexedName}.ydr directLayout={direct?.LayoutKind}");
        foreach(var suffix in new[]{".ydr",".rsc.bin"}){
            var alias=new Rpf9FileEntry{Archive=levels,Name=indexedName+suffix,Offset=(ulong)offset,IsResource=true};
            var indexed=manager.LoadPiecePack(alias,loadDependencies:false);
            Assert.Equal(valid.Keys.OrderBy(x=>x),indexed?.Pieces?.Values.Select(x=>x.Name).OrderBy(x=>x));
            Assert.True(indexed.NamedDrawableDictionary);
        }
    }

    [SkippableFact]
    public void TextureArray_AllSlicesAllMipsDecodedAndIndependentPayloads()
    {
        TestEnv.RequireGame();
        var arc=TestEnv.OpenArchive(TestEnv.FindTtpf("ttdb_graphics"));
        var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==0x682239AA6044D0FAUL);
        Assert.Equal(32,e.TextureInfo.Slices);
        var hashes=new HashSet<string>();int mips=0;long pixelBytes=0,payloadBytes=0;
        var timer=Stopwatch.StartNew();long allocated=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<e.TextureInfo.Slices;i++){
            var dds=arc.ExtractEtpfTextureWithMips(e,i);
            var t=DDSIO.GetTexture(dds);
            Assert.NotNull(t);Assert.Equal(512,t.Width);Assert.Equal(512,t.Height);Assert.Equal(8,t.MipLevels);
            var hash=Convert.ToHexString(SHA256.HashData(t.Data));hashes.Add(hash);payloadBytes+=t.Data.Length;
            for(int mip=0;mip<t.MipLevels;mip++){
                var pixels=DDSIO.GetPixels(t,mip);
                Assert.Equal(Math.Max(1,t.Width>>mip)*Math.Max(1,t.Height>>mip)*4,pixels.Length);
                mips++;pixelBytes+=pixels.Length;
            }
        }
        Assert.Equal(32,hashes.Count);Assert.Equal(256,mips);
        timer.Stop();
        System.Console.WriteLine($"TEXTURE_ARRAY slices={hashes.Count} mips={mips} payloadBytes={payloadBytes} decodedPixelBytes={pixelBytes} elapsedMs={timer.Elapsed.TotalMilliseconds:F2} threadAllocated={GC.GetAllocatedBytesForCurrentThread()-allocated}");
        Assert.Null(arc.ExtractEtpfTextureWithMips(e,32));Assert.Null(arc.ExtractEtpfTextureWithMips(e,-1));
    }
}
