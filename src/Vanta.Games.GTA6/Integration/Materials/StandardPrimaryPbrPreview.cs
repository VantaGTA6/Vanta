using System;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Deliberately narrow diagnostic: only the two RC3 standard controls,
/// verified primary hashes, neutral detail branch and known flat secondary.
/// Not a native material-equivalence claim. No secondary channel semantics.</summary>
public static class StandardPrimaryPbrPreview
{
    internal const ulong FlatSecondary = 0x59932052CC65CBEEUL;
    internal static ulong Hash(ShaderRecord r,IReadOnlyDictionary<int,ulong> samplers,uint parameter)
    {
        if(r?.ParamHashes==null||samplers==null)return 0;
        int i=Array.IndexOf(r.ParamHashes,parameter);
        return i>=0&&samplers.TryGetValue(i,out var h)?h:0;
    }
    internal static bool IsControl(string name,ShaderRecord r,IReadOnlyDictionary<int,ulong> samplers,ReadOnlySpan<byte> data)
    {
        ulong expected=name switch{
            "prop_am_camera_action_01a"=>0xFB9893DAE764618EUL,
            "prop_am_shelf_plastic_02b"=>0x85545ECF10B028B5UL,_=>0UL};
        if(expected==0||r?.EffectHash!=JenkHash.GenHash("standard")||Hash(r,samplers,0xC6F46E79)!=expected
            ||Hash(r,samplers,0x739E3D0D)!=FlatSecondary)return false;
        var c=TwoLayerBlendParameters.ReadConstants(data,r);
        if(c==null)return false;
        bool Eq(uint h,params float[] v)=>c.TryGetValue(h,out var a)&&a.AsSpan().SequenceEqual(v);
        return Eq(0x6022028B,0,0,24,24)&&Eq(0x381999F3,0)&&Eq(0x73511514,0)
            &&Eq(0x8B8582AC,0)&&Eq(0xB5FE3ACB,0)&&Eq(0xF6712B81,1);
    }
    internal static Texture Resolve(ShaderRecord r,IReadOnlyDictionary<int,ulong> samplers,ulong albedo,ulong normal,
        Func<ulong,Texture> resolve,IReadOnlyDictionary<ulong,Rpf9FileEntry> index)
    {
        ulong h=Hash(r,samplers,0xC6F46E79);
        if(h==0||h==albedo||h==normal||Hash(r,samplers,0xC8E8C282)!=albedo||Hash(r,samplers,0x1E77BF4C)!=normal
            ||Hash(r,samplers,0x739E3D0D)!=FlatSecondary||!index.TryGetValue(h,out var e)
            ||e.TextureInfo is not {Slices:1,DxgiFormat:71u or 98u} info
            ||!index.TryGetValue(FlatSecondary,out var f)||f.TextureInfo is not {Width:4,Height:4,Slices:1,DxgiFormat:71u})return null;
        var secondary=resolve(FlatSecondary);
        if(secondary is not {Format:TextureFormat.BC1,Width:4,Height:4,Depth:1,IsCube:false})return null;
        var pixels=DDSIO.GetPixels(secondary,0);
        if(pixels?.Length!=64)return null;
        for(int i=0;i<pixels.Length;i+=4)
            if(pixels[i]!=127||pixels[i+1]!=0||pixels[i+2]!=0||pixels[i+3]!=255)return null;
        var t=resolve(h);
        return t!=null&&t.Width==info.Width&&t.Height==info.Height&&StandardDirtPropertyPreview.IsCandidate(t,info.DxgiFormat)?t:null;
    }
}
