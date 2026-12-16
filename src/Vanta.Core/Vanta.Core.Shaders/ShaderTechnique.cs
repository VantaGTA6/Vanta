namespace Vanta.Core.Shaders;

public class ShaderTechnique
{
	public string Name;

	public ShaderPass[] Passes;

	public ShaderTechnique()
	{
	}

	public ShaderTechnique(string name)
	{
		Name = name;
	}

	public ShaderTechnique(string name, ShaderPass[] passes)
	{
		Name = name;
		Passes = passes;
	}

	public void Init(params ShaderPass[] passes)
	{
		Passes = passes;
	}
}
