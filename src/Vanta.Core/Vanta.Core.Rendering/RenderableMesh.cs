using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableMesh
{
	public RenderableModel Model;

	public Mesh Mesh;

	public VertexLayout VertexLayout;

	public Buffer VertexBuffer;

	public Buffer IndexBuffer;

	public VertexBufferBinding[] VertexBindings;

	public PrimitiveTopology Topology;

	public ShaderConfig ShaderConfig;

	public RenderableTexture[] Textures;

	public int TextureCount;

	public int VertexStride;

	public int VertexCount;

	public int IndexCount;

	public uint VertexDataSize;

	public uint IndexDataSize;

	public uint TotalDataSize;

	public bool RescaleNormals;

	public bool IsSkin;

	public int BoneIndex;

	public int AnimateUVWIndex;

	public MeshRigMode RigMode;

	public RenderableSkeleton Rig;

	public uint MeshTransformMode;

	public Matrix3x4 MeshTransform;

	public DataBag2 ShaderInputs => ShaderConfig.Inputs;

	public void Init(RenderableModel model, Mesh m)
	{
		Model = model;
		Mesh = m;
		VertexLayout = m.VertexLayout;
		VertexStride = m.VertexStride;
		VertexCount = m.VertexCount;
		IndexCount = m.Indices?.Length ?? 0;
		VertexDataSize = (uint)(VertexCount * VertexStride);
		IndexDataSize = (uint)(IndexCount * 2);
		TotalDataSize = VertexDataSize + IndexDataSize;
		Topology = GetPrimitiveTopology(m.Topology);
		ShaderConfig = m.ShaderConfig;
		Textures = ((m.Textures != null) ? new RenderableTexture[m.Textures.Length] : null);
		TextureCount = ((m.Textures != null) ? m.Textures.Length : 0);
		IsSkin = m.IsSkin;
		BoneIndex = m.BoneIndex;
		AnimateUVWIndex = m.AnimateUVWIndex;
		RigMode = m.RigMode;
		MeshTransformMode = m.MeshTransformMode;
		MeshTransform = m.MeshTransform;
		if (m.Rig != null)
		{
			Rig = new RenderableSkeleton();
			Rig.Init(m.Rig);
			TotalDataSize += Rig.TotalDataSize;
		}
	}

	public void Load(SharpDX.Direct3D11.Device d)
	{
		if (Mesh.VertexData != null && Mesh.VertexData.Length != 0)
		{
			VertexBuffer = Buffer.Create(d, BindFlags.VertexBuffer, Mesh.VertexData);
			if (VertexBuffer != null && VertexLayout.IsValid)
			{
				int elementCount = VertexLayout.ElementCount;
				if (VertexLayout.NonInterleaved)
				{
					int num = 0;
					VertexBindings = new VertexBufferBinding[elementCount];
					for (int i = 0; i < elementCount; i++)
					{
						char elementSemantic = VertexLayout.GetElementSemantic(i);
						VertexElementFormat elementFormat = VertexLayout.GetElementFormat(i);
						int sizeInBytes = VertexElementFormats.GetSizeInBytes(elementFormat);
						VertexBindings[i] = new VertexBufferBinding(VertexBuffer, sizeInBytes, num);
						num += sizeInBytes * VertexCount;
						if (elementSemantic == 'N' && (elementFormat == VertexElementFormat.Colour || elementFormat == VertexElementFormat.Dec3N))
						{
							RescaleNormals = true;
						}
					}
				}
				else
				{
					VertexBufferBinding vertexBufferBinding = new VertexBufferBinding(VertexBuffer, VertexStride, 0);
					VertexBindings = new VertexBufferBinding[1] { vertexBufferBinding };
					for (int j = 0; j < elementCount; j++)
					{
						char elementSemantic2 = VertexLayout.GetElementSemantic(j);
						VertexElementFormat elementFormat2 = VertexLayout.GetElementFormat(j);
						if (elementSemantic2 == 'N')
						{
							if (elementFormat2 == VertexElementFormat.Colour || elementFormat2 == VertexElementFormat.Dec3N)
							{
								RescaleNormals = true;
							}
							break;
						}
					}
				}
			}
		}
		if (Mesh.Indices != null && Mesh.Indices.Length != 0)
		{
			IndexBuffer = Buffer.Create(d, BindFlags.IndexBuffer, Mesh.Indices);
		}
		if (Rig != null)
		{
			Rig.Load(d);
		}
	}

	public void Unload()
	{
		if (VertexBuffer != null)
		{
			if (VertexBindings != null)
			{
				for (int i = 0; i < VertexBindings.Length; i++)
				{
					VertexBindings[i].Buffer = null;
				}
				VertexBindings = null;
			}
			VertexBuffer.Dispose();
			VertexBuffer = null;
		}
		if (IndexBuffer != null)
		{
			IndexBuffer.Dispose();
			IndexBuffer = null;
		}
		if (Rig != null)
		{
			Rig.Unload();
		}
	}

	public long Update(SharpDX.Direct3D11.Device d)
	{
		uint totalDataSize = TotalDataSize;
		switch (Mesh.UpdateType)
		{
		case MeshUpdateType.Full:
			Unload();
			Init(Model, Mesh);
			Load(d);
			break;
		case MeshUpdateType.Transform:
			MeshTransformMode = Mesh.MeshTransformMode;
			MeshTransform = Mesh.MeshTransform;
			break;
		case MeshUpdateType.Vertices:
			if (VertexBuffer != null && Mesh.VertexData?.Length == VertexBuffer.Description.SizeInBytes)
			{
				d.ImmediateContext.UpdateSubresource(Mesh.VertexData, VertexBuffer);
			}
			break;
		}
		return (long)TotalDataSize - (long)totalDataSize;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Render(DeviceContext context)
	{
		if (VertexBuffer != null && VertexBindings != null)
		{
			context.InputAssembler.PrimitiveTopology = Topology;
			context.InputAssembler.SetVertexBuffers(0, VertexBindings);
			context.InputAssembler.SetIndexBuffer(IndexBuffer, Format.R16_UInt, 0);
			if (IndexBuffer != null)
			{
				context.DrawIndexed(IndexCount, 0, 0);
			}
			else
			{
				context.Draw(VertexCount, 0);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void RenderInstanced(DeviceContext context, int instCount)
	{
		if (VertexBuffer != null && VertexBindings != null)
		{
			context.InputAssembler.PrimitiveTopology = Topology;
			context.InputAssembler.SetVertexBuffers(0, VertexBindings);
			context.InputAssembler.SetIndexBuffer(IndexBuffer, Format.R16_UInt, 0);
			if (IndexBuffer != null)
			{
				context.DrawIndexedInstanced(IndexCount, instCount, 0, 0, 0);
			}
			else
			{
				context.DrawInstanced(VertexCount, instCount, 0, 0);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableTexture GetTexture(int index)
	{
		if (index < 0)
		{
			return null;
		}
		if (Textures == null)
		{
			return null;
		}
		if (Textures.Length <= index)
		{
			return null;
		}
		return Textures[index];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public PrimitiveTopology GetPrimitiveTopology(MeshTopology t)
	{
		return t switch
		{
			MeshTopology.PointList => PrimitiveTopology.PointList, 
			MeshTopology.LineList => PrimitiveTopology.LineList, 
			_ => PrimitiveTopology.TriangleList, 
		};
	}
}
