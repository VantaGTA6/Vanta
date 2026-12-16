using System;
using System.Numerics;
using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Isolated arithmetic recovered from standard_dirt PS 9cc32231f63c0eac.
/// Inputs are explicit because the runtime instance descriptor and earlier color stages
/// are not yet reconstructed. Not used to select or replace a renderer shader.</summary>
public readonly record struct StandardDirtCompositionParameters(float? StaticFallback, float? ThresholdScale,
    float? ThresholdSelector, float? OverlaySelector, float? ColorScale)
{
    // Offsets 20,24,28,60,64 of the standard_dirt material buffer.
    public static StandardDirtCompositionParameters? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record?.EffectHash != MaterialRoles.StandardDirtEffect) return null;
        var values=TwoLayerBlendParameters.ReadConstants(data,record);
        return values==null?null:FromConstants(values);
    }
    public static StandardDirtCompositionParameters FromConstants(IReadOnlyDictionary<uint,float[]> values)
    {
        float? One(uint h)=>values!=null && values.TryGetValue(h,out var a)
            && a is {Length:1} && float.IsFinite(a[0])?a[0]:null;
        return new(One(0x3EECFE54),One(0x2A814C6C),One(0x3BA282D1),One(0x3D3EDE5F)??One(0x458013DC),One(0x3BB5EB4C));
    }

    // Do not substitute StaticFallback for the runtime descriptor value.
    public bool HasCompleteConstants => StaticFallback.HasValue && ThresholdScale.HasValue &&
        ThresholdSelector.HasValue && OverlaySelector.HasValue && ColorScale.HasValue;
}

public static class StandardDirtComposition
{
    public static float Weight(float textureAlpha, float vertexAlpha, float instanceWeight,
        float thresholdScale, bool threshold)
    {
        float a=textureAlpha*vertexAlpha;
        return threshold ? Math.Clamp((a-1+instanceWeight)*thresholdScale,0,1) : a*instanceWeight;
    }

    public static Vector3 Overlay(Vector3 basis,Vector3 blend)
    {
        static float Channel(float b,float s)=>b>.5f?1-2*(1-b)*(1-s):2*b*s;
        return new(Channel(basis.X,blend.X),Channel(basis.Y,blend.Y),Channel(basis.Z,blend.Z));
    }

    // 0xd7c..0xdcc: desaturate the first color by the scaled weight.
    // 0xdd4..0xe20: overlay with the second color, which selects the branch.
    // 0xe8c..0xf48: interpolate the first color toward that result.
    // "first" and "second" refer to register values, not raw texture samples.
    public static Vector3 OverlayStage(Vector3 first,Vector3 second,float weight,float colorScale)
    {
        float t=weight*colorScale;
        float luma=Vector3.Dot(first,new Vector3(.2125f,.7154f,.0721f));
        var gray=Vector3.Lerp(first,new Vector3(luma),t);
        return Vector3.Lerp(first,Overlay(second,gray),t);
    }

    public static Vector3 LinearStage(Vector3 first,Vector3 second,float weight,float colorScale)
        => Vector3.Lerp(first,second,weight*colorScale);
}
