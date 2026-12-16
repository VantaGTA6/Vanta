using System;
using System.Linq;
using System.Collections.Generic;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Materials;
using SharpDX.Direct3D;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtChannelAuditTests
{
    [Fact]
    public void CandidateRejectsNonNormalPixelsAndEmptyInput()
    {
        Assert.True(StandardDirtNormalPreview.LooksLikeRg(new byte[]{255,128,128,255}));
        Assert.False(StandardDirtNormalPreview.LooksLikeRg(new byte[]{127,0,0,255}));
        Assert.False(StandardDirtNormalPreview.LooksLikeRg(new byte[]{255,0,0,255}));
        Assert.False(StandardDirtNormalPreview.LooksLikeRg(new byte[]{255,128,128,0}));
        Assert.False(StandardDirtNormalPreview.LooksLikeRg(Array.Empty<byte>()));
    }

    [SkippableFact]
    public void RealBc7Normals_AreRecoveredOnlyInOptInDirtTechnique()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0xfc2c0e010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_roof_vent_15a");
        var index=new Dictionary<ulong,Rpf9FileEntry>();
        var textures=new Dictionary<ulong,Texture>();
        void Load(string store,ulong hash)
        {
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
            index[hash]=e; textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
        }
        Load("ttdb_props_3_3",0x3AB80DB260D1688FUL);
        Load("ttdb_props_0_3",0x80640CB398C04C30UL);
        Load("ttdb_maps_6_7",0xD4E567B875244CD6UL);
        Load("ttdb_props_0_3",0x60DFD6D9F69ED2D8UL);
        Load("ttdb_props_0_3",0x2B48FD2531BCEEACUL);
        Texture Resolve(ulong h)=>textures.GetValueOrDefault(h);
        Piece Build(bool on,bool dirt=true)=>Gta6DrawableDecoder.BuildPiece(d,Resolve,index,
            previewStandardDirt:dirt,previewBowlingWear:false,previewAuthoredBump:true,previewDirtRgNormals:on);
        var before=Build(false).AllModels.SelectMany(m=>m.Meshes).ToArray();
        var after=Build(true).AllModels.SelectMany(m=>m.Meshes).ToArray();
        var stable=Build(true,false).AllModels.SelectMany(m=>m.Meshes).ToArray();
        using var probe=new TextureUploadInspection(DriverType.Warp);
        int recovered=0;
        foreach(var mesh in after.Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker))
        {
            var old=Assert.Single(before,m=>m.Name==mesh.Name);
            Assert.Null(old.Textures[1]);
            Assert.Equal(TextureFormat.BC7,mesh.Textures[1].Format);
            Assert.Equal(old.VertexData,mesh.VertexData);
            Assert.Equal(old.Indices,mesh.Indices);
            Assert.Same(old.Textures[0],mesh.Textures[0]);
            Assert.Same(old.Textures[5],mesh.Textures[5]);
            Assert.Null(mesh.Textures[2]);
            var fallback=Assert.Single(stable,m=>m.Name==mesh.Name);
            Assert.True(fallback.Textures==null || fallback.Textures.Length<2 || fallback.Textures[1]==null);
            var upload=probe.Check(new MaterialInspectionRow(0,"standard_dirt","normal","Normal","","","","","Prepared",()=>mesh.Textures[1]));
            Assert.True(upload.State=="D3D11 upload OK",upload.Detail);
            recovered++;
        }
        Assert.True(recovered>0);
        System.Console.WriteLine($"RECOVERED BC7 NORMAL MESHES: {recovered}");
    }

    [SkippableFact]
    public void SampleDeclaredNormalAndSpecularChannels()
    {
        TestEnv.RequireGame();
        var samples=new (string Role,string Store,ulong Hash)[]
        {
            ("normal","ttdb_weapons",0x984614F3CA6C6FD5UL),
            ("normal","ttdb_maps_3_7",0xD574CB454BAD8E3BUL),
            ("normal","ttdb_props_2_3",0x9F0AE745F60F57B2UL),
            ("normal","ttdb_props_0_3",0x60DFD6D9F69ED2D8UL),
            ("normal","ttdb_props_0_3",0x2B48FD2531BCEEACUL),
            ("normal","ttdb_interiors_2_3",0x83A7B37AA6547386UL),
            ("secondarySpecular","ttdb_weapons",0x59932052CC65CBEEUL),
            ("specular","ttdb_maps_5_7",0xA34202D6E7F3309DUL),
            ("specular","ttdb_props_3_3",0x2AC0AC11C377F45BUL),
            ("specular","ttdb_props_0_3",0x79B49B64CBFF93A8UL),
            ("secondaryDiffuse","ttdb_maps_7_7",0xDB2635325AEB9947UL)
        };
        foreach(var s in samples)
        {
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(s.Store));
            var entry=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),e=>e.TextureInfo?.Hash64==s.Hash);
            var tex=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(entry));
            Assert.NotNull(tex);
            Assert.Equal(s.Role=="normal",StandardDirtNormalPreview.IsCandidate(tex,entry.TextureInfo.DxgiFormat));
            Assert.False(StandardDirtNormalPreview.IsCandidate(tex,99));
            var px=DDSIO.GetPixels(tex,0);
            Assert.Equal((long)tex.Width*tex.Height*4,px.LongLength);
            var min=new int[]{255,255,255,255}; var max=new int[4]; var sum=new double[4]; var sum2=new double[4];
            int count=px.Length/4, invalid=0;
            for(int i=0;i<px.Length;i+=4)
            {
                int[] c={px[i+2],px[i+1],px[i],px[i+3]}; // DDSIO returns BGRA.
                for(int k=0;k<4;k++){min[k]=Math.Min(min[k],c[k]);max[k]=Math.Max(max[k],c[k]);sum[k]+=c[k];sum2[k]+=c[k]*c[k];}
                double x=c[0]/127.5-1,y=c[1]/127.5-1;
                if(x*x+y*y>1.02)invalid++;
            }
            string stats=string.Join(" ",Enumerable.Range(0,4).Select(k=>$"{("RGBA"[k])}={min[k]}..{max[k]}/{sum[k]/count:F2}+/-{Math.Sqrt(Math.Max(0,sum2[k]/count-Math.Pow(sum[k]/count,2))):F2}"));
            System.Console.WriteLine($"CHANNEL_AUDIT {s.Role} {s.Hash:X16} DXGI={entry.TextureInfo.DxgiFormat} {tex.Width}x{tex.Height} {stats} RGOutside={100.0*invalid/count:F3}%");
        }
    }
}
