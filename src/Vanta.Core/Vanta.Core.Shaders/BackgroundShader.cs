using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class BackgroundShader : Shader
{
	public ShaderCodeVS BackgroundVS = CoreShaders.GetCode<ShaderCodeVS>("BackgroundVS");

	public ShaderCodePS BackgroundPS = CoreShaders.GetCode<ShaderCodePS>("BackgroundPS");

	public BackgroundShaderVars BackgroundVars = new BackgroundShaderVars();

	public ShaderTexture BackgroundMap = new ShaderTexture("BackgroundMap");

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	public BackgroundShader()
	{
		Name = "BackgroundShader";
		Order = -1000000;
		VarBuffers[BackgroundVars.Name] = BackgroundVars;
		AllCode = new ShaderCode[2] { BackgroundVS, BackgroundPS };
		BackgroundVS.RequiredVertexLayout = new VertexLayout("P");
		BackgroundVS.InitVars(BackgroundVars);
		BackgroundPS.InitVars(BackgroundVars);
		BackgroundPS.InitTextures(BackgroundMap);
		MainTechnique.Init(new ShaderPass(BackgroundVS, BackgroundPS));
		Techniques[MainTechnique.Name] = MainTechnique;
	}

	public override Shader Create()
	{
		return new BackgroundShader();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		return MainTechnique;
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		if (!(inst.Inst.EntityRef is BackgroundBox backgroundBox))
		{
			return true;
		}
		if (!backgroundBox.ShouldRender)
		{
			return true;
		}
		RenderableSceneViewProjection projection = view.GetProjection(inst.Inst.Projection);
		if (projection == null)
		{
			return false;
		}
		BackgroundVars.ViewProj.Set(ref projection.Params.ViewProjMatrix);
		BackgroundMap.Update(inst.Mesh.GetTexture(0));
		return base.Render(context, view, ref inst);
	}
}
