using System;

namespace Vanta.Core.Shaders;

/// <summary>Turns the diffuse light of the sky into the light of a room: its mean strength, no colour, a little less from below.</summary>
public static class VantaIndoorLightShader
{
	private static readonly Lazy<byte[]> Compiled = new(() => VantaTwoLayerShader.CompileSource(Source, "VantaIndoorLight"));

	public static byte[] Bytecode => Compiled.Value;

	// The input is what EnvMapIrradianceVS gives: the direction of the pixel in the cube.
	private const string Source = """
		TextureCube Sky : register(t0);
		SamplerState Linear : register(s0);
		float4 Main(float4 pos : SV_POSITION, float4 dir : TEXCOORD0) : SV_TARGET
		{
		    float3 sum = Sky.Sample(Linear, float3(1,0,0)).rgb + Sky.Sample(Linear, float3(-1,0,0)).rgb
		        + Sky.Sample(Linear, float3(0,1,0)).rgb + Sky.Sample(Linear, float3(0,-1,0)).rgb
		        + Sky.Sample(Linear, float3(0,0,1)).rgb + Sky.Sample(Linear, float3(0,0,-1)).rgb;
		    float light = dot(sum / 6, float3(0.2126, 0.7152, 0.0722));
		    float up = normalize(dir.xyz).z;
		    return float4((light * (1 + 0.15 * up)).xxx, 1);
		}
		""";
}
