using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class StandardDirtCompositionTests
{
    [Theory]
    [InlineData(0,1,1,4,false,0)]
    [InlineData(1,0,1,4,false,0)]
    [InlineData(.5f,.5f,.8f,4,false,.2f)]
    [InlineData(.5f,.5f,.8f,4,true,.2f)]
    [InlineData(.5f,.5f,.5f,4,true,0)]
    [InlineData(1,1,.8f,4,true,1)]
    public void WeightBranches(float a,float v,float i,float s,bool threshold,float expected)
        => Assert.InRange(StandardDirtComposition.Weight(a,v,i,s,threshold),expected-1e-6f,expected+1e-6f);

    [Fact]
    public void ColorStages_PreserveEndpointsAndOverlayBranch()
    {
        var a=new Vector3(.2f,.4f,.8f);
        var b=new Vector3(.25f,.5f,.75f);
        void Equal(Vector3 x,Vector3 y)=>Assert.True(Vector3.Distance(x,y)<1e-6f,$"{x} != {y}");
        Equal(StandardDirtComposition.Overlay(b,a),new Vector3(.1f,.4f,.9f));
        Equal(StandardDirtComposition.LinearStage(a,b,0,1),a);
        Equal(StandardDirtComposition.LinearStage(a,b,1,1),b);
        Equal(StandardDirtComposition.LinearStage(a,b,.5f,.5f),new Vector3(.2125f,.425f,.7875f));
        Equal(StandardDirtComposition.OverlayStage(a,b,0,1),a);
        float luma=.2f*.2125f+.4f*.7154f+.8f*.0721f;
        Equal(StandardDirtComposition.OverlayStage(a,b,1,1),new Vector3(luma*.5f,luma,.5f+luma*.5f));
        Equal(StandardDirtComposition.OverlayStage(a,b,.75f,0),a);
    }

    [Fact]
    public void ConstantPair_RejectsMissingAndNonfinite()
    {
        var values=new Dictionary<uint,float[]>{
            [0x3EECFE54]=new[]{.7f},[0x2A814C6C]=new[]{4f},[0x3BA282D1]=new[]{1f},
            [0x458013DC]=new[]{1f},[0x3BB5EB4C]=new[]{.8f}};
        var p=StandardDirtCompositionParameters.FromConstants(values);
        Assert.True(p.HasCompleteConstants);
        Assert.Equal(.7f,p.StaticFallback);Assert.Equal(4f,p.ThresholdScale);
        Assert.Equal(1f,p.OverlaySelector);Assert.Equal(.8f,p.ColorScale);
        values.Remove(0x3EECFE54);
        values[0x3BB5EB4C]=new[]{float.NaN};
        p=StandardDirtCompositionParameters.FromConstants(values);
        Assert.False(p.HasCompleteConstants);
        Assert.Null(p.StaticFallback);Assert.Null(p.ColorScale);
    }

    [SkippableFact]
    public void RealMaterials_AuthoredConstantsAndVertexAlpha()
    {
        TestEnv.RequireGame();TestEnv.RequireDumps();
        new MaterialsIntegration{DumpsDir=TestEnv.DumpsDir}.Register(null);
        foreach(var (name,offset) in new[]{
            ("prop_am_bowling_ball_01a",0x104a6d6010L),
            ("prop_am_electricbox_18a",0x105acc2010L),
            ("prop_am_roof_vent_01a",0xfc2a9e010L),
            ("prop_am_container_flatrack_lowered",0x1077708010L),
            ("prop_am_chair_stadium_nm38_01c",0x100b010010L),
            ("prop_am_gate_res_02a_frame",0x1061a69010L)
        }){
            var (s,g)=TestEnv.OpenArchive("levels.rpf").LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(s,g,name);
            int count=0;
            foreach(var (slot,record) in d.ShaderRecords){
                var p=StandardDirtCompositionParameters.Read(s,record);
                if(record.EffectHash!=0x512937B5u){Assert.Null(p);continue;}
                Assert.NotNull(p);Assert.True(p.Value.HasCompleteConstants);
                var colors=d.Geometries.Where(x=>x.ShaderIndex==slot&&x.Colors0!=null).SelectMany(x=>x.Colors0).Select(c=>(byte)(c>>24)).ToArray();
                Assert.NotEmpty(colors);count++;
                System.Console.WriteLine($"DIRT_COMPOSITION {name} slot={slot} {p.Value} vertexAlpha={colors.Min()}..{colors.Max()} zero={colors.Count(c=>c==0)} full={colors.Count(c=>c==255)} total={colors.Length}");
            }
            if(name.Contains("gate"))Assert.Equal(0,count);else Assert.True(count>0);
        }
    }
}
