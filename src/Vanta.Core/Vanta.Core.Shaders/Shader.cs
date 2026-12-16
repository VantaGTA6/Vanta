using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public abstract class Shader
{
	public string Name;

	public int Order;

	public bool DrawBackToFront;

	public ShaderCode[] AllCode;

	public Dictionary<string, ShaderTexture> Textures = new Dictionary<string, ShaderTexture>();

	public Dictionary<string, ShaderVarBuffer> VarBuffers = new Dictionary<string, ShaderVarBuffer>();

	public Dictionary<string, ShaderComputeBuffer> ComputeBuffers = new Dictionary<string, ShaderComputeBuffer>();

	public Dictionary<string, ShaderTechnique> Techniques = new Dictionary<string, ShaderTechnique>();

	public Renderer Renderer;

	public Device Device;

	protected ShaderTechnique CurrentTechnique;

	protected ShaderPass CurrentPass;

	public long DataSize;

	public abstract Shader Create();

	public virtual void Init(Renderer renderer)
	{
		long num = 0L;
		if (AllCode != null)
		{
			for (int i = 0; i < AllCode.Length; i++)
			{
				ShaderCode shaderCode = AllCode[i];
				if (shaderCode?.Bytecode != null)
				{
					num += shaderCode.Bytecode.Length;
				}
			}
		}
		if (VarBuffers != null)
		{
			foreach (KeyValuePair<string, ShaderVarBuffer> varBuffer in VarBuffers)
			{
				num += varBuffer.Value.CalcSize();
			}
		}
		if (ComputeBuffers != null)
		{
			foreach (KeyValuePair<string, ShaderComputeBuffer> computeBuffer in ComputeBuffers)
			{
				num += computeBuffer.Value.Size;
			}
		}
		DataSize = num;
		Renderer = renderer;
	}

	public virtual void Load(Device d)
	{
		Device = d;
		if (AllCode != null)
		{
			ShaderCode[] allCode = AllCode;
			for (int i = 0; i < allCode.Length; i++)
			{
				allCode[i].EnsureShader(d);
			}
		}
		if (VarBuffers != null)
		{
			foreach (KeyValuePair<string, ShaderVarBuffer> varBuffer in VarBuffers)
			{
				if (!varBuffer.Value.IsShared)
				{
					varBuffer.Value.Create(d);
				}
			}
		}
		if (ComputeBuffers == null)
		{
			return;
		}
		foreach (KeyValuePair<string, ShaderComputeBuffer> computeBuffer in ComputeBuffers)
		{
			computeBuffer.Value.Create(d);
		}
	}

	public virtual void Unload()
	{
		if (AllCode != null)
		{
			ShaderCode[] allCode = AllCode;
			for (int i = 0; i < allCode.Length; i++)
			{
				allCode[i].Dispose();
			}
		}
		if (VarBuffers != null)
		{
			foreach (KeyValuePair<string, ShaderVarBuffer> varBuffer in VarBuffers)
			{
				if (!varBuffer.Value.IsShared)
				{
					varBuffer.Value.Dispose();
				}
			}
		}
		if (ComputeBuffers != null)
		{
			foreach (KeyValuePair<string, ShaderComputeBuffer> computeBuffer in ComputeBuffers)
			{
				computeBuffer.Value.Dispose();
			}
		}
		Device = null;
	}

	public virtual void PreRender(DeviceContext context, RenderableSceneView view)
	{
	}

	public virtual bool BeginBucket(DeviceContext context, RenderableSceneView view)
	{
		return UpdateSceneVars(view);
	}

	public virtual bool EndBucket(DeviceContext context, RenderableSceneView view)
	{
		UnbindResources(context);
		return true;
	}

	public virtual bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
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
				RenderableBatch instanceBuffer = inst.GetInstanceBuffer();
				if (instanceBuffer != null)
				{
					if (instanceBuffer.Buffer?.SRV != null)
					{
						inst.Mesh.RenderInstanced(context, instanceBuffer.Count);
						Renderer.RecordStaticFrameDraw(view, ref inst);
					}
				}
				else
				{
					inst.Mesh.Render(context);
					if (inst.Mesh is { VertexBuffer: not null, VertexBindings: not null })
					{
						Renderer.RecordProjectDraw(view.Type, inst.Inst.EntityRef);
						Renderer.RecordStaticFrameDraw(view, ref inst);
						if (VantaStandardDirtShader.TraceEnabled)
							VantaStandardDirtShader.TraceDraw(inst.Mesh, view.Shading.ToString(), technique.Name, context);
					}
				}
				return true;
			}
		}
		CurrentTechnique = null;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool SetCurrentPass(DeviceContext context, int pass)
	{
		if (CurrentTechnique == null)
		{
			return false;
		}
		if (CurrentTechnique.Passes == null)
		{
			return false;
		}
		if (CurrentTechnique.Passes.Length <= pass)
		{
			return false;
		}
		if (CurrentPass != null)
		{
			CurrentPass.End(context);
		}
		CurrentPass = CurrentTechnique.Passes[pass];
		CurrentPass.Begin(context);
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool SetCurrentPass(DeviceContext context, ShaderPass pass)
	{
		if (CurrentPass != null)
		{
			CurrentPass.End(context);
		}
		CurrentPass = pass;
		CurrentPass.Begin(context);
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool SetInputLayout(DeviceContext context, VertexLayout layout)
	{
		InputLayout inputLayout = CurrentPass?.VS?.GetInputLayout(Device, layout);
		if (inputLayout == null)
		{
			return false;
		}
		context.InputAssembler.InputLayout = inputLayout;
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateBuffersIfDirty(DeviceContext context)
	{
		foreach (KeyValuePair<string, ShaderVarBuffer> varBuffer in VarBuffers)
		{
			if (varBuffer.Value.IsDirty)
			{
				varBuffer.Value.Update(context);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UnbindResources(DeviceContext context)
	{
		context.InputAssembler.InputLayout = null;
		if (CurrentPass != null)
		{
			CurrentPass.End(context);
		}
		CurrentPass = null;
		CurrentTechnique = null;
	}

	public virtual ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		return null;
	}

	public virtual bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		return true;
	}

	public virtual bool UpdateMeshVars(RenderableMesh mesh)
	{
		return true;
	}

	public virtual bool UpdateSceneVars(RenderableSceneView view)
	{
		return true;
	}

	public virtual DataBag2 CreateShaderInputs()
	{
		return null;
	}
}
