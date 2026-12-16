using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class BillboardShader : Shader
{
	public ShaderCodeVS BillboardVSD = CoreShaders.GetCode<ShaderCodeVS>("BillboardVSD");

	public ShaderCodeVS BillboardVSF = CoreShaders.GetCode<ShaderCodeVS>("BillboardVSF");

	public ShaderCodeVS BillboardVSS = CoreShaders.GetCode<ShaderCodeVS>("BillboardVSS");

	public ShaderCodePS BillboardPSD = CoreShaders.GetCode<ShaderCodePS>("BillboardPSD");

	public ShaderCodePS BillboardPSF = CoreShaders.GetCode<ShaderCodePS>("BillboardPSF");

	public ShaderCodePS BillboardPSS = CoreShaders.GetCode<ShaderCodePS>("BillboardPSS");

	public ShaderTexture AlbedoMap = new ShaderTexture("AlbedoMap");

	public ShaderTexture NormalMap = new ShaderTexture("NormalMap");

	public ShaderTexture ParamsMap = new ShaderTexture("ParamsMap");

	public ShaderTexture NoiseMap = new ShaderTexture("NoiseMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTexture AlbedoArray = new ShaderTexture("AlbedoArray");

	public ShaderTexture NormalArray = new ShaderTexture("NormalArray");

	public ShaderTexture Params1Array = new ShaderTexture("Params1Array");

	public ShaderTexture Params2Array = new ShaderTexture("Params2Array");

	public ShaderTexture Instances1 = new ShaderTexture("Instances1");

	public ShaderTexture Instances2 = new ShaderTexture("Instances2");

	public ShaderTexture Instances3 = new ShaderTexture("Instances3");

	public BillboardShaderInstVars InstVars = new BillboardShaderInstVars();

	public BillboardShaderMeshVars MeshVars = new BillboardShaderMeshVars();

	public BillboardShaderSceneVars SceneVars = new BillboardShaderSceneVars();

	public DefaultShaderShadowmapVars ShadowVars = new DefaultShaderShadowmapVars();

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique Forward = new ShaderTechnique("Forward");

	public ShaderTechnique Shadow = new ShaderTechnique("Shadow");

	public BillboardShader()
	{
		Name = "BillboardShader";
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowVars.Name] = ShadowVars;
		AllCode = new ShaderCode[6] { BillboardVSD, BillboardVSF, BillboardVSS, BillboardPSD, BillboardPSF, BillboardPSS };
		BillboardVSD.RequiredVertexLayout = new VertexLayout("PCT");
		BillboardVSF.RequiredVertexLayout = new VertexLayout("PCT");
		BillboardVSS.RequiredVertexLayout = new VertexLayout("PCT");
		BillboardVSD.InitVars(InstVars, MeshVars, SceneVars);
		BillboardVSF.InitVars(InstVars, MeshVars, SceneVars, ShadowVars);
		BillboardVSS.InitVars(InstVars, MeshVars, SceneVars);
		BillboardPSD.InitVars(InstVars, MeshVars, SceneVars);
		BillboardPSF.InitVars(InstVars, MeshVars, SceneVars, ShadowVars);
		BillboardPSS.InitVars(InstVars, MeshVars, SceneVars);
		BillboardVSD.InitTextures(Instances1, Instances2, Instances3);
		BillboardVSF.InitTextures(Instances1, Instances2, Instances3);
		BillboardVSS.InitTextures(Instances1, Instances2, Instances3);
		BillboardPSD.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, null, AlbedoArray, NormalArray, Params1Array, Params2Array);
		BillboardPSF.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, Shadowmap, AlbedoArray, NormalArray, Params1Array, Params2Array);
		BillboardPSS.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, null, AlbedoArray, NormalArray, Params1Array, Params2Array);
		Deferred.Init(new ShaderPass(BillboardVSD, BillboardPSD));
		Forward.Init(new ShaderPass(BillboardVSF, BillboardPSF));
		Shadow.Init(new ShaderPass(BillboardVSS, BillboardPSS));
		Techniques[Deferred.Name] = Deferred;
		Techniques[Forward.Name] = Forward;
		Techniques[Shadow.Name] = Shadow;
	}

	public override Shader Create()
	{
		return new BillboardShader();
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

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		RenderableSceneViewProjection projection = view.GetProjection(inst.Inst.Projection);
		if (projection == null)
		{
			return false;
		}
		InstVars.ViewProj.Set(ref projection.Params.ViewProjMatrix);
		InstVars.ViewInv.Set(ref projection.Params.ViewInvMatrix);
		return base.Render(context, view, ref inst);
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
				defaultCSMShadowmap.UpdateRenderVars(ShadowVars);
			}
		}
		SceneVars.RenderMode.Set(0u);
		SceneVars.RenderModeIndex.Set(0u);
		SceneVars.RenderTexCoord.Set(0u);
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		_ = mesh.ShaderInputs;
		uint num = 0u;
		if (mesh.TextureCount > 0)
		{
			RenderableTexture texture = mesh.GetTexture(0);
			RenderableTexture texture2 = mesh.GetTexture(1);
			RenderableTexture texture3 = mesh.GetTexture(2);
			RenderableTexture texture4 = mesh.GetTexture(3);
			if (texture?.Item?.Depth > 1)
			{
				switch (AlbedoArray.Update(texture))
				{
				case ShaderTextureStatus.Loaded:
					num += 16;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			else
			{
				switch (AlbedoMap.Update(texture))
				{
				case ShaderTextureStatus.Loaded:
					num++;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			if (texture2?.Item?.Depth > 1)
			{
				switch (NormalArray.Update(texture2))
				{
				case ShaderTextureStatus.Loaded:
					num += 32;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			else
			{
				switch (NormalMap.Update(texture2))
				{
				case ShaderTextureStatus.Loaded:
					num += 2;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			if (texture3?.Item?.Depth > 1)
			{
				switch (Params1Array.Update(texture3))
				{
				case ShaderTextureStatus.Loaded:
					num += 64;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			else
			{
				switch (ParamsMap.Update(texture3))
				{
				case ShaderTextureStatus.Loaded:
					num += 4;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			if (texture4?.Item?.Depth > 1)
			{
				switch (Params2Array.Update(texture4))
				{
				case ShaderTextureStatus.Loaded:
					num += 128;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			else
			{
				switch (NoiseMap.Update(texture4))
				{
				case ShaderTextureStatus.Loaded:
					num += 8;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
		}
		if (mesh.ShaderInputs != null)
		{
			System.Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
		}
		MeshVars.TextureStatus.Set(num);
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		RenderableBatch instanceBuffer = inst.GetInstanceBuffer();
		ShaderResourceView shaderResourceView = instanceBuffer?.Buffer?.SRV;
		if (shaderResourceView == null)
		{
			return true;
		}
		EntityBatch batch = instanceBuffer.Batch;
		if (batch == null)
		{
			return true;
		}
		switch (instanceBuffer.StructLayout)
		{
		case 1:
			Instances1.Update(shaderResourceView);
			break;
		case 2:
			Instances2.Update(shaderResourceView);
			break;
		case 3:
			Instances3.Update(shaderResourceView);
			break;
		default:
			return true;
		}
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.InstanceBatchMin.Set(ref batch.InstanceBatchMin);
		InstVars.InstanceBatchSize.Set(ref batch.InstanceBatchSize);
		InstVars.InstanceScaleParams.Set(ref batch.InstanceScaleParams);
		InstVars.InstanceMode.Set((uint)instanceBuffer.StructLayout);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return MeshVars.GetDataBag();
	}
}
