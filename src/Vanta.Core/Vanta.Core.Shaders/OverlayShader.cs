using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D;

namespace Vanta.Core.Shaders;

public class OverlayShader : Shader
{
	public ShaderCodeVS OverlayVS = CoreShaders.GetCode<ShaderCodeVS>("OverlayVS");

	public ShaderCodeGS OverlayGS = CoreShaders.GetCode<ShaderCodeGS>("OverlayGS");

	public ShaderCodePS OverlayPS = CoreShaders.GetCode<ShaderCodePS>("OverlayPS");

	public OverlayShaderInstVars InstVars = new OverlayShaderInstVars();

	public OverlayShaderMeshVars MeshVars = new OverlayShaderMeshVars();

	public ShaderTexture Instances1 = new ShaderTexture("Instances1");

	public ShaderTexture Texture = new ShaderTexture("Texture");

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	public ShaderTechnique PointsTechnique = new ShaderTechnique("PointsTechnique");

	public OverlayShader()
	{
		Name = "OverlayShader";
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		AllCode = new ShaderCode[3] { OverlayVS, OverlayGS, OverlayPS };
		OverlayVS.RequiredVertexLayout = new VertexLayout("PNCTX");
		OverlayVS.InitVars(InstVars, MeshVars);
		OverlayGS.InitVars(InstVars, MeshVars);
		OverlayPS.InitVars(InstVars, MeshVars);
		OverlayVS.InitTextures(Instances1);
		OverlayPS.InitTextures(Texture);
		MainTechnique.Init(new ShaderPass(OverlayVS, OverlayPS));
		PointsTechnique.Init(new ShaderPass(OverlayVS, OverlayGS, OverlayPS));
		Techniques[MainTechnique.Name] = MainTechnique;
		Techniques[PointsTechnique.Name] = PointsTechnique;
	}

	public override Shader Create()
	{
		return new OverlayShader();
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		if (inst.Mesh.Topology == PrimitiveTopology.PointList)
		{
			return PointsTechnique;
		}
		return MainTechnique;
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		Scene scene = view.Item.Scene;
		Vector2 f = new Vector2(view.Width, view.Height);
		Vector4 f2 = new Vector4(0f, 0f, -1f, 1f);
		Light light = scene?.DefaultDirectionalLight;
		if (light != null)
		{
			f2 = new Vector4(light.Params.Direction, 1f);
		}
		Vector4 f3 = new Vector4(0.1f, 0.1f, 0.1f, 0.1f);
		InstVars.LightDir.Set(ref f2);
		InstVars.LightAmb.Set(ref f3);
		InstVars.ViewSize.Set(ref f);
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		if (mesh.ShaderInputs != null)
		{
			Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
			MeshVars.IsDirty = true;
		}
		else
		{
			Vector3 f = new Vector3(0.5f, 0f, 0f);
			MeshVars.ShadingMode.Set(2u);
			MeshVars.ShadingMult.Set(1.5f);
			MeshVars.ShadingAdd.Set(5f);
			MeshVars.AlphaMult.Set(1f);
			MeshVars.PBRParams.Set(ref f);
			MeshVars.TransformMode.Set(0u);
		}
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		RenderableBatch instanceBuffer = inst.GetInstanceBuffer();
		if (instanceBuffer != null && instanceBuffer.StructLayout == 1)
		{
			Instances1.Update(instanceBuffer.Buffer?.SRV);
			InstVars.InstanceMode.Set(1u);
		}
		else
		{
			Instances1.ShaderResourceView = null;
			InstVars.InstanceMode.Set(0u);
		}
		ShaderTextureStatus shaderTextureStatus = Texture.Update(inst.Mesh?.GetTexture(0));
		if (shaderTextureStatus == ShaderTextureStatus.NotLoaded)
		{
			return false;
		}
		InstVars.TextureMode.Set((shaderTextureStatus == ShaderTextureStatus.Loaded) ? 1u : 0u);
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return MeshVars.GetDataBag();
	}

	public static Mesh CreateFullScreenQuad(Texture tex, float alpha, uint disableRGBMultAlpha = 1u)
	{
		Shape shape = Shape.CreateQuad(signed: true, invert: true);
		shape.SetOverlayShader<OverlayShader>(ShaderBucket.Overlay0);
		shape.ShaderInputs = shape.Shader.CreateShaderInputs();
		shape.ShaderInputs.SetUInt32(3786395836u, 1u);
		shape.ShaderInputs.SetUInt32(1061757832u, 0u);
		shape.ShaderInputs.SetUInt32(2037115091u, disableRGBMultAlpha);
		shape.ShaderInputs.SetFloat(691835170u, alpha);
		shape.Textures = new Texture[1] { tex };
		return shape;
	}
}
