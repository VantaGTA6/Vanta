using System;
using System.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class HDRShaderBloomVars : ShaderVarBuffer
{
	public ShaderVar SampleWeights = new ShaderVar(ShaderVarType.Float4, "SampleWeights", 15);

	public ShaderVar BrightThreshold = new ShaderVar(ShaderVarType.UInt, "BrightThreshold");

	public ShaderVar HOutputWidth = new ShaderVar(ShaderVarType.UInt, "HOutputWidth");

	public ShaderVar HInputSizeX = new ShaderVar(ShaderVarType.Int, "HInputSizeX");

	public ShaderVar HInputSizeY = new ShaderVar(ShaderVarType.Int, "HInputSizeY");

	public ShaderVar VOutputSizeX = new ShaderVar(ShaderVarType.Int, "VOutputSizeX");

	public ShaderVar VOutputSizeY = new ShaderVar(ShaderVarType.Int, "VOutputSizeY");

	public ShaderVar VInputSizeX = new ShaderVar(ShaderVarType.Int, "VInputSizeX");

	public ShaderVar VInputSizeY = new ShaderVar(ShaderVarType.Int, "VInputSizeY");

	public HDRShaderBloomVars()
	{
		Name = "HDRBloomVars";
		Init(true, SampleWeights, BrightThreshold, HOutputWidth, HInputSizeX, HInputSizeY, VOutputSizeX, VOutputSizeY, VInputSizeX, VInputSizeY);
		UpdateSampleWeights(3f, 1f);
	}

	public void UpdateSampleWeights(float fDeviation, float fMultiplier)
	{
		Vector4[] array = new Vector4[15];
		float num = fMultiplier * GaussianDistribution(0f, 0f, fDeviation);
		array[7] = new Vector4(num, num, num, 1f);
		for (int i = 1; i < 8; i++)
		{
			num = fMultiplier * GaussianDistribution(i, 0f, fDeviation);
			array[7 - i] = new Vector4(num, num, num, 1f);
		}
		for (int j = 8; j < 15; j++)
		{
			array[j] = array[14 - j];
		}
		SampleWeights.SetArray(array);
	}

	private float GaussianDistribution(float x, float y, float rho)
	{
		return 1f / MathF.Sqrt((float)Math.PI * 2f * rho * rho) * MathF.Exp((0f - (x * x + y * y)) / (2f * rho * rho));
	}
}
