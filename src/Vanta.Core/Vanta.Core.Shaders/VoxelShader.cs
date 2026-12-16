using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class VoxelShader : Shader
{
	public class VoxelInstVars : ShaderVarBuffer
	{
		public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

		public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

		public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

		public ShaderVar Proj = new ShaderVar(ShaderVarType.Float4x4, "Proj");

		public ShaderVar RelInv = new ShaderVar(ShaderVarType.Float4x4, "RelInv");

		public ShaderVar EdgeFactorsP = new ShaderVar(ShaderVarType.Float3, "EdgeFactorsP");

		public ShaderVar LodBlendFactor = new ShaderVar(ShaderVarType.Float, "LodBlendFactor");

		public ShaderVar EdgeFactorsN = new ShaderVar(ShaderVarType.Float3, "EdgeFactorsN");

		public ShaderVar DepthScale = new ShaderVar(ShaderVarType.Float, "DepthScale");

		public VoxelInstVars()
		{
			Name = "VoxelInstVars";
			Init(true, WorldViewProj, WorldView, World, Proj, RelInv, EdgeFactorsP, LodBlendFactor, EdgeFactorsN, DepthScale);
		}
	}

	public class VoxelSceneVars : ShaderVarBuffer
	{
		public ShaderVar LightDir = new ShaderVar(ShaderVarType.Float4, "LightDir");

		public ShaderVar LightDirColour = new ShaderVar(ShaderVarType.Float4, "LightDirColour");

		public ShaderVar LightDirAmbient = new ShaderVar(ShaderVarType.Float4, "LightDirAmbient");

		public ShaderVar LightAmbColour1 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour1");

		public ShaderVar LightAmbColour2 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour2");

		public ShaderVar LightAmbColour3 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour3");

		public ShaderVar LightAmbColour4 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour4");

		public ShaderVar LightAmbBasisX = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisX");

		public ShaderVar LightAmbBasisY = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisY");

		public ShaderVar LightAmbBasisZ = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisZ");

		public ShaderVar EnableShadows = new ShaderVar(ShaderVarType.UInt, "EnableShadows");

		public ShaderVar RenderMode = new ShaderVar(ShaderVarType.UInt, "RenderMode");

		public ShaderVar RenderModeIndex = new ShaderVar(ShaderVarType.UInt, "RenderModeIndex");

		public ShaderVar RenderTexCoord = new ShaderVar(ShaderVarType.UInt, "RenderTexCoord");

		public VoxelSceneVars()
		{
			Name = "VoxelSceneVars";
			Init(true, LightDir, LightDirColour, LightDirAmbient, LightAmbColour1, LightAmbColour2, LightAmbColour3, LightAmbColour4, LightAmbBasisX, LightAmbBasisY, LightAmbBasisZ, EnableShadows, RenderMode, RenderModeIndex, RenderTexCoord);
		}
	}

	public class VoxelShadowmapVars : CSMShaderShadowmapVars
	{
	}

	private ShaderCodeVS VoxelVSD = CoreShaders.GetCode<ShaderCodeVS>("VoxelVSD");

	private ShaderCodeVS VoxelVSF = CoreShaders.GetCode<ShaderCodeVS>("VoxelVSF");

	private ShaderCodeVS VoxelVSS = CoreShaders.GetCode<ShaderCodeVS>("VoxelVSS");

	private ShaderCodePS VoxelPSD = CoreShaders.GetCode<ShaderCodePS>("VoxelPSD");

	private ShaderCodePS VoxelPSF = CoreShaders.GetCode<ShaderCodePS>("VoxelPSF");

	private ShaderCodePS VoxelPSS = CoreShaders.GetCode<ShaderCodePS>("VoxelPSS");

	public ShaderTechnique VoxelForward = new ShaderTechnique("VoxelForward");

	public ShaderTechnique VoxelDeferred = new ShaderTechnique("VoxelDeferred");

	public ShaderTechnique VoxelShadow = new ShaderTechnique("VoxelShadow");

	public VoxelInstVars InstVars = new VoxelInstVars();

	public VoxelSceneVars SceneVars = new VoxelSceneVars();

	public VoxelShadowmapVars ShadowmapVars = new VoxelShadowmapVars();

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public VoxelShader()
	{
		Name = "Voxel";
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		AllCode = new ShaderCode[6] { VoxelVSD, VoxelVSF, VoxelVSS, VoxelPSD, VoxelPSF, VoxelPSS };
		VoxelVSD.RequiredVertexLayout = new VertexLayout("PPNNCCX");
		VoxelVSF.RequiredVertexLayout = new VertexLayout("PPNNCCX");
		VoxelVSS.RequiredVertexLayout = new VertexLayout("PPNNCCX");
		VoxelVSD.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelVSF.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelVSS.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelPSD.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelPSF.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelPSS.InitVars(InstVars, SceneVars, ShadowmapVars);
		VoxelPSF.InitTextures(Shadowmap);
		VoxelForward.Init(new ShaderPass(VoxelVSF, VoxelPSF));
		VoxelDeferred.Init(new ShaderPass(VoxelVSD, VoxelPSD));
		VoxelShadow.Init(new ShaderPass(VoxelVSS, VoxelPSS));
		Techniques[VoxelForward.Name] = VoxelForward;
		Techniques[VoxelDeferred.Name] = VoxelDeferred;
		Techniques[VoxelShadow.Name] = VoxelShadow;
	}

	public override Shader Create()
	{
		return new VoxelShader();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		switch (view.Shading)
		{
		case SceneViewShading.LDR:
		case SceneViewShading.Forward:
			return VoxelForward;
		case SceneViewShading.Deferred:
			return VoxelDeferred;
		case SceneViewShading.DepthOnly:
			return VoxelShadow;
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
		Level level = projection.Level;
		if (level == null)
		{
			return false;
		}
		float metersPerUnit = level.MetersPerUnit;
		InstVars.Proj.Set(ref projection.Params.ProjMatrix);
		InstVars.DepthScale.Set(metersPerUnit);
		return base.Render(context, view, ref inst);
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
		SceneVars.RenderMode.Set(0u);
		SceneVars.RenderModeIndex.Set(0u);
		SceneVars.RenderTexCoord.Set(0u);
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		InstVars.RelInv.Set(ref inst.Inst.RelInvMatrix);
		Vector3 f = Vector3.Zero;
		Vector3 f2 = Vector3.Zero;
		VoxelWorldChunk voxelWorldChunk = (inst.Mesh?.Mesh as VoxelMesh)?.Chunk;
		if (voxelWorldChunk != null)
		{
			f = voxelWorldChunk.EdgeFactorsPRender;
			f2 = voxelWorldChunk.EdgeFactorsNRender;
		}
		InstVars.EdgeFactorsP.Set(ref f);
		InstVars.EdgeFactorsN.Set(ref f2);
		InstVars.LodBlendFactor.Set(0f);
		return true;
	}
}
