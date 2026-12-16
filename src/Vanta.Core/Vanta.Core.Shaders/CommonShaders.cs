namespace Vanta.Core.Shaders;

public class CommonShaders : Shader
{
	public CommonShaderCopyDebugVars CopyDebugVars = new CommonShaderCopyDebugVars();

	public ShaderCodeVS EmptyVS = CoreShaders.GetCode<ShaderCodeVS>("EmptyVS");

	public ShaderCodePS CopyDirectPS = CoreShaders.GetCode<ShaderCodePS>("CopyDirectPS");

	public ShaderCodePS CopyDirectPSMS = CoreShaders.GetCode<ShaderCodePS>("CopyDirectPSMS");

	public ShaderCodePS CopyDebugPS = CoreShaders.GetCode<ShaderCodePS>("CopyDebugPS");

	public ShaderCodePS CopyDebugPSMS = CoreShaders.GetCode<ShaderCodePS>("CopyDebugPSMS");

	public CommonShaders()
	{
		Name = "Common";
		VarBuffers[CopyDebugVars.Name] = CopyDebugVars;
		AllCode = new ShaderCode[5] { EmptyVS, CopyDirectPS, CopyDirectPSMS, CopyDebugPS, CopyDebugPSMS };
		CopyDebugPS.InitVars(CopyDebugVars);
		CopyDebugPSMS.InitVars(CopyDebugVars);
	}

	public override Shader Create()
	{
		return new CommonShaders();
	}
}
