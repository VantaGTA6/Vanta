using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class EnvironmentMapShaderVars : ShaderVarBuffer
{
	public ShaderVar View = new ShaderVar(ShaderVarType.Float4x4, "View");

	public ShaderVar SampleCountMult = new ShaderVar(ShaderVarType.Float4, "SampleCountMult");

	public EnvironmentMapShaderVars()
	{
		Name = "EnvMapVars";
		Init(true, View, SampleCountMult);
	}
}
