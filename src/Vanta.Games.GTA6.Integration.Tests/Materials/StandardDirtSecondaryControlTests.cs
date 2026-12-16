using System;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using System.Collections.Generic;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtSecondaryControlTests
{
    [Fact]
    public void OnlyTracedAuthoredConstantPairEnablesMask()
    {
        StandardDirtParameters P(float a,float b)=>StandardDirtParameters.FromConstants(new Dictionary<uint,float[]>{{0x381999F3,new[]{a}},{0x73511514,new[]{b}}});
        Assert.True(P(1,0).PreviewSecondaryTintMask);
        Assert.False(P(0,0).PreviewSecondaryTintMask);
        Assert.False(P(1,1).PreviewSecondaryTintMask);
        Assert.False(P(float.NaN,0).PreviewSecondaryTintMask);
        Assert.False(default(StandardDirtParameters).PreviewSecondaryTintMask);
    }

    [SkippableFact]
    public void RealContainer_SecondaryControlBoundOnlyWhenEligible()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(0x1077708010L);
        var d=Gta6DrawableDecoder.DecodeDrawable(s,g,"prop_am_container_flatrack_lowered");
        var index=new Dictionary<ulong,Rpf9FileEntry>();var textures=new Dictionary<ulong,Texture>();
        const ulong control=0x61FE038C0CFA3860UL;
        foreach(var (store,hash) in new[]{("ttdb_props_1_3",0x73E2EC86EF59FAB1UL),("ttdb_props_0_3",control),
            ("ttdb_maps_0_7",0x4E4E2F7736D060E0UL),("ttdb_props_1_3",0x348C74CDE6158E99UL),("ttdb_props_3_3",0x05AC530020E73923UL)}){
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));var e=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),x=>x.TextureInfo?.Hash64==hash);
            index[hash]=e;textures[hash]=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(e));
        }
        Piece Build(bool on,bool dirt=true)=>Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h),index,
            previewStandardDirt:dirt,previewDirtSecondaryTint:on,previewDirtProperties:true,previewDirtRgNormals:true);
        var before=Build(false).AllModels.SelectMany(m=>m.Meshes).ToArray();
        var after=Build(true).AllModels.SelectMany(m=>m.Meshes).Where(m=>m.ShaderInputs?.GetUInt32(JenkHash.GenHash("MeshPadding1"))==VantaStandardDirtShader.Marker && m.Name.EndsWith("_sh00")).ToArray();
        Assert.NotEmpty(after);
        using var probe=new TextureUploadInspection(SharpDX.Direct3D.DriverType.Warp);
        foreach(var m in after){
            var old=Assert.Single(before,x=>x.Name==m.Name);
            Assert.Null(old.Textures[6]);Assert.Same(textures[control],m.Textures[6]);
            Assert.NotNull(m.Textures[4]);Assert.Null(m.Textures[2]);
            Assert.Equal(old.VertexData,m.VertexData);Assert.Equal(old.Indices,m.Indices);
            Assert.Same(old.Textures[7],m.Textures[7]);
            Assert.Equal("D3D11 upload OK",probe.Check(new MaterialInspectionRow(0,"standard_dirt","control","Specular","","","","","Prepared",()=>m.Textures[6])).State);
        }
        Assert.DoesNotContain(Build(true,false).AllModels.SelectMany(m=>m.Meshes),m=>m.Textures?.Length>6&&m.Textures[6]==textures[control]);
        textures.Remove(control);
        Assert.All(Build(true).AllModels.SelectMany(m=>m.Meshes),m=>Assert.True(m.Textures==null||m.Textures.Length<7||m.Textures[6]==null));
        System.Console.WriteLine($"SECONDARY_BOUND container meshes={after.Length}");
    }

    [SkippableFact]
    public void NativeSecondaryControlSamples()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        var samples=new[]{
            ("prop_am_billboard_pontoon_adverts_01a",0x104efcf010L,"ttdb_maps_4_7",0x6BBB4B969B4DB004UL),
            ("prop_am_chair_stadium_nm38_01c",0x100b010010L,"ttdb_props_3_3",0xFF8BD6278A5F871BUL),
            ("prop_am_window_washer_01a_hd",0xfc2cf0010L,"ttdb_props_0_3",0x72866207012C35E0UL),
            ("prop_am_door_comind_11a_r",0x1007bd9010L,"ttdb_maps_2_7",0x64DAEBCB7CCE43F2UL),
            ("prop_am_dumpster_biohazard_01a",0x1050a9f010L,"ttdb_maps_0_7",0xFA5F72DD7FA14068UL),
            ("prop_am_electricbox_18a",0x105acc2010L,"ttdb_weapons",0x59932052CC65CBEEUL),
            ("prop_am_container_flatrack_lowered",0x1077708010L,"ttdb_props_0_3",0x61FE038C0CFA3860UL),
            ("prop_am_ld_window_drivethru_01a",0x103c7de010L,"ttdb_maps_5_7",0x576219525F62CC95UL)};
        foreach(var (name,offset,store,hash) in samples){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            var arc=TestEnv.OpenArchive(TestEnv.FindTtpf(store));
            var entry=Assert.Single(arc.AllEntries.OfType<Rpf9FileEntry>(),e=>e.TextureInfo?.Hash64==hash);
            var texture=DDSIO.GetTexture(arc.ExtractEtpfTextureWithMips(entry));
            var bytes=DDSIO.GetPixels(texture,0);
            Assert.Equal(texture.Width*texture.Height*4,bytes.Length);
            int count=0;
            foreach(var (slot,rec) in d.ShaderRecords){
                if(StandardDirtBindings.Resolve(rec,d.ShaderSamplers.GetValueOrDefault(slot)) is not { } binding || binding.SecondarySpecular!=hash)continue;
                count++;
                var values=TwoLayerBlendParameters.ReadConstants(s,rec);
                string C(uint k)=>values!=null&&values.TryGetValue(k,out var a)?string.Join(",",a):"absent";
                System.Console.WriteLine($"SECONDARY_CONTROL {name} slot={slot} hash={hash:X16} DXGI={entry.TextureInfo.DxgiFormat} {texture.Width}x{texture.Height} c232={C(0x381999F3)} c236={C(0x73511514)}");
            }
            Assert.True(count>0);
            foreach(var m in d.Geometries){
                System.Console.WriteLine($"ELIGIBILITY {name} {m.Name} skin={m.HasSkinning} uv0={m.Uv0?.Length} uv1={m.Uv1?.Length} colors={m.Colors0?.Length} vertices={m.Positions.Length}");
            }
            foreach(var pal in d.EmbeddedTextures.Values)
                System.Console.WriteLine($"ELIGIBILITY PALETTE {name} {pal.Hash:X16} {pal.Width}x{pal.Height}");
            for(int channel=0;channel<4;channel++){
                int c=channel==0?2:channel==2?0:channel;
                var hist=new int[256];
                for(int i=c;i<bytes.Length;i+=4)hist[bytes[i]]++;
                System.Console.WriteLine($"SECONDARY_PIXELS {hash:X16} {("RGBA"[channel])} min={Array.FindIndex(hist,x=>x>0)} max={Array.FindLastIndex(hist,x=>x>0)} mean={hist.Select((n,k)=>(double)n*k).Sum()/(bytes.Length/4):F3} zero={hist[0]} full={hist[255]}");
            }
        }
    }
}
