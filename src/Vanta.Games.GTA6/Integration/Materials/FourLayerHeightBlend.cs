using System;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>CPU reference for the DPM four-term approximation with a unit transition factor.
/// The GPU preview uses the same approximation.</summary>
public readonly record struct FourLayerHeightBlend(Vector4 Offset, Vector4 Scale, Vector4 Softness, Vector4 Enabled)
{
    public static FourLayerHeightBlend? Read(ReadOnlySpan<byte> data, ShaderRecord record)
    {
        if (record?.EffectHash != 0x0ad54cb9u) return null;
        var constants=TwoLayerBlendParameters.ReadConstants(data,record);
        if(constants==null) return null;
        Vector4? Get(uint h) => constants.TryGetValue(h,out var a) && a.Length==4
            ? new Vector4(a[0],a[1],a[2],a[3]) : null;
        Vector4? offset=Get(0x03754af2), scale=Get(0xb2339a6c), softness=Get(0xcbc6c5b3), enabled=Get(0xf24b51f2);
        if(offset==null || scale==null || softness==null || enabled==null) return null;
        for(int i=0;i<4;i++) if(enabled.Value[i] is not (0f or 1f)) return null;
        return new(offset.Value,scale.Value,softness.Value,enabled.Value);
    }

    /// <summary>All-or-nothing resource set for the opt-in four-term approximation.
    /// Constants use a four-texel float32 texture to avoid changing the shared mesh buffer.</summary>
    public Texture[] TryCreateGpuResources(LayeredMaterialBindings.Inputs bindings, Func<ulong,Texture> resolve, string name)
    {
        if (Enabled == Vector4.Zero || TryResolvePackedMaps(bindings, resolve) is not { } maps)
            return null;
        byte[] data=new byte[64];
        var vectors=new[]{Offset,Scale,Softness,Enabled};
        for(int j=0;j<4;j++) for(int k=0;k<4;k++)
            BitConverter.TryWriteBytes(data.AsSpan(j*16+k*4,4),vectors[j][k]);
        var constants = Texture.Create(name + "_height_constants", 4, 1, TextureFormat.R32G32B32A32F, data, false, TextureSamplerPreset.PointClamp);
        return [.. maps, constants];
    }

    internal static Texture[] TryResolvePackedMaps(LayeredMaterialBindings.Inputs bindings, Func<ulong, Texture> resolve)
    {
        if (bindings?.Layers.Count != 4 || resolve == null)
            return null;

        var maps = new Texture[4];
        for (int layer = 0; layer < maps.Length; layer++)
        {
            ulong hash = bindings.Layers[layer].MaterialA;
            var texture = hash == 0 ? null : resolve(hash);
            if (texture is not { IsCube: false, Depth: 1, Width: > 0, Height: > 0 }
                || texture.Format is not (TextureFormat.BC1 or TextureFormat.BC3 or TextureFormat.BC7
                    or TextureFormat.A8R8G8B8 or TextureFormat.A8B8G8R8))
                return null;
            maps[layer] = texture;
        }
        return maps;
    }

    public Vector4 ApplyNear(Vector4 weights, Vector4 heights)
    {
        static float Sat(float x)=>Math.Clamp(x,0,1);
        if(Enabled==Vector4.Zero) return weights;
        Vector4 b=Vector4.Zero;
        for(int i=0;i<4;i++) b[i]=Sat(Math.Max(.01f,(heights[i]-Offset[i])*Scale[i])*weights[i]);
        float max=Math.Max(Math.Max(b.X,b.Y),Math.Max(b.Z,b.W));
        if(max<=1e-8f) return weights;
        Vector4 d=Vector4.Zero;
        for(int i=0;i<4;i++)
        {
            float p=20-19*Sat((Softness[i]-.2f)*1.75438595f);
            // Discard negligible terms before summing; negative terms must not dilute the denominator.
            d[i]=Math.Max(0f,MathF.Pow(b[i]/max,p)-.001f);
        }
        float sum=Vector4.Dot(d,Vector4.One);
        if(sum<=1e-8f) return weights;
        Vector4 chosen=Vector4.Zero;
        for(int i=0;i<4;i++) chosen[i]=Enabled[i]*Sat(d[i]/sum);
        float used=Vector4.Dot(chosen,Vector4.One);
        return chosen+Math.Max(0,1-used)*weights;
    }
}
