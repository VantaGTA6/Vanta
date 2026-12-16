using System;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;
using Vanta.Games.GTA6.Integration.Materials;
using SharpDX.Direct3D;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

// Matrix-selected source controls: tests decode and upload, not channel semantics.
public class StaticPropPbrSourceTests
{
    [SkippableTheory]
    [InlineData("standard","speculartex","ttdb_props_1_3",0xB23C0CAF557A2A71UL)]
    [InlineData("standard","speculartex","ttdb_props_0_3",0x57502D69FE47322CUL)]
    [InlineData("standard","speculartex","ttdb_maps_6_7",0xBF3DC8A6B59D578EUL)]
    [InlineData("standard","speculartex2","ttdb_weapons",0x59932052CC65CBEEUL)]
    [InlineData("standard","speculartex2","ttdb_props_2_3",0xC41787D513E0524EUL)]
    [InlineData("standard","speculartex2","ttdb_maps_4_7",0x34D6D96B5A9CDF9CUL)]
    [InlineData("standard_dirt","speculartex","ttdb_maps_7_7",0x1FC382DF442DF2EFUL)]
    [InlineData("standard_dirt","speculartex","ttdb_maps_5_7",0xA34202D6E7F3309DUL)]
    [InlineData("standard_dirt","speculartex2","ttdb_maps_4_7",0x6BBB4B969B4DB004UL)]
    [InlineData("standard_dirt","speculartex2","ttdb_props_3_3",0xFF8BD6278A5F871BUL)]
    [InlineData("prop_batch_dirt","speculartex","ttdb_props_0_3",0xAB119967A3CFF8BCUL)]
    [InlineData("prop_batch_dirt","speculartex","ttdb_props_2_3",0x872F9E656E0DADC6UL)]
    [InlineData("prop_batch_dirt","speculartex","ttdb_props_0_3",0x6126C5485E22F110UL)]
    [InlineData("prop_batch_dirt","speculartex2","ttdb_weapons",0x59932052CC65CBEEUL)]
    public void MatrixSource_DecodeAndLinearUpload(string family,string parameter,string store,ulong hash)
    {
        TestEnv.RequireGame();
        var archive=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
        var entry=Assert.Single(archive.AllEntries.OfType<Rpf9FileEntry>(),e=>e.TextureInfo?.Hash64==hash);
        Assert.Contains(entry.TextureInfo.DxgiFormat,new uint[]{71,98});
        var texture=DDSIO.GetTexture(archive.ExtractEtpfTextureWithMips(entry));
        Assert.NotNull(texture);
        Assert.Equal(entry.TextureInfo.Width,texture.Width);
        Assert.Equal(entry.TextureInfo.Height,texture.Height);
        var px=DDSIO.GetPixels(texture,0);
        Assert.Equal((long)texture.Width*texture.Height*4,px.LongLength);
        using var upload=new TextureUploadInspection(DriverType.Warp);
        var result=upload.Check(new MaterialInspectionRow(0,family,parameter,"Specular","","","","","Prepared",()=>texture));
        Assert.Equal("D3D11 upload OK",result.State);
        int[] min={255,255,255,255},max={0,0,0,0};
        long[] sum=new long[4];
        int[] order={2,1,0,3};
        for(int i=0;i<px.Length;i+=4)
            for(int k=0;k<4;k++){
                int v=px[i+order[k]];
                min[k]=Math.Min(min[k],v);max[k]=Math.Max(max[k],v);sum[k]+=v;
            }
        string stats=string.Join(" ",Enumerable.Range(0,4).Select(k=>$"{("RGBA"[k])}={min[k]}..{max[k]}/{sum[k]/(px.Length/4.0):F2}"));
        System.Console.WriteLine($"RC3_SOURCE {family} {parameter} {hash:X16} DXGI={entry.TextureInfo.DxgiFormat} {texture.Width}x{texture.Height} {stats}");
    }
}
