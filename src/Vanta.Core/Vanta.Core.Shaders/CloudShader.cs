using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class CloudShader : Shader
{
	public ShaderCodeVS CloudVS = CoreShaders.GetCode<ShaderCodeVS>("CloudVS");

	public ShaderCodePS CloudPS = CoreShaders.GetCode<ShaderCodePS>("CloudPS");

	public ShaderCodeVS CloudWBVS = CoreShaders.GetCode<ShaderCodeVS>("CloudWBVS");

	public ShaderCodePS CloudWBPS = CoreShaders.GetCode<ShaderCodePS>("CloudWBPS");

	public CloudShaderInstVars InstVars = new CloudShaderInstVars();

	public CloudShaderBoneVars BoneVars = new CloudShaderBoneVars();

	public CloudShaderSceneVars SceneVars = new CloudShaderSceneVars();

	public CloudShaderShadowmapVars ShadowmapVars = new CloudShaderShadowmapVars();

	public ShaderTexture GBufferDepth = new ShaderTexture("GBufferDepth");

	public ShaderTexture EnvIrraMap = new ShaderTexture("EnvIrraMap");

	public ShaderTexture EnvSplitMap = new ShaderTexture("EnvSplitMap");

	public ShaderTexture EnvBRDFMap = new ShaderTexture("EnvBRDFMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTexture DiffuseMap = new ShaderTexture("DiffuseMap");

	public ShaderTexture NormalMap = new ShaderTexture("NormalMap");

	public ShaderTexture AlphaMap = new ShaderTexture("AlphaMap");

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	public BlendState BSMain;

	public CloudShader()
	{
		Name = "CloudShader";
		DrawBackToFront = true;
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[BoneVars.Name] = BoneVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		AllCode = new ShaderCode[4] { CloudVS, CloudPS, CloudWBVS, CloudWBPS };
		CloudVS.RequiredVertexLayout = new VertexLayout("PNCTX");
		CloudWBVS.RequiredVertexLayout = new VertexLayout("P");
		CloudVS.InitVars(InstVars, BoneVars, SceneVars, ShadowmapVars);
		CloudPS.InitVars(InstVars, BoneVars, SceneVars, ShadowmapVars);
		CloudPS.InitTextures(GBufferDepth, GBufferDepth, EnvIrraMap, EnvSplitMap, EnvBRDFMap, Shadowmap, DiffuseMap, NormalMap, AlphaMap);
		MainTechnique.Init(new ShaderPass(CloudVS, CloudPS));
		Techniques[MainTechnique.Name] = MainTechnique;
	}

	public override Shader Create()
	{
		return new CloudShader();
	}

	public override void Load(Device d)
	{
		base.Load(d);
		BlendStateDescription description = new BlendStateDescription
		{
			AlphaToCoverageEnable = false,
			IndependentBlendEnable = false
		};
		description.RenderTarget[0].AlphaBlendOperation = BlendOperation.Add;
		description.RenderTarget[0].BlendOperation = BlendOperation.Add;
		description.RenderTarget[0].DestinationAlphaBlend = BlendOption.One;
		description.RenderTarget[0].DestinationBlend = BlendOption.InverseSourceAlpha;
		description.RenderTarget[0].IsBlendEnabled = true;
		description.RenderTarget[0].RenderTargetWriteMask = ColorWriteMaskFlags.All;
		description.RenderTarget[0].SourceAlphaBlend = BlendOption.One;
		description.RenderTarget[0].SourceBlend = BlendOption.One;
		description.RenderTarget[1] = description.RenderTarget[0];
		description.RenderTarget[2] = description.RenderTarget[0];
		description.RenderTarget[3] = description.RenderTarget[0];
		BSMain = new BlendState(d, description);
	}

	public override void Unload()
	{
		base.Unload();
		if (BSMain != null)
		{
			BSMain.Dispose();
			BSMain = null;
		}
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		return MainTechnique;
	}

	public override bool BeginBucket(DeviceContext context, RenderableSceneView view)
	{
		base.BeginBucket(context, view);
		PostScene postScene = view.PostScene;
		if (postScene == null)
		{
			return false;
		}
		postScene.SetSecondary(context);
		postScene.ClearSecondary(context);
		context.OutputMerger.SetBlendState(BSMain);
		return true;
	}

	public override bool EndBucket(DeviceContext context, RenderableSceneView view)
	{
		base.EndBucket(context, view);
		PostScene postScene = view.PostScene;
		if (postScene == null)
		{
			return false;
		}
		postScene.SetPrimary(context);
		postScene.ClearPrimary(context);
		ShaderResourceView sceneColour = postScene.GetSceneColour(view);
		if (sceneColour == null)
		{
			return false;
		}
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		Renderer.SetShaderState(context, in ShaderState.SolidNoDepth, force: true);
		context.VertexShader.Set(CloudWBVS.Shader);
		context.PixelShader.Set(CloudWBPS.Shader);
		context.PixelShader.SetShaderResource(0, sceneColour);
		context.PixelShader.SetShaderResource(1, postScene.Secondary1.SRV);
		context.PixelShader.SetShaderResource(2, postScene.Secondary2.SRV);
		context.InputAssembler.InputLayout = CloudWBVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.PixelShader.SetShaderResource(2, null);
		context.InputAssembler.InputLayout = null;
		return postScene.RenderPrimaryToSceneColour(context, view);
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		return base.Render(context, view, ref inst);
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		Scene scene = view.Item.Scene;
		Shadowmap defaultCSMShadowmap = view.DefaultCSMShadowmap;
		Light defaultDirectionalLight = scene.DefaultDirectionalLight;
		Light defaultAmbientLight = scene.DefaultAmbientLight;
		PostScene postScene = view.PostScene;
		if (postScene == null)
		{
			return false;
		}
		ShaderResourceView sceneColour = postScene.GetSceneColour(view);
		ShaderResourceView sceneDepth = postScene.GetSceneDepth(view);
		int sceneDepthSampleCount = postScene.GetSceneDepthSampleCount(view);
		if (sceneColour == null)
		{
			return false;
		}
		Vector4 f = defaultAmbientLight.Params.AmbientBasisX;
		SceneVars.ViewProjInv.Set(ref view.LocalProjection.Params.ViewProjInvMatrix);
		SceneVars.ProjInv.Set(ref view.LocalProjection.Params.ProjInvMatrix);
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
		SceneVars.SampleCount.Set((uint)sceneDepthSampleCount);
		SceneVars.EnableShadows.Set((defaultCSMShadowmap != null) ? 1u : 0u);
		if (defaultCSMShadowmap != null)
		{
			Shadowmap.ShaderResourceView = defaultCSMShadowmap.DepthTextureSRV;
			Shadowmap.SamplerState = defaultCSMShadowmap.DepthTextureSS;
			defaultCSMShadowmap.UpdateRenderVars(ShadowmapVars);
		}
		EnvironmentMap environmentMap = view.EnvironmentMap;
		bool flag = environmentMap != null && view.Type != SceneViewType.EnviroMap;
		if (flag)
		{
			EnvIrraMap.ShaderResourceView = environmentMap.IrradianceCube.SRV;
			EnvIrraMap.SamplerState = environmentMap.IrradianceSampler;
			EnvSplitMap.ShaderResourceView = environmentMap.SplitSumCube.SRV;
			EnvSplitMap.SamplerState = environmentMap.SplitSumSampler;
			EnvBRDFMap.ShaderResourceView = environmentMap.BRDFMap.SRV;
			EnvBRDFMap.SamplerState = environmentMap.BRDFSampler;
		}
		SceneVars.EnableEnvMap.Set(flag ? 1u : 0u);
		GBufferDepth.ShaderResourceView = sceneDepth;
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		ShaderTextureStatus shaderTextureStatus = DiffuseMap.Update(mesh.GetTexture(0));
		ShaderTextureStatus shaderTextureStatus2 = NormalMap.Update(mesh.GetTexture(1));
		ShaderTextureStatus shaderTextureStatus3 = AlphaMap.Update(mesh.GetTexture(2));
		if (shaderTextureStatus == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (shaderTextureStatus2 == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (shaderTextureStatus3 == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		if (mesh.ShaderInputs != null)
		{
			System.Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, InstVars.Data, 0, InstVars.Data.Length);
		}
		else
		{
			Array.Clear(InstVars.Data, 0, InstVars.Data.Length);
		}
		InstVars.UseDiffuseMap.Set((shaderTextureStatus == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.UseNormalMap.Set((shaderTextureStatus2 == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.RescaleNormals.Set(mesh.RescaleNormals ? 1u : 0u);
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		RenderableSkeleton skeleton = inst.GetSkeleton();
		BoneVars.Buffer = skeleton?.Buffer;
		InstVars.UseSkeleton.Set((BoneVars.Buffer != null) ? 1u : 0u);
		InstVars.UseBone.Set((uint)inst.Mesh.BoneIndex);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return InstVars.GetDataBag();
	}
}
