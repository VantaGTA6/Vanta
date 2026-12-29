using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class EnvironmentMapShader : Shader
{
	public EnvironmentMapShaderVars Vars = new EnvironmentMapShaderVars();

	public ShaderCodeVS IrradianceVS = CoreShaders.GetCode<ShaderCodeVS>("EnvMapIrradianceVS");

	public ShaderCodePS IrradiancePS = CoreShaders.GetCode<ShaderCodePS>("EnvMapIrradiancePS");

	public ShaderCodeVS SplitSumVS = CoreShaders.GetCode<ShaderCodeVS>("EnvMapSplitSumVS");

	public ShaderCodePS SplitSumPS = CoreShaders.GetCode<ShaderCodePS>("EnvMapSplitSumPS");

	public ShaderCodeVS BRDFVS = CoreShaders.GetCode<ShaderCodeVS>("EnvMapBRDFVS");

	public ShaderCodePS BRDFPS = CoreShaders.GetCode<ShaderCodePS>("EnvMapBRDFPS");

	/// <summary>Null when it could not be compiled: rooms then keep the light of the sky.</summary>
	public ShaderCodePS IndoorPS = VantaIndoorLightShader.Bytecode is { } code ? new ShaderCodePS { Name = "VantaIndoorLightPS", Bytecode = code } : null;

	public ShaderTexture EnvMapPrimary = new ShaderTexture("EnvMapPrimary");

	public EnvironmentMapShader()
	{
		Name = "EnvironmentMap";
		VarBuffers[Vars.Name] = Vars;
		AllCode = new ShaderCode[6] { IrradianceVS, IrradiancePS, SplitSumVS, SplitSumPS, BRDFVS, BRDFPS };
		IrradianceVS.InitVars(Vars);
		IrradiancePS.InitVars(Vars);
		IrradiancePS.InitTextures(EnvMapPrimary);
		if (IndoorPS != null)
		{
			IndoorPS.InitVars(Vars);
			IndoorPS.InitTextures(EnvMapPrimary);
			AllCode = [.. AllCode, IndoorPS];
		}
	}

	public override Shader Create()
	{
		return new EnvironmentMapShader();
	}
}
