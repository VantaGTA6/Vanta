using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class RefractShader : Shader
{
	public ShaderCodeVS RefractVS = CoreShaders.GetCode<ShaderCodeVS>("RefractVS");

	public ShaderCodePS RefractPS = CoreShaders.GetCode<ShaderCodePS>("RefractPS");

	public ShaderCodeVS RefractVSS = CoreShaders.GetCode<ShaderCodeVS>("RefractVSS");

	public ShaderCodePS RefractPSS = CoreShaders.GetCode<ShaderCodePS>("RefractPSS");

	public ShaderCodeVS RippleGenVS = CoreShaders.GetCode<ShaderCodeVS>("RefractRippleGenVS");

	public ShaderCodePS RippleGenPS = CoreShaders.GetCode<ShaderCodePS>("RefractRippleGenPS");

	public ShaderCodePS RippleNormPS = CoreShaders.GetCode<ShaderCodePS>("RefractRippleNormPS");

	public RefractShaderInstVars InstVars = new RefractShaderInstVars();

	public RefractShaderBoneVars BoneVars = new RefractShaderBoneVars();

	public RefractShaderSceneVars SceneVars = new RefractShaderSceneVars();

	public RefractShaderShadowmapVars ShadowmapVars = new RefractShaderShadowmapVars();

	public RefractShaderRippleGenVars RippleGenVars = new RefractShaderRippleGenVars();

	public ShaderTexture DepthTex = new ShaderTexture("DepthTex");

	public ShaderTexture SceneTex = new ShaderTexture("SceneTex");

	public ShaderTexture EnvIrraMap = new ShaderTexture("EnvIrraMap");

	public ShaderTexture EnvSplitMap = new ShaderTexture("EnvSplitMap");

	public ShaderTexture EnvBRDFMap = new ShaderTexture("EnvBRDFMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTexture ColourMap = new ShaderTexture("ColourMap");

	public ShaderTexture DirectionMap = new ShaderTexture("DirectionMap");

	public ShaderTexture NormalMap = new ShaderTexture("NormalMap");

	public ShaderTexture SurfaceMap = new ShaderTexture("SurfaceMap");

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	public ShaderTechnique ShadowTechnique = new ShaderTechnique("ShadowTechnique");

	public DataBag2 MeshVarsDefault;

	private AtmosphereShader AtmoShader = CoreShaders.Get<AtmosphereShader>();

	private long CurrentFrame = -1L;

	private GpuTexture RippleHeightTexture;

	private GpuTexture RippleNormTexture;

	private int RippleTextureRes = 256;

	private int RippleTextureMips = 5;

	private float RippleAngle;

	private float RippleSpeed;

	private Vector4 RippleTime;

	private double? FrozenRefractionTime;

	private Vector4 RippleDir;

	private Vector4 RippleTexelSize = new Vector4(1f / 256f, 1f / 256f, 0f, 0f);

	private Vector4 RippleAmplitude = new Vector4(25f);

	public RefractShader()
	{
		Name = "RefractShader";
		DrawBackToFront = true;
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[BoneVars.Name] = BoneVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		VarBuffers[RippleGenVars.Name] = RippleGenVars;
		AllCode = new ShaderCode[7] { RefractVS, RefractPS, RefractVSS, RefractPSS, RippleGenVS, RippleGenPS, RippleNormPS };
		RefractVS.RequiredVertexLayout = new VertexLayout("PNCTTX");
		RefractVSS.RequiredVertexLayout = new VertexLayout("PCT");
		RippleGenVS.RequiredVertexLayout = new VertexLayout("P");
		RefractVS.InitVars(InstVars, BoneVars, SceneVars, ShadowmapVars);
		RefractPS.InitVars(InstVars, BoneVars, SceneVars, ShadowmapVars);
		RefractVSS.InitVars(InstVars, BoneVars);
		RippleGenPS.InitVars(RippleGenVars);
		RippleNormPS.InitVars(RippleGenVars);
		RefractVS.InitTextures(null, null, null, null, null, null, ColourMap, DirectionMap);
		RefractPS.InitTextures(DepthTex, SceneTex, EnvIrraMap, EnvSplitMap, EnvBRDFMap, Shadowmap, ColourMap, DirectionMap, NormalMap, SurfaceMap);
		MainTechnique.Init(new ShaderPass(RefractVS, RefractPS));
		ShadowTechnique.Init(new ShaderPass(RefractVSS, RefractPSS));
		Techniques[MainTechnique.Name] = MainTechnique;
		Techniques[ShadowTechnique.Name] = ShadowTechnique;
		MeshVarsDefault = CreateShaderInputs();
		MeshVarsDefault.SetUInt32(75492210u, 0u);
		MeshVarsDefault.SetUInt32(1436067059u, 1u);
		MeshVarsDefault.SetFloat(995489330u, 0.9f);
		MeshVarsDefault.SetFloat4(2592033103u, new Vector4(0.1f, 0.02f, 0.01f, 0f));
		MeshVarsDefault.SetFloat(3432466890u, 0f);
	}

	public override Shader Create()
	{
		return new RefractShader();
	}

	public override void Unload()
	{
		base.Unload();
		DisposeBuffers();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		if (view.Shading == SceneViewShading.DepthOnly)
		{
			return ShadowTechnique;
		}
		return MainTechnique;
	}

	public override void PreRender(DeviceContext context, RenderableSceneView view)
	{
		Renderer renderer = Renderer;
		if (renderer != null && renderer.CurrentFrame != CurrentFrame && view != null)
		{
			Weather weather = view.Item?.Scene?.Weather;
			float num = view.CurrentElapsedTime * 1.7f;
			CurrentFrame = renderer.CurrentFrame;
			if (VantaDiagnostics.RefractionFrozen && RippleNormTexture != null)
				return;
			RippleTime.X += num * 0.031f;
			RippleTime.Y += num * 0.137f;
			RippleTime.Z += num * 0.541f;
			RippleTime.W += num;
			RippleAngle = weather?.WindAngle ?? 1f;
			RippleSpeed = weather?.WindStrength ?? 0.2f;
			RippleDir.X = MathF.Sin(RippleAngle) * RippleSpeed;
			RippleDir.Y = MathF.Cos(RippleAngle) * RippleSpeed;
			RippleDir.Z = RippleSpeed;
			RippleDir.W = RippleAngle;
			AnimateRippleTexture(context);
		}
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		if (view.Shading == SceneViewShading.DepthOnly)
		{
			return true;
		}
		Scene scene = view.Item.Scene;
		Shadowmap defaultCSMShadowmap = view.DefaultCSMShadowmap;
		Light defaultDirectionalLight = scene.DefaultDirectionalLight;
		Light defaultAmbientLight = scene.DefaultAmbientLight;
		DeferredScene deferredScene = view.DeferredScene;
		// Deferred colour/depth are the refraction inputs, regardless of post-processing.
		if (view.PostScene == null && deferredScene == null)
		{
			return false;
		}
		ShaderResourceView shaderResourceView = deferredScene?.RefractionSceneColour;
		ShaderResourceView shaderResourceView2 = deferredScene?.SceneDepth?.SRV;
		DepthTex.ShaderResourceView = shaderResourceView2;
		SceneTex.ShaderResourceView = shaderResourceView;
		SceneTex.SamplerState = Renderer.RenderStates.SSClampLinear;
		Vector4 f = defaultAmbientLight.Params.AmbientBasisX;
		SceneVars.View.Set(ref view.LocalProjection.Params.ViewMatrix);
		SceneVars.ViewProj.Set(ref view.LocalProjection.Params.ViewProjMatrix);
		SceneVars.ViewProjInv.Set(ref view.LocalProjection.Params.ViewProjInvMatrix);
		SceneVars.ProjInv.Set(ref view.LocalProjection.Params.ProjInvMatrix);
		SceneVars.Proj.Set(ref view.LocalProjection.Params.ProjMatrix);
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
		// SV_Position and the sampled scene textures use physical, not logical, coordinates.
		int width = Math.Max(1, deferredScene?.Width ?? view.Params.Width);
		int height = Math.Max(1, deferredScene?.Height ?? view.Params.Height);
		int samples = deferredScene?.MSAASampleCount ?? (view.SampleCount > 0 ? view.SampleCount : Vanta.Core.Rendering.Renderer.MultiSampleCount.GetInt());
		SceneVars.SampleCount.Set((uint)Math.Max(1, samples));
		SceneVars.SceneWidth.Set((uint)width);
		SceneVars.SceneHeight.Set((uint)height);
		SceneVars.SceneWidthInv.Set(1f / width);
		SceneVars.SceneHeightInv.Set(1f / height);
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
		if (Renderer.RenderableCache.GetRenderableShader(AtmoShader)?.Shader is AtmosphereShader atmosphereShader)
		{
			SceneVars.AtmoParams.SetStruct(ref atmosphereShader.CurrentParams);
			SceneVars.AtmoRel.Set(ref atmosphereShader.CurrentViewRel);
		}
		else
		{
			AtmosphereParams s = default;
			Matrix4x4 m = Matrix4x4.Identity;
			SceneVars.AtmoParams.SetStruct(ref s);
			SceneVars.AtmoRel.Set(ref m);
		}
		SceneVars.SceneCameraPos.Set(ref view.LocalProjection.Params.Position);
		double num = 2.0;
		FrozenRefractionTime = VantaDiagnostics.RefractionFrozen ? (FrozenRefractionTime ?? view.CurrentRealTime) : null;
		double animationTime = FrozenRefractionTime ?? view.CurrentRealTime;
		double num2 = animationTime * num;
		float x = (float)((num2 + 0.0) % 2.0);
		float y = (float)((num2 + 1.0) % 2.0);
		Vector2 value = new Vector2(x, y) - Vector2.One;
		Vector2 vector = Vector2.Normalize(Vector2.One - Vector2.Abs(value));
		Vector4 f2 = new Vector4(value.X, value.Y, vector.X, vector.Y);
		SceneVars.AnimTimePhase.Set(ref f2);
		float f3 = (float)(animationTime % 10000.0);
		SceneVars.AnimTime.Set(f3);
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		if (CurrentTechnique == ShadowTechnique)
		{
			return true;
		}
		ShaderTextureStatus shaderTextureStatus = ColourMap.Update(mesh.GetTexture(0));
		ShaderTextureStatus shaderTextureStatus2 = DirectionMap.Update(mesh.GetTexture(1));
		ShaderTextureStatus shaderTextureStatus3 = SurfaceMap.Update(mesh.GetTexture(2));
		NormalMap.Update(RippleNormTexture?.SRV, Renderer.RenderStates.SSWrapLinear);
		ShaderTextureStatus shaderTextureStatus4 = ShaderTextureStatus.Loaded;
		if (mesh.ShaderInputs != null)
		{
			System.Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, InstVars.Data, 0, InstVars.Data.Length);
		}
		else
		{
			System.Buffer.BlockCopy(MeshVarsDefault.Data, 0, InstVars.Data, 0, InstVars.Data.Length);
		}
		InstVars.UseColourMap.Set((shaderTextureStatus == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.UseDirectionMap.Set((shaderTextureStatus2 == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.UseNormalMap.Set((shaderTextureStatus4 == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.UseSurfaceMap.Set((shaderTextureStatus3 == ShaderTextureStatus.Loaded) ? 1u : 0u);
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
		if (DepthTex.ShaderResourceView == null)
		{
			InstVars.RefractMode.Set(0u);
		}
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return InstVars.GetDataBag();
	}

	private void EnsureBuffers()
	{
		if (RippleHeightTexture == null)
		{
			RippleHeightTexture = new GpuTexture(Device, RippleTextureRes, RippleTextureRes, Format.R32_Float);
		}
		if (RippleNormTexture == null)
		{
			RippleNormTexture = new GpuTexture(Device, RippleTextureRes, RippleTextureRes, Format.R16G16_UNorm, 1, 0, depth: false, Format.Unknown, msonly: false, RippleTextureMips, genmips: true);
		}
	}

	private void DisposeBuffers()
	{
		if (RippleHeightTexture != null)
		{
			RippleHeightTexture.Dispose();
			RippleHeightTexture = null;
		}
		if (RippleNormTexture != null)
		{
			RippleNormTexture.Dispose();
			RippleNormTexture = null;
		}
	}

	private void AnimateRippleTexture(DeviceContext context)
	{
		EnsureBuffers();
		Renderer renderer = Renderer;
		if (renderer != null)
		{
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			if (fullscreenQuad != null && RippleHeightTexture != null && RippleNormTexture != null)
			{
				Viewport viewport = new Viewport(0f, 0f, RippleTextureRes, RippleTextureRes, 0f, 1f);
				RippleHeightTexture.SetRenderTarget(context);
				context.Rasterizer.SetViewport(viewport);
				RippleGenVars.AnimCoord.Set(ref RippleTime);
				RippleGenVars.AnimDir.Set(ref RippleDir);
				RippleGenVars.TexelSize.Set(ref RippleTexelSize);
				RippleGenVars.Amplitude.Set(ref RippleAmplitude);
				RippleGenVars.Update(context);
				renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
				context.VertexShader.Set(RippleGenVS.Shader);
				context.PixelShader.Set(RippleGenPS.Shader);
				context.PixelShader.SetConstantBuffer(0, RippleGenVars.Buffer);
				context.InputAssembler.InputLayout = RippleGenVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
				RippleNormTexture.SetRenderTarget(context);
				context.Rasterizer.SetViewport(viewport);
				renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
				context.VertexShader.Set(RippleGenVS.Shader);
				context.PixelShader.Set(RippleNormPS.Shader);
				context.PixelShader.SetShaderResource(0, RippleHeightTexture.SRV);
				context.PixelShader.SetSampler(0, renderer.RenderStates.SSWrapPoint);
				context.PixelShader.SetConstantBuffer(0, RippleGenVars.Buffer);
				context.InputAssembler.InputLayout = RippleGenVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
				context.OutputMerger.SetRenderTargets((DepthStencilView)null, (RenderTargetView)null);
				context.VertexShader.Set(null);
				context.PixelShader.Set(null);
				context.InputAssembler.InputLayout = null;
				context.GenerateMips(RippleNormTexture.SRV);
			}
		}
	}
}
