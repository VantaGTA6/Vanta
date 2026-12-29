using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class LightShader : Shader
{
	public ShaderCodeVS VSAmbient = CoreShaders.GetCode<ShaderCodeVS>("LightAmbientVS");

	public ShaderCodePS PSAmbient = CoreShaders.GetCode<ShaderCodePS>("LightAmbientPS");

	public ShaderCodePS PSAmbientMS = CoreShaders.GetCode<ShaderCodePS>("LightAmbientPSMS");

	public ShaderCodeVS VSDirectional = CoreShaders.GetCode<ShaderCodeVS>("LightDirectionalVS");

	public ShaderCodePS PSDirectional = CoreShaders.GetCode<ShaderCodePS>("LightDirectionalPS");

	public ShaderCodePS PSDirectionalMS = CoreShaders.GetCode<ShaderCodePS>("LightDirectionalPSMS");

	public ShaderCodeVS VSSpot = CoreShaders.GetCode<ShaderCodeVS>("LightSpotVS");

	public ShaderCodePS PSSpot = CoreShaders.GetCode<ShaderCodePS>("LightSpotPS");

	public ShaderCodePS PSSpotMS = CoreShaders.GetCode<ShaderCodePS>("LightSpotPSMS");

	public ShaderCodeVS VSPoint = CoreShaders.GetCode<ShaderCodeVS>("LightPointVS");

	public ShaderCodePS PSPoint = CoreShaders.GetCode<ShaderCodePS>("LightPointPS");

	public ShaderCodePS PSPointMS = CoreShaders.GetCode<ShaderCodePS>("LightPointPSMS");

	public ShaderCodeVS VSCapsule = CoreShaders.GetCode<ShaderCodeVS>("LightCapsuleVS");

	public ShaderCodePS PSCapsule = CoreShaders.GetCode<ShaderCodePS>("LightCapsulePS");

	public ShaderCodePS PSCapsuleMS = CoreShaders.GetCode<ShaderCodePS>("LightCapsulePSMS");

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique DeferredMS = new ShaderTechnique("DeferredMS");

	public LightShaderAmbientVars AmbientVars = new LightShaderAmbientVars();

	public LightShaderDirectionalVars DirectionalVars = new LightShaderDirectionalVars();

	public LightShaderCSMShadowmapVars CSMShadowmapVars = new LightShaderCSMShadowmapVars();

	public LightShaderSceneVars SceneVars = new LightShaderSceneVars();

	public LightShaderInstVars InstVars = new LightShaderInstVars();

	public ShaderTexture GBufferDepth = new ShaderTexture("GBufferDepth");

	public ShaderTexture GBufferAlbedo = new ShaderTexture("GBufferAlbedo");

	public ShaderTexture GBufferNormal = new ShaderTexture("GBufferNormal");

	public ShaderTexture GBufferParams = new ShaderTexture("GBufferParams");

	public ShaderTexture GBufferIrradiance = new ShaderTexture("GBufferIrradiance");

	public ShaderTexture SSAOTexture = new ShaderTexture("SSAOTexture");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTexture EnvIrraMap = new ShaderTexture("EnvIrraMap");

	public ShaderTexture EnvSplitMap = new ShaderTexture("EnvSplitMap");

	public ShaderTexture EnvBRDFMap = new ShaderTexture("EnvBRDFMap");

	public LightShader()
	{
		Name = "Light";
		AllCode = new ShaderCode[15]
		{
			VSAmbient, PSAmbient, PSAmbientMS, VSDirectional, PSDirectional, PSDirectionalMS, VSSpot, PSSpot, PSSpotMS, VSPoint,
			PSPoint, PSPointMS, VSCapsule, PSCapsule, PSCapsuleMS
		};
		PSAmbient.InitVars(AmbientVars);
		PSAmbientMS.InitVars(AmbientVars);
		PSDirectional.InitVars(DirectionalVars, CSMShadowmapVars);
		PSDirectionalMS.InitVars(DirectionalVars, CSMShadowmapVars);
		VSSpot.InitVars(SceneVars, InstVars);
		PSSpot.InitVars(SceneVars, InstVars);
		PSSpotMS.InitVars(SceneVars, InstVars);
		VSPoint.InitVars(SceneVars, InstVars);
		PSPoint.InitVars(SceneVars, InstVars);
		PSPointMS.InitVars(SceneVars, InstVars);
		VSCapsule.InitVars(SceneVars, InstVars);
		PSCapsule.InitVars(SceneVars, InstVars);
		PSCapsuleMS.InitVars(SceneVars, InstVars);
		PSAmbient.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, SSAOTexture, EnvIrraMap, EnvSplitMap, EnvBRDFMap);
		PSAmbientMS.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, SSAOTexture, EnvIrraMap, EnvSplitMap, EnvBRDFMap);
		PSDirectional.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, SSAOTexture, Shadowmap);
		PSDirectionalMS.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, SSAOTexture, Shadowmap);
		PSSpot.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, Shadowmap);
		PSSpotMS.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance, Shadowmap);
		PSPoint.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance);
		PSPointMS.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance);
		PSCapsule.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance);
		PSCapsuleMS.InitTextures(GBufferDepth, GBufferAlbedo, GBufferNormal, GBufferParams, GBufferIrradiance);
		Deferred.Init(new ShaderPass(VSAmbient, PSAmbient), new ShaderPass(VSDirectional, PSDirectional), new ShaderPass(VSSpot, PSSpot), new ShaderPass(VSPoint, PSPoint), new ShaderPass(VSCapsule, PSCapsule));
		DeferredMS.Init(new ShaderPass(VSAmbient, PSAmbientMS), new ShaderPass(VSDirectional, PSDirectionalMS), new ShaderPass(VSSpot, PSSpotMS), new ShaderPass(VSPoint, PSPointMS), new ShaderPass(VSCapsule, PSCapsuleMS));
		Techniques[Deferred.Name] = Deferred;
		Techniques[DeferredMS.Name] = DeferredMS;
		VarBuffers[AmbientVars.Name] = AmbientVars;
		VarBuffers[DirectionalVars.Name] = DirectionalVars;
		VarBuffers[CSMShadowmapVars.Name] = CSMShadowmapVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[InstVars.Name] = InstVars;
	}

	public override Shader Create()
	{
		return new LightShader();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		if (inst.Light != null)
		{
			pass = (int)inst.Light.Params.Type;
		}
		int num = 1;
		if (view.DeferredScene != null)
		{
			num = view.DeferredScene.MSAASampleCount;
		}
		switch (view.Shading)
		{
		case SceneViewShading.Deferred:
			if (num <= 1)
			{
				return Deferred;
			}
			return DeferredMS;
		default:
			return null;
		}
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		RenderableLight light = inst.Light;
		if (light == null)
		{
			return false;
		}
		if (Renderer == null)
		{
			return false;
		}
		RenderStates renderStates = Renderer.RenderStates;
		LightType type = light.Params.Type;
		DepthStencilState depthStencilStateRef = ((type > LightType.Directional) ? renderStates.DSDisableWriteRev : renderStates.DSDisableAll);
		context.OutputMerger.SetDepthStencilState(depthStencilStateRef);
		Shadowmap shadowmap = light.SceneView?.Shadowmap;
		bool flag = light.Params.CastShadows && shadowmap != null && Renderer.EnableShadows.GetBool();
		RenderableSceneViewProjection renderableSceneViewProjection = view.GetProjection(inst.Inst.Projection) ?? view.LocalProjection;
		if (renderableSceneViewProjection == null)
		{
			return false;
		}
		switch (light.Params.Type)
		{
		default:
			return false;
		case LightType.Ambient:
		{
			AmbientVars.Colour1.Set(ref light.Params.Colour1);
			AmbientVars.Colour2.Set(ref light.Params.Colour2);
			AmbientVars.Colour3.Set(ref light.Params.Colour3);
			AmbientVars.Colour4.Set(ref light.Params.Colour4);
			Vector4 f2 = light.Params.AmbientBasisX;
			AmbientVars.BasisX.Set(ref f2);
			AmbientVars.BasisY.Set(ref light.Params.TangentY);
			AmbientVars.BasisZ.Set(ref light.Params.Direction);
			break;
		}
		case LightType.Directional:
			DirectionalVars.Direction.Set(ref light.Params.Direction);
			DirectionalVars.Colour.Set(ref light.Params.Colour1);
			DirectionalVars.Ambient.Set(ref light.Params.Colour2);
			DirectionalVars.EnableShadows.Set(flag ? 1u : 0u);
			if (flag && shadowmap is CSMShadowmap)
			{
				shadowmap.UpdateRenderVars(CSMShadowmapVars);
			}
			break;
		case LightType.Spot:
		case LightType.Point:
		case LightType.Capsule:
		{
			Matrix4x4 m = renderableSceneViewProjection.Params.ViewProjMatrix;
			Matrix4x4 m2 = renderableSceneViewProjection.Params.ViewProjInvMatrix;
			Vector3 v = inst.Inst.WorldMatrix.MultiplyW(in light.Params.Position);
			Vector3 v2 = inst.Inst.WorldMatrix.MultiplyRot(in light.Params.Direction);
			Vector3 v3 = inst.Inst.WorldMatrix.MultiplyRot(in light.Params.TangentX);
			if (renderableSceneViewProjection.Level != view.LocalProjection.Level)
			{
				ref Matrix4x4 relMatrix = ref renderableSceneViewProjection.Params.RelMatrix;
				ref Matrix4x4 relInvMatrix = ref renderableSceneViewProjection.Params.RelInvMatrix;
				m = relMatrix * m;
				m2 *= relInvMatrix;
				v = relInvMatrix.MultiplyW(in v);
				v2 = relInvMatrix.MultiplyRot(in v2);
				v3 = relInvMatrix.MultiplyRot(in v3);
			}
			Vector3 f = Vector3.Normalize(Vector3.Cross(v2, v3));
			InstVars.ViewProj.Set(ref m);
			InstVars.ViewProjInv.Set(ref m2);
			InstVars.Position.Set(ref v);
			InstVars.Intensity.Set(light.Params.Intensity);
			InstVars.Colour.Set(ref light.Params.Colour1);
			InstVars.Range.Set(light.Params.Range);
			InstVars.Direction.Set(ref v2);
			InstVars.Power.Set(light.Params.Power);
			InstVars.TangentX.Set(ref v3);
			InstVars.Angle1.Set(light.Params.Angle1);
			InstVars.TangentY.Set(ref f);
			InstVars.Angle2.Set(light.Params.Angle2);
			InstVars.Extent.Set(ref light.Params.Extents);
			InstVars.Type.Set((uint)light.Params.Type);
			InstVars.CullingPlane.Set(ref light.Params.CullPlane);
			flag = flag && light.SceneView.RenderCompleted;
			if (flag && shadowmap is SpotShadowmap spotShadowmap)
			{
				InstVars.ShadowSampleCount.Set(spotShadowmap.SampleCount);
				InstVars.ShadowSampleOffset.Set(spotShadowmap.SampleOffset);
				InstVars.ShadowSampleBias.Set(spotShadowmap.Bias);
				InstVars.ShadowNearClip.Set(light.Params.ShadowNearClip);
			}
			else
			{
				InstVars.ShadowSampleCount.Set(0u);
				InstVars.ShadowSampleOffset.Set(0f);
				InstVars.ShadowSampleBias.Set(0f);
				InstVars.ShadowNearClip.Set(0f);
			}
			break;
		}
		}
		if (flag)
		{
			Shadowmap.ShaderResourceView = shadowmap.DepthTextureSRV;
			Shadowmap.SamplerState = shadowmap.DepthTextureSS;
		}
		else
		{
			Shadowmap.ShaderResourceView = null;
			Shadowmap.SamplerState = null;
		}
		return base.Render(context, view, ref inst);
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		int num = 1;
		DeferredScene deferredScene = view.DeferredScene;
		if (deferredScene != null)
		{
			num = view.DeferredScene.MSAASampleCount;
			GpuMultiTexture gBuffers = deferredScene.GBuffers;
			if (gBuffers != null)
			{
				GBufferDepth.ShaderResourceView = gBuffers.DepthSRV;
				GBufferAlbedo.ShaderResourceView = gBuffers.SRVs[0];
				GBufferNormal.ShaderResourceView = gBuffers.SRVs[1];
				GBufferParams.ShaderResourceView = gBuffers.SRVs[2];
				GBufferIrradiance.ShaderResourceView = gBuffers.SRVs[3];
			}
			SSAOTexture.ShaderResourceView = deferredScene.SSAOBlur.SRV;
			SSAOTexture.SamplerState = deferredScene.SSAOSampler;
			AmbientVars.SSAOOffset.Set(ref deferredScene.SSAOOffset);
			DirectionalVars.SSAOOffset.Set(ref deferredScene.SSAOOffset);
			SceneVars.SSAOOffset.Set(ref deferredScene.SSAOOffset);
		}
		bool u = view.Shadowmap != null;
		EnvironmentMap environmentMap = view.EnvironmentMap;
		bool flag = environmentMap != null && view.Type != SceneViewType.EnviroMap;
		if (flag)
		{
			string component = VantaDiagnostics.EnvironmentComponent;
			var indoor = view.Params.Indoors ? environmentMap.IndoorCube?.SRV : null;
			EnvIrraMap.Update(component == "specular" ? null : indoor ?? environmentMap.IrradianceCube.SRV,
				environmentMap.IrradianceSampler);
			EnvSplitMap.Update(component == "diffuse" ? null : indoor ?? environmentMap.SplitSumCube.SRV,
				environmentMap.SplitSumSampler);
			EnvBRDFMap.Update(environmentMap.BRDFMap.SRV, environmentMap.BRDFSampler);
		}
		AmbientVars.ViewProj.Set(ref view.LocalProjection.Params.ViewProjMatrix);
		AmbientVars.ViewProjInv.Set(ref view.LocalProjection.Params.ViewProjInvMatrix);
		AmbientVars.CameraPos.Set(ref view.LocalProjection.Params.Position);
		AmbientVars.EnableShadows.Set(u ? 1u : 0u);
		AmbientVars.EnableEnvMap.Set(flag ? 1u : 0u);
		AmbientVars.SampleCount.Set(num);
		AmbientVars.SampleMult.Set(1f / (float)num);
		DirectionalVars.ViewProj.Set(ref view.LocalProjection.Params.ViewProjMatrix);
		DirectionalVars.ViewProjInv.Set(ref view.LocalProjection.Params.ViewProjInvMatrix);
		DirectionalVars.CameraPos.Set(ref view.LocalProjection.Params.Position);
		DirectionalVars.EnableShadows.Set(u ? 1u : 0u);
		DirectionalVars.EnableEnvMap.Set(flag ? 1u : 0u);
		DirectionalVars.SampleCount.Set(num);
		DirectionalVars.SampleMult.Set(1f / (float)num);
		SceneVars.ViewProj.Set(ref view.LocalProjection.Params.ViewProjMatrix);
		SceneVars.ViewProjInv.Set(ref view.LocalProjection.Params.ViewProjInvMatrix);
		SceneVars.CameraPos.Set(ref view.LocalProjection.Params.Position);
		SceneVars.EnableShadows.Set(u ? 1u : 0u);
		SceneVars.EnableEnvMap.Set(flag ? 1u : 0u);
		SceneVars.SampleCount.Set(num);
		SceneVars.SampleMult.Set(1f / (float)num);
		return true;
	}
}
