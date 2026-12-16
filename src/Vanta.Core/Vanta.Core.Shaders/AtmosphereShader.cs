using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class AtmosphereShader : Shader
{
	public ShaderCodeVS AtmosphereVS = CoreShaders.GetCode<ShaderCodeVS>("AtmosphereVS");

	public ShaderCodePS AtmospherePS = CoreShaders.GetCode<ShaderCodePS>("AtmospherePS");

	public AtmosphereShaderVars AtmosphereVars = new AtmosphereShaderVars();

	public AtmosphereShaderParams CurrentParams;

	public Matrix4x4 CurrentViewRel;

	public AtmosphereShader()
	{
		Name = "AtmosphereShader";
		VarBuffers[AtmosphereVars.Name] = AtmosphereVars;
		AllCode = new ShaderCode[2] { AtmosphereVS, AtmospherePS };
		AtmosphereVS.InitVars(AtmosphereVars);
		AtmospherePS.InitVars(AtmosphereVars);
	}

	public override Shader Create()
	{
		return new AtmosphereShader();
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		PostScene postScene = view.PostScene;
		if (postScene == null)
		{
			return false;
		}
		if (Renderer == null)
		{
			return false;
		}
		RenderableMesh invertedCube = Renderer.RenderShapes.InvertedCube;
		ShaderResourceView sceneColour = postScene.GetSceneColour(view);
		ShaderResourceView sceneDepth = postScene.GetSceneDepth(view);
		int sceneDepthSampleCount = postScene.GetSceneDepthSampleCount(view);
		if (sceneColour == null)
		{
			return false;
		}
		if (!(inst.Mesh.Model?.Model is Atmosphere atmosphere))
		{
			return false;
		}
		RenderableSceneViewProjection projection = view.GetProjection(inst.Inst.Projection);
		if (projection == null)
		{
			return false;
		}
		postScene.SetPrimary(context);
		postScene.ClearPrimary(context);
		Entity entityRef = inst.Inst.EntityRef;
		AtmosphereParams atmosphereParams = atmosphere.Params;
		AtmosphereLightSource[] lightSources = atmosphere.LightSources;
		int num = lightSources.Length;
		Vector3 translation = inst.Inst.WorldMatrix.Translation;
		Matrix4x4 m = Matrix4x4Ext.Invert(in inst.Inst.WorldMatrix);
		CurrentViewRel = projection.Params.RelMatrix;
		CurrentParams.StepCount = new Vector4(15f, sceneDepthSampleCount, 0f, 0f);
		CurrentParams.CameraPosition = new Vector4(m.MultiplyRot(-translation), 0f);
		CurrentParams.RadBrightnessOpacity = new Vector4(atmosphereParams.AtmosphereInnerRad, atmosphereParams.AtmosphereOuterRad, atmosphereParams.AtmosphereBrightness, atmosphereParams.AtmosphereOpacity);
		CurrentParams.AtmosphereColour = atmosphereParams.AtmosphereColour;
		CurrentParams.AtmosphereK = atmosphereParams.AtmosphereK;
		CurrentParams.AtmosphereG = atmosphereParams.AtmosphereG;
		CurrentParams.AtmosphereKEStar = atmosphereParams.AtmosphereKEStar;
		CurrentParams.LightCount = (uint)num;
		CurrentParams.LightDirections = Matrix4x4.Identity;
		CurrentParams.LightColours = Matrix4x4.Identity;
		for (int i = 0; i < num; i++)
		{
			AtmosphereLightSource atmosphereLightSource = lightSources[i];
			CurrentParams.LightDirections.Row(in atmosphereLightSource.Direction, i);
			CurrentParams.LightColours.Row(in atmosphereLightSource.Colour, i);
		}
		AtmosphereVars.World.Set(ref inst.Inst.WorldMatrix);
		AtmosphereVars.WorldInv.Set(ref m);
		AtmosphereVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		AtmosphereVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		AtmosphereVars.ViewProjInv.Set(ref projection.Params.ViewProjInvMatrix);
		AtmosphereVars.AtmoParams.SetStruct(ref CurrentParams);
		AtmosphereVars.Update(context);
		Renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		AtmosphereVS.Begin(context);
		AtmospherePS.Begin(context);
		context.PixelShader.SetShaderResource(0, sceneColour);
		context.PixelShader.SetShaderResource(1, sceneDepth);
		context.PixelShader.SetShaderResource(2, sceneDepth);
		context.InputAssembler.InputLayout = AtmosphereVS.GetInputLayout(Device, invertedCube.VertexLayout);
		invertedCube.Render(context);
		AtmosphereVS.End(context);
		AtmospherePS.End(context);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.PixelShader.SetShaderResource(2, null);
		context.InputAssembler.InputLayout = null;
		bool flag = postScene.RenderPrimaryToSceneColour(context, view);
		AtmospherePostPass[] postPasses = atmosphere.PostPasses;
		if (flag && postPasses != null)
		{
			for (int j = 0; j < postPasses.Length; j++)
			{
				postPasses[j].Render(context, Renderer, view, projection, atmosphere, entityRef);
			}
		}
		return flag;
	}
}
