using System;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class GeometryShape : MetaNode
{
	public class ColliderDef : MetaNode
	{
		public ColliderType Type;

		public float Detail;

		public float Density;

		public void Read(MetaNodeReader reader)
		{
			Type = reader.ReadEnum("@Type", ColliderType.None);
			Detail = reader.ReadSingle("@Detail");
			Density = reader.ReadSingle("@Density");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteEnum("@Type", in Type);
			writer.WriteSingle("@Detail", Detail);
			writer.WriteSingle("@Density", Density);
		}

		public override string ToString()
		{
			return $"{Type}, Detail:{Detail}, Density:{Density}";
		}
	}

	public struct PatchDef : MetaNode
	{
		public string Info;

		public ShapePatch Patch;

		public bool Hidden;

		public bool UseColourDefault
		{
			get
			{
				if (Patch.C1 == Patch.C2 && Patch.C1 == Patch.C3)
				{
					if (Patch.Type != ShapePatchType.Tri)
					{
						return Patch.C1 == Patch.C4;
					}
					return true;
				}
				return false;
			}
		}

		private static string V2Str(in Vector2 v)
		{
			return FloatUtil.GetVector2String(v, " ");
		}

		private static string V3Str(in Vector3 v)
		{
			return FloatUtil.GetVector3String(v, " ");
		}

		private static Vector2 StrV2(string[] strs, int offset, in Vector2 defaultVal = default(Vector2))
		{
			Vector2 zero = Vector2.Zero;
			int num = strs.Length;
			zero.X = ((num > offset) ? FloatUtil.Parse(strs[offset]) : defaultVal.X);
			zero.Y = ((num > offset + 1) ? FloatUtil.Parse(strs[offset + 1]) : defaultVal.Y);
			return zero;
		}

		private static Vector3 StrV3(string[] strs, int offset, in Vector3 defaultVal = default(Vector3))
		{
			Vector3 zero = Vector3.Zero;
			int num = strs.Length;
			zero.X = ((num > offset) ? FloatUtil.Parse(strs[offset]) : defaultVal.X);
			zero.Y = ((num > offset + 1) ? FloatUtil.Parse(strs[offset + 1]) : defaultVal.Y);
			zero.Z = ((num > offset + 2) ? FloatUtil.Parse(strs[offset + 2]) : defaultVal.Z);
			return zero;
		}

		public string GetPointsString()
		{
			return Patch.Type switch
			{
				ShapePatchType.Quad => $"{V3Str(in Patch.P11)}   {V3Str(in Patch.P12)}   {V3Str(in Patch.P13)}   {V3Str(in Patch.P14)}", 
				ShapePatchType.Tri => $"{V3Str(in Patch.P11)}   {V3Str(in Patch.P12)}   {V3Str(in Patch.P13)}", 
				_ => $"{V3Str(in Patch.P11)}   {V3Str(in Patch.P12)}   {V3Str(in Patch.P13)}   {V3Str(in Patch.P14)}\r\n{V3Str(in Patch.P21)}   {V3Str(in Patch.P22)}   {V3Str(in Patch.P23)}   {V3Str(in Patch.P24)}\r\n{V3Str(in Patch.P31)}   {V3Str(in Patch.P32)}   {V3Str(in Patch.P33)}   {V3Str(in Patch.P34)}\r\n{V3Str(in Patch.P41)}   {V3Str(in Patch.P42)}   {V3Str(in Patch.P43)}   {V3Str(in Patch.P44)}", 
			};
		}

		public void SetPointsString(string str)
		{
			if (!string.IsNullOrEmpty(str))
			{
				string[] array = str.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				if (array.Length >= 48)
				{
					Patch.Type = ShapePatchType.Bicubic;
					Patch.P11 = StrV3(array, 0, default(Vector3));
					Patch.P12 = StrV3(array, 3, default(Vector3));
					Patch.P13 = StrV3(array, 6, default(Vector3));
					Patch.P14 = StrV3(array, 9, default(Vector3));
					Patch.P21 = StrV3(array, 12, default(Vector3));
					Patch.P22 = StrV3(array, 15, default(Vector3));
					Patch.P23 = StrV3(array, 18, default(Vector3));
					Patch.P24 = StrV3(array, 21, default(Vector3));
					Patch.P31 = StrV3(array, 24, default(Vector3));
					Patch.P32 = StrV3(array, 27, default(Vector3));
					Patch.P33 = StrV3(array, 30, default(Vector3));
					Patch.P34 = StrV3(array, 33, default(Vector3));
					Patch.P41 = StrV3(array, 36, default(Vector3));
					Patch.P42 = StrV3(array, 39, default(Vector3));
					Patch.P43 = StrV3(array, 42, default(Vector3));
					Patch.P44 = StrV3(array, 45, default(Vector3));
				}
				else if (array.Length >= 12)
				{
					Patch.Type = ShapePatchType.Quad;
					Patch.P11 = StrV3(array, 0, default(Vector3));
					Patch.P12 = StrV3(array, 3, default(Vector3));
					Patch.P13 = StrV3(array, 6, default(Vector3));
					Patch.P14 = StrV3(array, 9, default(Vector3));
				}
				else if (array.Length >= 9)
				{
					Patch.Type = ShapePatchType.Tri;
					Patch.P11 = StrV3(array, 0, default(Vector3));
					Patch.P12 = StrV3(array, 3, default(Vector3));
					Patch.P13 = StrV3(array, 6, default(Vector3));
				}
			}
		}

		public string GetNormalsString()
		{
			return Patch.Type switch
			{
				ShapePatchType.Quad => $"{V3Str(in Patch.P21)}   {V3Str(in Patch.P22)}   {V3Str(in Patch.P23)}   {V3Str(in Patch.P24)}", 
				ShapePatchType.Tri => $"{V3Str(in Patch.P21)}   {V3Str(in Patch.P22)}   {V3Str(in Patch.P23)}", 
				_ => null, 
			};
		}

		public void SetNormalsString(string str)
		{
			if (!string.IsNullOrEmpty(str) && Patch.Type != ShapePatchType.Bicubic)
			{
				string[] strs = str.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				Patch.P21 = StrV3(strs, 0, default(Vector3));
				Patch.P22 = StrV3(strs, 3, default(Vector3));
				Patch.P23 = StrV3(strs, 6, default(Vector3));
				Patch.P24 = StrV3(strs, 9, default(Vector3));
			}
		}

		public string GetColoursString()
		{
			if (UseColourDefault)
			{
				return null;
			}
			if (Patch.Type != ShapePatchType.Tri)
			{
				return $"{Patch.C1.ToHexString()} {Patch.C2.ToHexString()} {Patch.C3.ToHexString()} {Patch.C4.ToHexString()}";
			}
			return $"{Patch.C1.ToHexString()} {Patch.C2.ToHexString()} {Patch.C3.ToHexString()}";
		}

		public void SetColoursString(string str)
		{
			if (string.IsNullOrEmpty(str))
			{
				Patch.C2 = Patch.C1;
				Patch.C3 = Patch.C1;
				Patch.C4 = Patch.C1;
			}
			else
			{
				string[] array = str.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				Patch.C1 = ((array.Length != 0) ? Colour.FromHexString(array[0]) : Patch.C1);
				Patch.C2 = ((array.Length > 1) ? Colour.FromHexString(array[1]) : Patch.C1);
				Patch.C3 = ((array.Length > 2) ? Colour.FromHexString(array[2]) : Patch.C1);
				Patch.C4 = ((array.Length > 3) ? Colour.FromHexString(array[3]) : Patch.C1);
			}
		}

		public string GetTexcoordsString()
		{
			if (Patch.T1 == Vector2.Zero && Patch.T2 == Vector2.UnitX && Patch.T3 == Vector2.UnitY && Patch.T4 == Vector2.One)
			{
				return null;
			}
			if (Patch.Type != ShapePatchType.Tri)
			{
				return $"{V2Str(in Patch.T1)}   {V2Str(in Patch.T2)}   {V2Str(in Patch.T3)}   {V2Str(in Patch.T4)}";
			}
			return $"{V2Str(in Patch.T1)}   {V2Str(in Patch.T2)}   {V2Str(in Patch.T3)}";
		}

		public void SetTexcoordsString(string str)
		{
			if (string.IsNullOrEmpty(str))
			{
				Patch.T1 = Vector2.Zero;
				Patch.T2 = Vector2.UnitX;
				Patch.T3 = Vector2.UnitY;
				Patch.T4 = Vector2.One;
			}
			else
			{
				string[] strs = str.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				Patch.T1 = StrV2(strs, 0, Vector2.Zero);
				Patch.T2 = StrV2(strs, 2, Vector2.UnitX);
				Patch.T3 = StrV2(strs, 4, Vector2.UnitY);
				Patch.T4 = StrV2(strs, 6, Vector2.One);
			}
		}

		public void Read(MetaNodeReader reader)
		{
			Info = reader.ReadString("@Info");
			Patch.C1 = Colour.FromAbgr(reader.ReadUInt32("@Colour", uint.MaxValue));
			Patch.VC = FloatUtil.ParseVector2String(reader.ReadString("@Detail"));
			Hidden = reader.ReadBool("@Hidden");
			SetPointsString(reader.ReadString("Points"));
			SetNormalsString(reader.ReadString("Normals"));
			SetColoursString(reader.ReadString("Colours"));
			SetTexcoordsString(reader.ReadString("Texcoords"));
		}

		public void Write(MetaNodeWriter writer)
		{
			string pointsString = GetPointsString();
			string normalsString = GetNormalsString();
			string coloursString = GetColoursString();
			string texcoordsString = GetTexcoordsString();
			if (Info != null)
			{
				writer.WriteString("@Info", Info);
			}
			if (UseColourDefault)
			{
				writer.WriteString("@Colour", "0x" + Patch.C1.ToHexString());
			}
			if (Patch.VC != default(Vector2))
			{
				writer.WriteString("@Detail", FloatUtil.GetVector2String(Patch.VC));
			}
			if (Hidden)
			{
				writer.WriteBool("@Hidden", Hidden);
			}
			if (pointsString != null)
			{
				writer.WriteString("Points", pointsString);
			}
			if (normalsString != null)
			{
				writer.WriteString("Normals", normalsString);
			}
			if (coloursString != null)
			{
				writer.WriteString("Colours", coloursString);
			}
			if (texcoordsString != null)
			{
				writer.WriteString("Texcoords", texcoordsString);
			}
		}

		public override string ToString()
		{
			if (!string.IsNullOrEmpty(Info))
			{
				return $"{Patch.Type} : {Info}";
			}
			return $"{Patch.Type}";
		}
	}

	public string Name;

	public string Info;

	public float Scale;

	public ColliderDef Collider;

	public Material Material;

	public PatchDef[] Patches;

	private ShapePatch[] ShapePatches;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Info = reader.ReadString("@Info");
		Scale = reader.ReadSingle("@Scale");
		Collider = reader.ReadNode<ColliderDef>("Collider");
		Material = reader.ReadNode<Material>("Material");
		Patches = reader.ReadNodeArray<PatchDef>("Patches");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Info", Info);
		writer.WriteSingle("@Scale", Scale);
		writer.WriteNode("Collider", Collider);
		writer.WriteNode("Material", Material);
		writer.WriteNodeArray("Patches", Patches);
	}

	public ShapePatch[] GetShapePatches()
	{
		if (ShapePatches != null)
		{
			return ShapePatches;
		}
		PatchDef[] patches = Patches;
		if (patches == null)
		{
			return null;
		}
		int num = 0;
		PatchDef[] array = patches;
		for (int i = 0; i < array.Length; i++)
		{
			if (!array[i].Hidden)
			{
				num++;
			}
		}
		if (num == 0)
		{
			return null;
		}
		ShapePatch[] array2 = new ShapePatch[num];
		Vector2 vC = new Vector2(10f, 10f);
		int num2 = 0;
		array = patches;
		for (int i = 0; i < array.Length; i++)
		{
			PatchDef patchDef = array[i];
			if (patchDef.Hidden)
			{
				continue;
			}
			array2[num2] = patchDef.Patch;
			if (array2[num2].Type == ShapePatchType.Bicubic)
			{
				if (array2[num2].VC == default(Vector2))
				{
					array2[num2].VC = vC;
				}
				else
				{
					vC = array2[num2].VC;
				}
			}
			num2++;
		}
		ShapePatches = array2;
		return array2;
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
