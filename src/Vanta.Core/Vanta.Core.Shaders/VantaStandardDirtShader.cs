using System;

namespace Vanta.Core.Shaders;

/// <summary>Opt-in deferred comparison shader. The alpha-weighted modulation is
/// a preview hypothesis, not the original game's dirt or packed-PBR formula.</summary>
public static class VantaStandardDirtShader
{
    public const uint Marker = 0x56444952;
    private static readonly Lazy<byte[]> Compiled = new(() => VantaTwoLayerShader.CompileSource(Source, "VantaStandardDirt"));
    public static byte[] Bytecode => Compiled.Value;

    private static readonly string TracePath = Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE");
    internal static bool TraceEnabled => !string.IsNullOrWhiteSpace(TracePath);
    private static readonly System.Collections.Generic.HashSet<string> TracedDraws = new();
    internal static void TraceDraw(Vanta.Core.Rendering.RenderableMesh mesh, string shading, string technique, SharpDX.Direct3D11.DeviceContext context)
    {
        if (string.IsNullOrWhiteSpace(TracePath)
            || mesh.Mesh?.Name?.StartsWith("prop_am_",StringComparison.Ordinal) != true) return;
        string key = $"DRAW {mesh.Mesh.Name} {shading} {technique}";
        lock (TracedDraws)
        {
            if (TracedDraws.Count >= 2048 || !TracedDraws.Add(key)) return;
            try {
                System.IO.File.AppendAllText(TracePath,key+Environment.NewLine);
                if (shading != "DepthOnly" && mesh.GetTexture(4)?.ShaderResourceView is { } expected
                    && Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_PALETTE_SRV") == "1"){
                    using var actual=context.VertexShader.GetShaderResources(5,1)[0];
                    System.IO.File.AppendAllText(TracePath,
                        $"PALETTE_SRV {mesh.Mesh.Name} {shading} expected={expected.Description.Format} bound={actual?.Description.Format} same={actual?.NativePointer==expected.NativePointer}"+Environment.NewLine);
                }
            }
            catch (System.IO.IOException) { }
        }
    }

    public const string Source = """
        cbuffer Mesh : register(b4) {
            uint TextureStatus : packoffset(c0.x);
            uint ColourTintMode : packoffset(c2.y);
            float EmissiveMult : packoffset(c2.z);
            float BumpScale : packoffset(c2.w);
            float MeshSmoothness : packoffset(c3.y);
            float MeshMetallicity : packoffset(c3.z);
            float UseVertexWearMask : packoffset(c4.x);
        };
        Texture2D Albedo : register(t0);
        Texture2D Normal0 : register(t1);
        Texture2D Secondary : register(t6);
        Texture2D SecondaryControl : register(t7);
        Texture2D PrimaryProperties : register(t8);
        SamplerState S0 : register(s0);
        SamplerState S1 : register(s1);
        SamplerState S2 : register(s6);
        SamplerState SControl : register(s7);
        SamplerState SProperties : register(s8);
        // Preserve the full DefaultVSDEx signature, including unused fields.
        // Removing them changes register packing and breaks VS->PS linkage on D3D11.
        struct In {
            float4 pos : SV_POSITION;
            float3 n : NORMAL0;
            float4 tint : COLOR0;
            float4 control : COLOR1;
            float4 rawColor : COLOR2;
            float2 uv0 : TEXCOORD0;
            float2 uv1 : TEXCOORD1;
            float2 uv2 : TEXCOORD2;
            float4 tangent : TEXCOORD3;
            float3 bitangent : TEXCOORD4;
            float4 extra : TEXCOORD5;
        };
        struct Out {
            float4 albedo : SV_Target0;
            float4 normal : SV_Target1;
            float4 material : SV_Target2;
            float4 extra : SV_Target3;
        };
        float3 SafeUnit(float3 v, float3 fallback) {
            float len2 = dot(v,v);
            return len2 > 1e-12 && len2 < 3.4e38 ? v * rsqrt(len2) : fallback;
        }
        // An interpolated tangent frame is not guaranteed to remain orthogonal.
        // Preserve the supplied UV orientation, removing normal-axis leakage.
        float3 PreviewNormal(float3 n, float4 tangent, float3 bitangent, float2 xy, float strength) {
            float3 t = SafeUnit(tangent.xyz - n * dot(n,tangent.xyz),float3(0,0,0));
            float3 b = SafeUnit(bitangent - n * dot(n,bitangent),float3(0,0,0));
            float signHint = tangent.w < 0 ? -1 : 1;
            if (dot(t,t) == 0) {
                if (dot(b,b) == 0) return n;
                t = cross(b,n) * signHint;
            }
            float3 orthogonalB = cross(n,t);
            float orientation = dot(orthogonalB,b);
            float handedness = abs(orientation) > 1e-5 ? (orientation < 0 ? -1 : 1) : signHint;
            b = orthogonalB * handedness;
            float z = sqrt(saturate(1-dot(xy,xy)));
            return SafeUnit(n*z + (t*xy.x+b*xy.y)*strength,n);
        }
        Out Main(In i) {
            Out o;
            float3 a = Albedo.Sample(S0,i.uv0).rgb;
            if (ColourTintMode == 1) {
                // For authored c232=1, c236=0 only: native tint-weight subexpression reduces to A.
                // Other native color/detail operations are not reconstructed here.
                float tintWeight = (TextureStatus & 64) != 0 ? saturate(SecondaryControl.Sample(SControl,i.uv0).a) : 1;
                a *= lerp(float3(1,1,1),i.tint.rgb,tintWeight);
            }
            if ((TextureStatus & 32) != 0) {
                float4 b = Secondary.Sample(S2,i.uv1);
                // Conservative, bounded modulation. No claim that original alpha encodes wear.
                // Native attr0.w is the alpha of the first vertex color stream.
                // The legacy multiplier is retained: runtime instance weight is unresolved.
                float mask = UseVertexWearMask == 1 ? saturate(i.rawColor.a) : 1;
                a *= lerp(float3(1,1,1),saturate(b.rgb),0.65*saturate(b.a)*mask);
            }
            o.albedo = float4(a,1);
            float3 n = SafeUnit(i.n,float3(0,0,1));
            // Zero strength must reproduce the geometric normal even when XY is
            // on/outside the unit disk and the reconstructed tangent-Z is zero.
            if ((TextureStatus & 2) != 0 && BumpScale > 0) {
                float2 xy = Normal0.Sample(S1,i.uv0).xy*2-1;
                n = PreviewNormal(n,i.tangent,i.bitangent,xy,BumpScale);
            }
            o.normal = float4(saturate(n*0.5+0.5),1);
            float smoothness = saturate(MeshSmoothness);
            float metallicity = saturate(MeshMetallicity);
            if ((TextureStatus & 128) != 0) {
                // Primary-only hypothesis from native property flow:
                // G -> roughness-like signal, R -> metallic-like attenuation.
                // Convert to Vanta's smoothness/metallic contract. Ignore B/A.
                float2 p = PrimaryProperties.Sample(SProperties,i.uv0).rg;
                smoothness = 1-saturate(p.g);
                metallicity = saturate(p.r);
            }
            o.material = float4(smoothness,metallicity,1,1);
            o.extra = float4(1,0,EmissiveMult,0);
            return o;
        }
        """;
}
