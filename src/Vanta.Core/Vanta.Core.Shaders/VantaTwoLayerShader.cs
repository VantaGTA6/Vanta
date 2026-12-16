using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Vanta.Core.Shaders;

/// <summary>Independent deferred preview for verified static two-layer materials.
/// Reuses DefaultVSDEx and the existing four-target Vanta G-buffer contract.
/// Not the original game shader: packed material channels, PXM and dirt are not reconstructed.</summary>
public static class VantaTwoLayerShader
{
    public const uint Marker = 0x56414E54;
    private static readonly Lazy<byte[]> Compiled = new(Compile);
    public static byte[] Bytecode => Compiled.Value;

    // Reuse otherwise unused mesh constants for this explicitly marked opaque technique.
    // NoiseSettings = softness, intensity, offset, flags (1 invert, 2 mask UV1, 4 use layer alpha).
    // ParamsMasks = RGBA mask weights. Slot 3 = independent mask, slot 6 = second albedo.
    public const string Source = """
        cbuffer Mesh : register(b4) {
            uint TextureStatus : packoffset(c0.x);
            uint ColourTintMode : packoffset(c2.y);
            float EmissiveMult : packoffset(c2.z);
            float BumpScale : packoffset(c2.w);
            float MeshSmoothness : packoffset(c3.y);
            float MeshMetallicity : packoffset(c3.z);
            float4 Blend : packoffset(c4);
            float4 MaskWeights : packoffset(c7);
        };
        Texture2D Albedo : register(t0);
        Texture2D Normal0 : register(t1);
        Texture2D Mask : register(t3);
        Texture2D Albedo2 : register(t6);
        Texture2D Normal1 : register(t7);
        SamplerState S0 : register(s0);
        SamplerState S1 : register(s1);
        SamplerState SMask : register(s3);
        SamplerState S2 : register(s6);
        SamplerState SN1 : register(s7);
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
        };
        struct Out {
            float4 albedo : SV_Target0;
            float4 normal : SV_Target1;
            float4 material : SV_Target2;
            float4 extra : SV_Target3;
        };
        float3 SafeUnit(float3 v) { return v * rsqrt(max(dot(v,v), 1e-12)); }
        Out Main(In i) {
            Out o;
            float4 a = Albedo.Sample(S0,i.uv0);
            float4 b = Albedo2.Sample(S2,i.uv1);
            uint flags = (uint)Blend.w;
            float4 mask = Mask.Sample(SMask, (flags & 2) != 0 ? i.uv1 : i.uv0);
            float h = dot(mask,MaskWeights);
            if ((flags & 1) != 0) h = 1-h;
            float t = saturate(i.control.r*(1+h));
            float k = rcp(max(0.001, Blend.x*Blend.x));
            float w = saturate(t/max(0.01,t+k*(1-t))*min(Blend.y,3)+Blend.z);
            if ((flags & 4) != 0) w *= b.a;
            // Retain Vanta's existing palette treatment of the base layer.
            if (ColourTintMode == 1) a.rgb *= i.tint.rgb;
            o.albedo = float4(lerp(a.rgb,b.rgb,w),1);
            float3 n = dot(i.n,i.n)>1e-12 ? SafeUnit(i.n) : float3(0,0,1);
            // UV1 tangent frame is not recovered. Retain the UV0 base normal and
            // skip the bump transform when its scale is zero or its frame is invalid.
            if ((TextureStatus & 2) != 0 && BumpScale != 0) {
                float3 t = i.tangent.xyz-n*dot(n,i.tangent.xyz);
                float3 b = i.bitangent-n*dot(n,i.bitangent);
                if (dot(t,t)>1e-12 && dot(b,b)>1e-12) {
                    t=SafeUnit(t);
                    float3 orthogonalBit=cross(n,t);
                    float orientation=dot(orthogonalBit,SafeUnit(b));
                    if (abs(orientation)>1e-6) {
                        orthogonalBit *= orientation<0 ? -1 : 1;
                        float2 xy = Normal0.Sample(S1,i.uv0).xy*2-1;
                        float3 mapped=n*sqrt(saturate(1-dot(xy,xy)))+
                            (t*xy.x+orthogonalBit*xy.y)*BumpScale;
                        if (dot(mapped,mapped)>1e-12) n=SafeUnit(mapped);
                    }
                }
            }
            o.normal = float4(saturate(n*0.5+0.5),1);
            o.material = float4(saturate(MeshSmoothness),saturate(MeshMetallicity),1,1);
            o.extra = float4(1,0,EmissiveMult,0);
            return o;
        }
        """;

    [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall)]
    private static extern int D3DCompile(byte[] src, UIntPtr length, IntPtr name, IntPtr defines,
        IntPtr include, [MarshalAs(UnmanagedType.LPStr)] string entry,
        [MarshalAs(UnmanagedType.LPStr)] string target, uint flags1, uint flags2,
        out IntPtr code, out IntPtr errors);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr BlobPointer(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate UIntPtr BlobSize(IntPtr self);

    private static byte[] ReadBlob(IntPtr blob)
    {
        IntPtr vt = Marshal.ReadIntPtr(blob);
        var ptr = Marshal.GetDelegateForFunctionPointer<BlobPointer>(Marshal.ReadIntPtr(vt, 3 * IntPtr.Size));
        var size = Marshal.GetDelegateForFunctionPointer<BlobSize>(Marshal.ReadIntPtr(vt, 4 * IntPtr.Size));
        var result = new byte[checked((int)size(blob).ToUInt64())];
        Marshal.Copy(ptr(blob), result, 0, result.Length);
        return result;
    }

    private static byte[] Compile() => CompileSource(Source, "VantaTwoLayer");

    internal static byte[] CompileSource(string source, string label, string profile = "ps_4_0")
    {
        IntPtr code = IntPtr.Zero, errors = IntPtr.Zero;
        try
        {
            byte[] src = Encoding.UTF8.GetBytes(source);
            int hr = D3DCompile(src, (UIntPtr)src.Length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                "Main", profile, 1u << 15, 0, out code, out errors);
            if (hr < 0 || code == IntPtr.Zero)
            {
                Vanta.Core.Engine.Console.Write(label, errors == IntPtr.Zero
                    ? $"D3DCompile failed: 0x{hr:X8}" : Encoding.UTF8.GetString(ReadBlob(errors)));
                return null;
            }
            return ReadBlob(code);
        }
        catch (Exception ex)
        {
            Vanta.Core.Engine.Console.Write(label, ex.Message);
            return null;
        }
        finally
        {
            if (code != IntPtr.Zero) Marshal.Release(code);
            if (errors != IntPtr.Zero) Marshal.Release(errors);
        }
    }
}
