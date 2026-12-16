using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;

namespace Vanta.Core.Shaders;

public class BlendShader : Shader
{
	public ShaderCodeVS VSForward = CoreShaders.GetCode<ShaderCodeVS>("BlendVSF");

	public ShaderCodeVS VSDeferred = CoreShaders.GetCode<ShaderCodeVS>("BlendVSD");

	public ShaderCodeVS VSShadow = CoreShaders.GetCode<ShaderCodeVS>("BlendVSS");

	public ShaderCodePS PSForward = CoreShaders.GetCode<ShaderCodePS>("BlendPSF");

	public ShaderCodePS PSDeferred = CoreShaders.GetCode<ShaderCodePS>("BlendPSD");

	public ShaderCodePS PSShadow = CoreShaders.GetCode<ShaderCodePS>("BlendPSS");

	public ShaderTexture AlbedoMap0 = new ShaderTexture("AlbedoMap0");

	public ShaderTexture AlbedoMap1 = new ShaderTexture("AlbedoMap1");

	public ShaderTexture AlbedoMap2 = new ShaderTexture("AlbedoMap2");

	public ShaderTexture AlbedoMap3 = new ShaderTexture("AlbedoMap3");

	public ShaderTexture NormalMap0 = new ShaderTexture("NormalMap0");

	public ShaderTexture NormalMap1 = new ShaderTexture("NormalMap1");

	public ShaderTexture NormalMap2 = new ShaderTexture("NormalMap2");

	public ShaderTexture NormalMap3 = new ShaderTexture("NormalMap3");

	public ShaderTexture ParamsMap0 = new ShaderTexture("ParamsMap0");

	public ShaderTexture ParamsMap1 = new ShaderTexture("ParamsMap1");

	public ShaderTexture ParamsMap2 = new ShaderTexture("ParamsMap2");

	public ShaderTexture ParamsMap3 = new ShaderTexture("ParamsMap3");

	public ShaderTexture MasksMap = new ShaderTexture("MasksMap");

	public ShaderTexture LodColourMap = new ShaderTexture("LodColourMap");

	public ShaderTexture LodNormalMap = new ShaderTexture("LodNormalMap");

