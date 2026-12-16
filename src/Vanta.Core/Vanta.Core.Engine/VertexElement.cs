using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SharpDX.Direct3D11;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct VertexElement
{
	public VertexElementFormat Format { get; set; }

	public string SemanticName { get; set; }

	public int SemanticIndex { get; set; }

	public int Offset { get; set; }

	public int Slot { get; set; }

	public VertexElement(VertexElementFormat format, string semantic, int semanticIndex, int offset, int slot)
	{
		Format = format;
		SemanticName = semantic;
		SemanticIndex = semanticIndex;
		Offset = offset;
		Slot = slot;
	}

	public InputElement GetInputElement()
	{
		return new InputElement(SemanticName, SemanticIndex, VertexElementFormats.GetDXGIFormat(Format), Offset, Slot);
	}

	public override string ToString()
	{
		InlineArray5<object> buffer = default;
		buffer[0] = SemanticName;
		buffer[1] = SemanticIndex;
		buffer[2] = Slot;
		buffer[3] = Offset;
		buffer[4] = Format;
		return string.Format("{0}{1}:{2}:{3}:{4}", (ReadOnlySpan<object?>)buffer);
	}
}
