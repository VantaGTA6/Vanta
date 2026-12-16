using System.Collections.Generic;
using Vanta.Core.Engine;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodeVS : ShaderCode
{
	public VertexShader Shader;

	public VertexLayout RequiredVertexLayout;

	private Dictionary<VertexLayout, InputLayout> InputLayouts { get; set; }

	public InputLayout GetInputLayout(Device d, VertexLayout vl)
	{
		if (InputLayouts == null)
		{
			InputLayouts = new Dictionary<VertexLayout, InputLayout>();
		}
		if (InputLayouts.TryGetValue(vl, out var value))
		{
			return value;
		}
		VertexElement[] elements = vl.Elements;
		InputElement[] array = new InputElement[elements.Length];
		for (int i = 0; i < elements.Length; i++)
		{
			array[i] = elements[i].GetInputElement();
		}
		try
		{
			InputLayout inputLayout = new InputLayout(d, Bytecode, array);
			InputLayouts[vl] = inputLayout;
			return inputLayout;
		}
		catch
		{
		}
		if (RequiredVertexLayout.IsValid)
		{
			VertexElement[] elements2 = RequiredVertexLayout.Elements;
			List<InputElement> list = new List<InputElement>();
			list.AddRange(array);
			for (int j = 0; j < elements2.Length; j++)
			{
				VertexElement vertexElement = elements2[j];
				bool flag = false;
				for (int k = 0; k < elements.Length; k++)
				{
					VertexElement vertexElement2 = elements[k];
					if (vertexElement2.SemanticName == vertexElement.SemanticName && vertexElement2.SemanticIndex == vertexElement.SemanticIndex)
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					continue;
				}
				int offset = vertexElement.Offset;
				int slot = vertexElement.Slot;
				for (int l = 0; l < elements.Length; l++)
				{
					VertexElement vertexElement3 = elements[l];
					if (vertexElement3.SemanticName == vertexElement.SemanticName)
					{
						offset = vertexElement3.Offset;
						slot = vertexElement3.Slot;
						break;
					}
				}
				InputElement inputElement = vertexElement.GetInputElement();
				inputElement.AlignedByteOffset = offset;
				inputElement.Slot = slot;
				list.Add(inputElement);
			}
			if (list.Count > array.Length)
			{
				try
				{
					InputLayout inputLayout2 = new InputLayout(d, Bytecode, list.ToArray());
					InputLayouts[vl] = inputLayout2;
					return inputLayout2;
				}
				catch
				{
				}
			}
		}
		InputLayouts[vl] = null;
		return null;
	}

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new VertexShader(d, Bytecode);
		}
	}

	public override void Dispose()
	{
		if (Shader != null)
		{
			Shader.Dispose();
			Shader = null;
		}
		if (InputLayouts == null)
		{
			return;
		}
		foreach (KeyValuePair<VertexLayout, InputLayout> inputLayout in InputLayouts)
		{
			inputLayout.Value?.Dispose();
		}
		InputLayouts.Clear();
		InputLayouts = null;
	}

	public override void Begin(DeviceContext c)
	{
		c.VertexShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.VertexShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.VertexShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		c.VertexShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.VertexShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
	}
}