	public ShaderTexture HeightMap = new ShaderTexture("HeightMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTechnique Forward = new ShaderTechnique("Forward");

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique Shadow = new ShaderTechnique("Shadow");

	public DefaultShaderInstVars InstVars = new DefaultShaderInstVars();

	public DefaultShaderSceneVars SceneVars = new DefaultShaderSceneVars();

	public DefaultShaderShadowmapVars ShadowmapVars = new DefaultShaderShadowmapVars();

	public BlendShaderMeshVars MeshVars = new BlendShaderMeshVars();

	public BlendShader()
	{
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		AllCode = new ShaderCode[6] { VSForward, VSDeferred, VSShadow, PSForward, PSDeferred, PSShadow };
		VSForward.RequiredVertexLayout = new VertexLayout("PNCCTTTTTTXX");
		VSDeferred.RequiredVertexLayout = VSForward.RequiredVertexLayout;
		VSShadow.RequiredVertexLayout = new VertexLayout("PT");
		VSForward.InitVars(InstVars, SceneVars, MeshVars, ShadowmapVars);
		VSDeferred.InitVars(InstVars, SceneVars, MeshVars);
		VSShadow.InitVars(InstVars, SceneVars, MeshVars);
		PSForward.InitVars(InstVars, SceneVars, MeshVars, ShadowmapVars);
		PSDeferred.InitVars(InstVars, SceneVars, MeshVars);
		PSShadow.InitVars(InstVars, SceneVars, MeshVars);
		VSForward.InitTextures(null, null, null, null, null, null, null, null, null, null, null, null, null, LodColourMap);
		VSDeferred.InitTextures(null, null, null, null, null, null, null, null, null, null, null, null, null, LodColourMap);
		PSForward.InitTextures(AlbedoMap0, AlbedoMap1, AlbedoMap2, AlbedoMap3, NormalMap0, NormalMap1, NormalMap2, NormalMap3, ParamsMap0, ParamsMap1, ParamsMap2, ParamsMap3, MasksMap, LodColourMap, LodNormalMap, Shadowmap);
		PSDeferred.InitTextures(AlbedoMap0, AlbedoMap1, AlbedoMap2, AlbedoMap3, NormalMap0, NormalMap1, NormalMap2, NormalMap3, ParamsMap0, ParamsMap1, ParamsMap2, ParamsMap3, MasksMap, LodColourMap, LodNormalMap, HeightMap);
		Forward.Init(new ShaderPass(VSForward, PSForward));
		Deferred.Init(new ShaderPass(VSDeferred, PSDeferred));
		Shadow.Init(new ShaderPass(VSShadow, PSShadow));
		Techniques[Forward.Name] = Forward;
		Techniques[Deferred.Name] = Deferred;
		Techniques[Shadow.Name] = Shadow;
	}

	public override Shader Create()
	{
		return new BlendShader();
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
		Scene scene = view.Item.Scene;
		Weather weather = scene.Weather;
		if (weather != null)
		{
			SceneVars.WindTime.Set(weather.WindTime);
			SceneVars.WindAnimX.Set(weather.WindAnimX);
			SceneVars.WindAnimY.Set(weather.WindAnimY);
			SceneVars.WindAngle.Set(weather.WindAngle);
			SceneVars.WindStrength.Set(weather.WindStrength);
			SceneVars.WindEnabled.Set(weather.WindEnabled ? 1u : 0u);
		}
		if (view.Shading == SceneViewShading.LDR || view.Shading == SceneViewShading.Forward)
		{
			Light defaultDirectionalLight = scene.DefaultDirectionalLight;
			Light defaultAmbientLight = scene.DefaultAmbientLight;
			Vector4 f = defaultAmbientLight.Params.AmbientBasisX;
			Shadowmap defaultCSMShadowmap = view.DefaultCSMShadowmap;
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
		SceneVars.RenderMode.Set(0u);
		SceneVars.RenderModeIndex.Set(0u);
		SceneVars.RenderTexCoord.Set(0u);
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		if (AlbedoMap0.Update(mesh.GetTexture(0)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (AlbedoMap1.Update(mesh.GetTexture(1)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (AlbedoMap2.Update(mesh.GetTexture(2)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (AlbedoMap3.Update(mesh.GetTexture(3)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NormalMap0.Update(mesh.GetTexture(4)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NormalMap1.Update(mesh.GetTexture(5)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NormalMap2.Update(mesh.GetTexture(6)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NormalMap3.Update(mesh.GetTexture(7)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (ParamsMap0.Update(mesh.GetTexture(8)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (ParamsMap1.Update(mesh.GetTexture(9)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (ParamsMap2.Update(mesh.GetTexture(10)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (ParamsMap3.Update(mesh.GetTexture(11)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (MasksMap.Update(mesh.GetTexture(12)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (LodColourMap.Update(mesh.GetTexture(13)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (LodNormalMap.Update(mesh.GetTexture(14)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap.Update(mesh.GetTexture(15)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (mesh.ShaderInputs != null)
		{
			Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
		}
		else
		{
			Vector4 f = Vector4.Zero;
			Vector4 f2 = Vector4.One;
			Vector4 f3 = new Vector4(1f, 1f, 0f, 0f);
			MeshVars.BlendMode.Set(0u);
			MeshVars.DecalMode.Set(0u);
			MeshVars.BumpScales.Set(ref f2);
			MeshVars.UVScaleOffset.Set(ref f3);
			MeshVars.UVIndices.Set(ref f);
			MeshVars.UVLookupIndex.Set(ref f2);
			MeshVars.LODColourLevels.Set(ref f);
			MeshVars.LODColourBlends.Set(ref f);
			MeshVars.HBBScales.Set(ref f2);
			MeshVars.HBBOffsets.Set(ref f);
		}
		MeshVars.RescaleNormals.Set(mesh.RescaleNormals ? 1u : 0u);
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		Matrix3x4 m = Matrix3x4.Identity;
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		InstVars.RelInv.Set(ref inst.Inst.RelInvMatrix);
		InstVars.UseInstanceBuffer.Set(0u);
		InstVars.UseSkeleton.Set(0u);
		InstVars.UseBone.Set(0u);
		InstVars.UVWTransform.Set(ref m);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return MeshVars.GetDataBag();
	}
}
