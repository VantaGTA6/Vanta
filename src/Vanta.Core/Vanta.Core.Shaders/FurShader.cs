using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class FurShader : Shader
{
	public ShaderCodeVS VSDeferred = CoreShaders.GetCode<ShaderCodeVS>("FurVSD");

	public ShaderCodeVS VSForward = CoreShaders.GetCode<ShaderCodeVS>("FurVSF");

	public ShaderCodeVS VSShadow = CoreShaders.GetCode<ShaderCodeVS>("FurVSS");

	public ShaderCodePS PSDeferred = CoreShaders.GetCode<ShaderCodePS>("FurPSD");

	public ShaderCodePS PSForward = CoreShaders.GetCode<ShaderCodePS>("FurPSF");

	public ShaderCodePS PSShadow = CoreShaders.GetCode<ShaderCodePS>("FurPSS");

	public ShaderTexture AlbedoMap = new ShaderTexture("AlbedoMap");

	public ShaderTexture NormalMap = new ShaderTexture("NormalMap");

	public ShaderTexture ParamsMap = new ShaderTexture("ParamsMap");

	public ShaderTexture NoiseMap = new ShaderTexture("NoiseMap");

	public ShaderTexture TintMap = new ShaderTexture("TintMap");

	public ShaderTexture MaskMap = new ShaderTexture("MaskMap");

	public ShaderTexture HeightMap1 = new ShaderTexture("HeightMap1");

	public ShaderTexture HeightMap2 = new ShaderTexture("HeightMap2");

	public ShaderTexture HeightMap3 = new ShaderTexture("HeightMap3");

	public ShaderTexture HeightMap4 = new ShaderTexture("HeightMap4");

	public ShaderTexture HeightMap5 = new ShaderTexture("HeightMap5");

	public ShaderTexture HeightMap6 = new ShaderTexture("HeightMap6");

	public ShaderTexture HeightMap7 = new ShaderTexture("HeightMap7");

	public ShaderTexture HeightMap8 = new ShaderTexture("HeightMap8");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique Forward = new ShaderTechnique("Forward");

	public ShaderTechnique Shadow = new ShaderTechnique("Shadow");

	public DefaultShaderInstVars InstVars = new DefaultShaderInstVars();

	public DefaultShaderSceneVars SceneVars = new DefaultShaderSceneVars();

	public DefaultShaderShadowmapVars ShadowmapVars = new DefaultShaderShadowmapVars();

	public FurShaderMeshVars MeshVars = new FurShaderMeshVars();

	public FurShader()
	{
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		AllCode = new ShaderCode[6] { VSDeferred, VSForward, VSShadow, PSDeferred, PSForward, PSShadow };
		VSDeferred.RequiredVertexLayout = new VertexLayout("PNCTTTX");
		VSForward.RequiredVertexLayout = VSDeferred.RequiredVertexLayout;
		VSShadow.RequiredVertexLayout = new VertexLayout("PNT");
		VSDeferred.InitVars(InstVars, SceneVars, MeshVars);
		VSForward.InitVars(InstVars, SceneVars, MeshVars, ShadowmapVars);
		VSShadow.InitVars(InstVars, SceneVars, MeshVars);
		PSDeferred.InitVars(InstVars, SceneVars, MeshVars);
		PSForward.InitVars(InstVars, SceneVars, MeshVars, ShadowmapVars);
		PSShadow.InitVars(InstVars, SceneVars, MeshVars);
		PSDeferred.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, TintMap, MaskMap, HeightMap1, HeightMap2, HeightMap3, HeightMap4, HeightMap5, HeightMap6, HeightMap7, HeightMap8, null);
		PSForward.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, TintMap, MaskMap, HeightMap1, HeightMap2, HeightMap3, HeightMap4, HeightMap5, HeightMap6, HeightMap7, HeightMap8, Shadowmap);
		PSShadow.InitTextures(null, null, null, null, null, null, HeightMap1, HeightMap2, HeightMap3, HeightMap4, HeightMap5, HeightMap6, HeightMap7, HeightMap8, null);
		Deferred.Init(new ShaderPass(VSDeferred, PSDeferred));
		Forward.Init(new ShaderPass(VSForward, PSForward));
		Shadow.Init(new ShaderPass(VSShadow, PSShadow));
		Techniques[Deferred.Name] = Deferred;
		Techniques[Forward.Name] = Forward;
		Techniques[Shadow.Name] = Shadow;
	}

	public override Shader Create()
	{
		return new FurShader();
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
		if (AlbedoMap.Update(mesh.GetTexture(0)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NormalMap.Update(mesh.GetTexture(1)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (ParamsMap.Update(mesh.GetTexture(2)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (NoiseMap.Update(mesh.GetTexture(3)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (TintMap.Update(mesh.GetTexture(4)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (MaskMap.Update(mesh.GetTexture(5)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap1.Update(mesh.GetTexture(6)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap2.Update(mesh.GetTexture(7)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap3.Update(mesh.GetTexture(8)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap4.Update(mesh.GetTexture(9)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap5.Update(mesh.GetTexture(10)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap6.Update(mesh.GetTexture(11)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap7.Update(mesh.GetTexture(12)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (HeightMap8.Update(mesh.GetTexture(13)) == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (mesh.ShaderInputs != null)
		{
			System.Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
		}
		else
		{
			MeshVars.MeshTransformMode.Set(0u);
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

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		if (!UpdateInstVars(ref inst))
		{
			return false;
		}
		ShaderTechnique technique = GetTechnique(view, ref inst, out var pass);
		if (technique != null)
		{
			CurrentTechnique = technique;
			if (SetCurrentPass(context, pass) && SetInputLayout(context, inst.Mesh.VertexLayout))
			{
				int num = 8;
				DataBag2 shaderInputs = inst.Mesh.ShaderInputs;
				if (shaderInputs != null)
				{
					num = (int)shaderInputs.GetUInt32(4139151713u);
					if (num < 0)
					{
						num = 8;
					}
					if (num > 128)
					{
						num = 128;
					}
				}
				inst.Mesh.RenderInstanced(context, num);
				return true;
			}
		}
		CurrentTechnique = null;
		return true;
	}
}
