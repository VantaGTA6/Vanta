using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;

namespace Vanta.Core.Shaders;

public class Text3DShader : Shader
{
	public ShaderCodeVS VSForward = CoreShaders.GetCode<ShaderCodeVS>("Text3DVSF");

	public ShaderCodeVS VSDeferred = CoreShaders.GetCode<ShaderCodeVS>("Text3DVSD");

	public ShaderCodeVS VSShadow = CoreShaders.GetCode<ShaderCodeVS>("Text3DVSS");

	public ShaderCodePS PSForward = CoreShaders.GetCode<ShaderCodePS>("Text3DPSF");

	public ShaderCodePS PSDeferred = CoreShaders.GetCode<ShaderCodePS>("Text3DPSD");

	public ShaderCodePS PSShadow = CoreShaders.GetCode<ShaderCodePS>("Text3DPSS");

	public ShaderTexture DistanceMap = new ShaderTexture("DistanceMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTechnique Forward = new ShaderTechnique("Forward");

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique Shadow = new ShaderTechnique("Shadow");

	public Text3DShaderInstVars InstVars = new Text3DShaderInstVars();

	public Text3DShaderMeshVars MeshVars = new Text3DShaderMeshVars();

	public Text3DShaderSceneVars SceneVars = new Text3DShaderSceneVars();

	public Text3DShaderShadowmapVars ShadowmapVars = new Text3DShaderShadowmapVars();

	public Text3DShader()
	{
		Name = "Text3D";
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		AllCode = new ShaderCode[6] { VSForward, VSDeferred, VSShadow, PSForward, PSDeferred, PSShadow };
		VSForward.RequiredVertexLayout = new VertexLayout("PNCTT");
		VSDeferred.RequiredVertexLayout = VSForward.RequiredVertexLayout;
		VSShadow.RequiredVertexLayout = VSForward.RequiredVertexLayout;
		VSForward.InitVars(InstVars, MeshVars, SceneVars, ShadowmapVars);
		VSDeferred.InitVars(InstVars, MeshVars, SceneVars);
		VSShadow.InitVars(InstVars, MeshVars, SceneVars);
		PSForward.InitVars(InstVars, MeshVars, SceneVars, ShadowmapVars);
		PSDeferred.InitVars(InstVars, MeshVars, SceneVars);
		PSShadow.InitVars(InstVars, MeshVars, SceneVars);
		PSForward.InitTextures(DistanceMap, Shadowmap);
		PSDeferred.InitTextures(DistanceMap);
		PSShadow.InitTextures(DistanceMap);
		Forward.Init(new ShaderPass(VSForward, PSForward));
		Deferred.Init(new ShaderPass(VSDeferred, PSDeferred));
		Shadow.Init(new ShaderPass(VSShadow, PSShadow));
		Techniques[Forward.Name] = Forward;
		Techniques[Deferred.Name] = Deferred;
		Techniques[Shadow.Name] = Shadow;
	}

	public override Shader Create()
	{
		return new Text3DShader();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		switch (view.Shading)
		{
		case SceneViewShading.LDR:
		case SceneViewShading.Forward:
			return Forward;
		case SceneViewShading.Deferred:
			return Deferred;
		case SceneViewShading.DepthOnly:
			return Shadow;
		default:
			return null;
		}
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		if (view.Shading == SceneViewShading.LDR || view.Shading == SceneViewShading.Forward)
		{
			Scene scene = view.Item.Scene;
			Shadowmap defaultCSMShadowmap = view.DefaultCSMShadowmap;
			Light defaultDirectionalLight = scene.DefaultDirectionalLight;
			Light defaultAmbientLight = scene.DefaultAmbientLight;
			Vector4 f = defaultAmbientLight.Params.AmbientBasisX;
			SceneVars.LightDir.Set(ref defaultDirectionalLight.Params.Direction);
			SceneVars.LightDirColour.Set(ref defaultDirectionalLight.Params.Colour1);
			SceneVars.LightDirAmbient.Set(ref defaultDirectionalLight.Params.Colour2);
			SceneVars.LightAmbColour1.Set(ref defaultAmbientLight.Params.Colour1);
			SceneVars.LightAmbColour2.Set(ref defaultAmbientLight.Params.Colour2);
			SceneVars.LightAmbColour3.Set(ref defaultAmbientLight.Params.Colour3);
			SceneVars.LightAmbColour4.Set(ref defaultAmbientLight.Params.Colour4);
			SceneVars.LightAmbBasisX.Set(ref f);
			SceneVars.LightAmbBasisY.Set(ref defaultAmbientLight.Params.TangentY);
			SceneVars.LightAmbBasisZ.Set(ref defaultAmbientLight.Params.Direction);
			SceneVars.EnableShadows.Set((defaultCSMShadowmap != null) ? 1u : 0u);
			if (defaultCSMShadowmap != null)
			{
				Shadowmap.ShaderResourceView = defaultCSMShadowmap.DepthTextureSRV;
				Shadowmap.SamplerState = defaultCSMShadowmap.DepthTextureSS;
				defaultCSMShadowmap.UpdateRenderVars(ShadowmapVars);
			}
		}
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		if (DistanceMap.Update(mesh.GetTexture(0)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (mesh.ShaderInputs != null)
		{
			Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
			MeshVars.IsDirty = true;
		}
		else
		{
			Vector4 f = new Vector4(1f, 1f, 1f, 1f);
			Vector4 f2 = new Vector4(0f, 0f, 1f, 1f);
			Vector4 f3 = new Vector4(1f, 0f, 0f, 1f);
			MeshVars.TextColourTint.Set(ref f);
			MeshVars.TextSurfaceParams.Set(ref f2);
			MeshVars.TextSurfaceIrradiance.Set(ref f3);
		}
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return MeshVars.GetDataBag();
	}
}
