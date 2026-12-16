using System.Numerics;

namespace Vanta.Core.Shaders;

public struct AtmosphereShaderParams
{
	public Vector4 StepCount;

	public Vector4 CameraPosition;

	public Vector4 RadBrightnessOpacity;

	public Vector4 AtmosphereColour;

	public Vector4 AtmosphereK;

	public Vector4 AtmosphereG;

	public Vector4 AtmosphereKEStar;

	public uint LightCount;

	public uint LightCountPad0;

	public uint LightCountPad1;

	public uint LightCountPad2;

	public Matrix4x4 LightDirections;

	public Matrix4x4 LightColours;
}
