namespace Vanta.Core.Formats.Nif;

public struct BSVertexDesc
{
	public ulong Value;

	public int Stride => (int)(Value & 0xF) * 4;

	public int Stride2 => (int)((Value >> 4) & 0xF) * 4;

	public bool HasPosition => ((Value >> 44) & 1) == 1;

	public bool HasTexcoord0 => ((Value >> 45) & 1) == 1;

	public bool HasTexcoord1 => ((Value >> 46) & 1) == 1;

	public bool HasNormals => ((Value >> 47) & 1) == 1;

	public bool HasTangents => ((Value >> 48) & 1) == 1;

	public bool HasColours => ((Value >> 49) & 1) == 1;

	public bool HasBoneWeights => ((Value >> 50) & 1) == 1;

	public bool HasLandscapeData => ((Value >> 51) & 1) == 1;

	public bool HasEyeData => ((Value >> 52) & 1) == 1;

	public bool IsInstanced => ((Value >> 53) & 1) == 1;

	public bool IsFullPrecision => ((Value >> 54) & 1) == 1;

	public BSVertexDesc(ulong v)
	{
		Value = v;
	}

	public static implicit operator ulong(BSVertexDesc h)
	{
		return h.Value;
	}

	public static implicit operator BSVertexDesc(ulong v)
	{
		return new BSVertexDesc(v);
	}

	public override string ToString()
	{
		return Value.ToString("x").PadLeft(16, '0');
	}
}
