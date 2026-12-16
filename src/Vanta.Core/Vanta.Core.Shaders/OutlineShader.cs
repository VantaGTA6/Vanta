using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class OutlineShader : Shader
{
	public ShaderCodeVS MaskVS = CoreShaders.GetCode<ShaderCodeVS>("OutlineMaskVS");

	public ShaderCodePS MaskPS = CoreShaders.GetCode<ShaderCodePS>("OutlineMaskPS");

	public ShaderCodeVS BlurVS = CoreShaders.GetCode<ShaderCodeVS>("OutlineBlurVS");

	public ShaderCodePS BlurPS = CoreShaders.GetCode<ShaderCodePS>("OutlineBlurPS");

	public OutlineShaderBlurVars BlurVars = new OutlineShaderBlurVars();

	public OutlineShaderInstVars InstVars = new OutlineShaderInstVars();

	public OutlineShaderBoneVars BoneVars = new OutlineShaderBoneVars();

	public OutlineShaderClothVars ClothVars = new OutlineShaderClothVars();

	public ShaderTexture Instances1 = new ShaderTexture("Instances1");

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	public GpuTexture BlurTex;

	public Viewport Viewport;

	public int BufferWidth;

	public int BufferHeight;

	public Format BufferFormat = Format.R32_Float;

	public Dictionary<(Vector4, Vector4), OutlineShaderLayer> Layers = new Dictionary<(Vector4, Vector4), OutlineShaderLayer>();

	public List<OutlineShaderLayer> RemoveLayers = new List<OutlineShaderLayer>();

	public OutlineShaderLayer CurrentLayer;

	public OutlineShader()
	{
		Name = "OutlineShader";
		Order = 1000000;
		VarBuffers[BlurVars.Name] = BlurVars;
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[BoneVars.Name] = BoneVars;
		VarBuffers[ClothVars.Name] = ClothVars;
		AllCode = new ShaderCode[4] { MaskVS, MaskPS, BlurVS, BlurPS };
		MaskVS.RequiredVertexLayout = new VertexLayout("PWWII");
		BlurVS.RequiredVertexLayout = new VertexLayout("P");
		MaskVS.InitVars(InstVars, BoneVars, ClothVars);
		BlurPS.InitVars(BlurVars);
		MaskVS.InitTextures(Instances1);
		MainTechnique.Init(new ShaderPass(MaskVS, MaskPS));
		Techniques[MainTechnique.Name] = MainTechnique;
	}

	public override Shader Create()
	{
		return new OutlineShader();
	}

	public override void Init(Renderer renderer)
	{
		base.Init(renderer);
		long dataSize = DataSize;
		int windowWidth = renderer.WindowWidth;
		int windowHeight = renderer.WindowHeight;
		dataSize += GpuTexture.EstimateVramUsage(windowWidth, windowHeight, BufferFormat) * 3;
		DataSize = dataSize;
	}

	public override void Load(SharpDX.Direct3D11.Device d)
	{
		base.Load(d);
	}

	public override void Unload()
	{
		base.Unload();
		DisposeBuffers();
	}

	private void EnsureBuffers()
	{
		int windowWidth = Renderer.WindowWidth;
		int windowHeight = Renderer.WindowHeight;
		if (BufferWidth != windowWidth || BufferHeight != windowHeight)
		{
			DisposeBuffers();
			BlurTex = new GpuTexture(Device, windowWidth, windowHeight, BufferFormat);
			Viewport = new Viewport(0f, 0f, windowWidth, windowHeight, 0f, 1f);
			BufferWidth = windowWidth;
			BufferHeight = windowHeight;
		}
	}

	private void DisposeBuffers()
	{
		if (BlurTex != null)
		{
			BlurTex.Dispose();
			BlurTex = null;
		}
		foreach (KeyValuePair<(Vector4, Vector4), OutlineShaderLayer> layer in Layers)
		{
			OutlineShaderLayer value = layer.Value;
			if (value.MaskTex != null)
			{
				value.MaskTex.Dispose();
				value.MaskTex = null;
			}
		}
		Layers.Clear();
		BufferWidth = 0;
		BufferHeight = 0;
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		return MainTechnique;
	}

	public override bool BeginBucket(DeviceContext context, RenderableSceneView view)
	{
		base.BeginBucket(context, view);
		if (Renderer == null)
		{
			return false;
		}
		EnsureBuffers();
		if (Layers.Count > 0)
		{
			foreach (KeyValuePair<(Vector4, Vector4), OutlineShaderLayer> layer in Layers)
			{
				OutlineShaderLayer value = layer.Value;
				value.UsedThisFrame = false;
				value.MaskTex.Clear(context, new ColourF(0f, 0f, 0f, 0f));
			}
		}
		CurrentLayer = null;
		return true;
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		OutlineShaderOverride obj = inst.Inst.Entity?.ShaderOverride as OutlineShaderOverride;
		Vector4 vector = obj?.OutlineColour ?? Vector4.One;
		Vector4 vector2 = obj?.FillColour ?? new Vector4(1f, 1f, 1f, 0.25f);
		(Vector4, Vector4) key = (vector, vector2);
		Layers.TryGetValue(key, out var value);
		if (value == null)
		{
			value = new OutlineShaderLayer();
			value.MaskTex = new GpuTexture(Device, BufferWidth, BufferHeight, BufferFormat);
			value.MaskTex.Clear(context, new ColourF(0f, 0f, 0f, 0f));
			value.OutlineColour = vector;
			value.FillColour = vector2;
			Layers[key] = value;
		}
		if (CurrentLayer != value)
		{
			CurrentLayer = value;
			value.UsedThisFrame = true;
			value.MaskTex.SetRenderTarget(context);
			context.Rasterizer.SetViewport(Viewport);
			Renderer.SetShaderState(context, in ShaderState.SolidDSNoBlend, force: true);
		}
		return base.Render(context, view, ref inst);
	}

	public override bool EndBucket(DeviceContext context, RenderableSceneView view)
	{
		base.EndBucket(context, view);
		if (Renderer == null)
		{
			return false;
		}
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		CurrentLayer = null;
		RemoveLayers.Clear();
		if (Layers.Count > 0)
		{
			foreach (KeyValuePair<(Vector4, Vector4), OutlineShaderLayer> layer in Layers)
			{
				OutlineShaderLayer value = layer.Value;
				if (!value.UsedThisFrame)
				{
					RemoveLayers.Add(value);
					continue;
				}
				BlurTex.Clear(context, new ColourF(0f, 0f, 0f, 0f));
				BlurTex.SetRenderTarget(context);
				context.Rasterizer.SetViewport(Viewport);
				BlurVars.OutlineColour.Set(ref value.OutlineColour);
				BlurVars.FillColour.Set(ref value.FillColour);
				BlurVars.Width.Set(3);
				BlurVars.StepDirectionX.Set(1);
				BlurVars.StepDirectionY.Set(0);
				BlurVars.Stage.Set(0);
				BlurVars.Update(context);
				Renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
				context.VertexShader.Set(BlurVS.Shader);
				context.PixelShader.Set(BlurPS.Shader);
				context.PixelShader.SetShaderResource(0, value.MaskTex.SRV);
				context.PixelShader.SetConstantBuffer(0, BlurVars.Buffer);
				context.InputAssembler.InputLayout = BlurVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
				Renderer.SetViewRenderTarget(context, view, clear: false);
				BlurVars.StepDirectionX.Set(0);
				BlurVars.StepDirectionY.Set(1);
				BlurVars.Stage.Set(1);
				BlurVars.Update(context);
				Renderer.SetShaderState(context, in ShaderState.SolidNoDepth, force: true);
				context.VertexShader.Set(BlurVS.Shader);
				context.PixelShader.Set(BlurPS.Shader);
				context.PixelShader.SetShaderResource(0, value.MaskTex.SRV);
				context.PixelShader.SetShaderResource(1, BlurTex.SRV);
				context.PixelShader.SetConstantBuffer(0, BlurVars.Buffer);
				context.InputAssembler.InputLayout = BlurVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
			}
		}
		if (RemoveLayers.Count > 0)
		{
			foreach (OutlineShaderLayer removeLayer in RemoveLayers)
			{
				removeLayer.MaskTex?.Dispose();
				removeLayer.MaskTex = null;
				Layers.Remove((removeLayer.OutlineColour, removeLayer.FillColour));
			}
			RemoveLayers.Clear();
		}
		Renderer.SetViewRenderTarget(context, view, clear: false);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.InputAssembler.InputLayout = null;
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		OutlineShaderOverride obj = inst.Inst.Entity?.ShaderOverride as OutlineShaderOverride;
		RenderableSkeleton skeleton = inst.GetSkeleton();
		Bone bone = obj?.Bone;
		Light light = obj?.Light;
		BoneVars.Buffer = skeleton?.Buffer;
		ClothVars.Buffer = skeleton?.ClothBuffer;
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.UseSkeleton.Set((BoneVars.Buffer != null) ? 1u : 0u);
		InstVars.UseBone.Set((uint)inst.Mesh.BoneIndex);
		InstVars.MeshTransformMode.Set(0u);
		InstVars.MeshSkinMode.Set(0u);
		InstVars.MeshIsSkin.Set(0u);
		if (light != null)
		{
			Vector3 f;
			Vector3 f2;
			Vector3 f3;
			if (bone != null)
			{
				f = bone.AnimTransform.MultiplyW(in light.Params.Position);
				f2 = bone.AnimTransform.MultiplyRot(in light.Params.Direction);
				f3 = bone.AnimTransform.MultiplyRot(in light.Params.TangentX);
			}
			else
			{
				f = light.Params.Position;
				f2 = light.Params.Direction;
				f3 = light.Params.TangentX;
			}
			Vector3 f4 = Vector3.Normalize(Vector3.Cross(f2, f3));
			InstVars.UseLightType.Set((uint)light.Params.Type);
			InstVars.LightPosition.Set(ref f);
			InstVars.LightRange.Set(light.Params.Range);
			InstVars.LightDirection.Set(ref f2);
			InstVars.LightExtent.Set(light.Params.Extents.Y);
			InstVars.LightTangentX.Set(ref f3);
			InstVars.LightAngle1.Set(light.Params.Angle1);
			InstVars.LightTangentY.Set(ref f4);
			InstVars.LightAngle2.Set(light.Params.Angle2);
		}
		else
		{
			InstVars.UseLightType.Set(0u);
			RenderableMesh mesh = inst.Mesh;
			InstVars.MeshTransformMode.Set(mesh.MeshTransformMode);
			if (mesh.MeshTransformMode != 0)
			{
				InstVars.MeshTransform.Set(ref mesh.MeshTransform);
			}
			DataBag2 shaderInputs = mesh.ShaderInputs;
			if (shaderInputs != null)
			{
				InstVars.MeshSkinMode.Set(shaderInputs.GetUInt32(3563889113u));
			}
			if (mesh.IsSkin)
			{
				InstVars.MeshIsSkin.Set(1u);
			}
		}
		RenderableBatch instanceBuffer = inst.GetInstanceBuffer();
		if (instanceBuffer != null)
		{
			int structLayout = instanceBuffer.StructLayout;
			bool flag = structLayout == 101;
			Instances1.Update((!flag) ? null : instanceBuffer.Buffer?.SRV);
			InstVars.UseInstanceBuffer.Set((uint)structLayout);
		}
		else
		{
			Instances1.ShaderResourceView = null;
			InstVars.UseInstanceBuffer.Set(0);
		}
		return true;
	}
}
