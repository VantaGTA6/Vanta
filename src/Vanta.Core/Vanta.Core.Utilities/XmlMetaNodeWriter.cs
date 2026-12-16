using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class XmlMetaNodeWriter : MetaNodeWriter
{
	private struct WriteContext
	{
		public int Indent;

		public int Indent2;

		public string IndentStr2;

		public string ID;

		public StringBuilder Attributes;

		public StringBuilder Elements;
	}

	private string CurrentXml;

	private WriteContext Context;

	private Stack<WriteContext> ContextStack = new Stack<WriteContext>();

	private Stack<StringBuilder> BuilderPool = new Stack<StringBuilder>();

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private StringBuilder GetBuilder()
	{
		if (BuilderPool.TryPop(out var result))
		{
			return result;
		}
		return new StringBuilder();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void ReturnBuilder(StringBuilder sb)
	{
		if (sb != null)
		{
			sb.Clear();
			BuilderPool.Push(sb);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteAttribute(string id, string v)
	{
		StringBuilder attributes = Context.Attributes;
		if (attributes != null)
		{
			StringBuilder stringBuilder = attributes;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(MetaNodeUtil.GetAttributeName(id));
			handler.AppendLiteral("=\"");
			handler.AppendFormatted(v);
			handler.AppendLiteral("\"");
			stringBuilder.Append(ref handler);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteElement(string e, bool indent = true, bool newline = true)
	{
		if (Context.Elements != null)
		{
			if (indent)
			{
				Context.Elements.Append(Context.IndentStr2);
			}
			Context.Elements.Append(e);
			if (newline)
			{
				Context.Elements.AppendLine();
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteText(string id, string text)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			WriteAttribute(id, text);
		}
		else if (Context.Elements != null)
		{
			Xml.StringTag(Context.Elements, Context.Indent2, id, text);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteValue(string id, string v)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			WriteAttribute(id, v);
		}
		else if (Context.Elements != null)
		{
			Xml.ValueTag(Context.Elements, Context.Indent2, id, v);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteArray<T>(string id, T[] arr, Func<T, string> formatter = null, int arrRowSize = 10, string attributes = "", bool forcemultiline = false) where T : struct
	{
		if (arr != null && Context.Elements != null)
		{
			Xml.WriteRawArray(Context.Elements, Context.Indent2, id, arr, formatter, arrRowSize, attributes, forcemultiline);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void WriteStrings(string id, string[] arr)
	{
		if (arr != null && Context.Elements != null)
		{
			Xml.WriteStringItemArray(Context.Elements, Context.Indent2, id, arr);
		}
	}

	public static string GetXml<T>(string id, T n, string folder = "") where T : MetaNode, new()
	{
		XmlMetaNodeWriter xmlMetaNodeWriter = new XmlMetaNodeWriter();
		xmlMetaNodeWriter.ExternalsFolder = folder;
		xmlMetaNodeWriter.WriteNode(id, n);
		string currentXml = xmlMetaNodeWriter.CurrentXml;
		return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + Environment.NewLine + (currentXml ?? ("<" + id + " />"));
	}

	public static string GetXml<T>(string id, T[] arr, string folder = "") where T : MetaNode, new()
	{
		XmlMetaNodeWriter xmlMetaNodeWriter = new XmlMetaNodeWriter();
		xmlMetaNodeWriter.ExternalsFolder = folder;
		xmlMetaNodeWriter.WriteNodeArray(id, arr);
		string currentXml = xmlMetaNodeWriter.CurrentXml;
		return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + Environment.NewLine + (currentXml ?? ("<" + id + " />"));
	}

	public static byte[] GetBytes<T>(string id, T n, string folder = "") where T : MetaNode, new()
	{
		string xml = GetXml(id, n, folder);
		return Encoding.UTF8.GetBytes(xml);
	}

	public override void WriteBool(string id, bool v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteByte(string id, byte v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteSByte(string id, sbyte v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteInt16(string id, short v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteInt32(string id, int v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteInt64(string id, long v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteUInt16(string id, ushort v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteUInt32(string id, uint v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteUInt64(string id, ulong v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteSingle(string id, float v)
	{
		WriteValue(id, FloatUtil.ToString(v));
	}

	public override void WriteDouble(string id, double v)
	{
		WriteValue(id, v.ToString(CultureInfo.InvariantCulture));
	}

	public override void WriteString(string id, string v)
	{
		WriteText(id, v);
	}

	public override void WriteColour(string id, in Colour v)
	{
		WriteElement($"<{id} r=\"{v.R}\" g=\"{v.G}\" b=\"{v.B}\" a=\"{v.A}\" />");
	}

	public override void WriteColourF(string id, in ColourF v)
	{
		WriteElement($"<{id} r=\"{FloatUtil.ToString(v.Red)}\" g=\"{FloatUtil.ToString(v.Green)}\" b=\"{FloatUtil.ToString(v.Blue)}\" a=\"{FloatUtil.ToString(v.Alpha)}\" />");
	}

	public override void WriteVector2(string id, in Vector2 v)
	{
		WriteElement($"<{id} x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" />");
	}

	public override void WriteVector3(string id, in Vector3 v)
	{
		WriteElement($"<{id} x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" z=\"{FloatUtil.ToString(v.Z)}\" />");
	}

	public override void WriteVector4(string id, in Vector4 v)
	{
		WriteElement($"<{id} x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" z=\"{FloatUtil.ToString(v.Z)}\" w=\"{FloatUtil.ToString(v.W)}\" />");
	}

	public override void WriteMatrix3x4(string id, in Matrix3x4 v)
	{
		WriteArray(id, v.ToArray(), FloatUtil.ToString, 4);
	}

	public override void WriteMatrix4x4(string id, in Matrix4x4 v)
	{
		WriteArray(id, v.ToArray(), FloatUtil.ToString, 4);
	}

	public override void WriteJenkHash(string id, in JenkHash v)
	{
		WriteText(id, v.ToString());
	}

	public override void WriteBoolArray(string id, bool[] v)
	{
		WriteArray(id, v, null, 16);
	}

	public override void WriteByteArray(string id, byte[] v)
	{
		if (v != null && v.Length <= 10)
		{
			WriteArray(id, v);
		}
		else
		{
			WriteArray(id, v, Xml.FormatHexByte, 16, " base=\"16\"");
		}
	}

	public override void WriteSByteArray(string id, sbyte[] v)
	{
		WriteArray(id, v, null, 16);
	}

	public override void WriteInt16Array(string id, short[] v)
	{
		WriteArray(id, v);
	}

	public override void WriteInt32Array(string id, int[] v)
	{
		WriteArray(id, v);
	}

	public override void WriteInt64Array(string id, long[] v)
	{
		WriteArray(id, v, null, 1);
	}

	public override void WriteUInt16Array(string id, ushort[] v)
	{
		WriteArray(id, v);
	}

	public override void WriteUInt32Array(string id, uint[] v)
	{
		WriteArray(id, v);
	}

	public override void WriteUInt64Array(string id, ulong[] v)
	{
		WriteArray(id, v, Xml.FormatHexULong, 1);
	}

	public override void WriteSingleArray(string id, float[] v)
	{
		WriteArray(id, v, FloatUtil.ToString);
	}

	public override void WriteDoubleArray(string id, double[] v)
	{
		WriteArray(id, v);
	}

	public override void WriteStringArray(string id, string[] v)
	{
		WriteStrings(id, v);
	}

	public override void WriteColourArray(string id, Colour[] arr)
	{
		WriteArray(id, arr, (Colour v) => $"<Item r=\"{v.R}\" g=\"{v.G}\" b=\"{v.B}\" a=\"{v.A}\" />", 1, "", forcemultiline: true);
	}

	public override void WriteColourFArray(string id, ColourF[] arr)
	{
		WriteArray(id, arr, (ColourF v) => $"<Item r=\"{FloatUtil.ToString(v.Red)}\" g=\"{FloatUtil.ToString(v.Green)}\" b=\"{FloatUtil.ToString(v.Blue)}\" a=\"{FloatUtil.ToString(v.Alpha)}\" />", 1, "", forcemultiline: true);
	}

	public override void WriteVector2Array(string id, Vector2[] arr)
	{
		WriteArray(id, arr, (Vector2 v) => $"<Item x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" />", 1, "", forcemultiline: true);
	}

	public override void WriteVector3Array(string id, Vector3[] arr)
	{
		WriteArray(id, arr, (Vector3 v) => $"<Item x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" z=\"{FloatUtil.ToString(v.Z)}\" />", 1, "", forcemultiline: true);
	}

	public override void WriteVector4Array(string id, Vector4[] arr)
	{
		WriteArray(id, arr, (Vector4 v) => $"<Item x=\"{FloatUtil.ToString(v.X)}\" y=\"{FloatUtil.ToString(v.Y)}\" z=\"{FloatUtil.ToString(v.Z)}\" w=\"{FloatUtil.ToString(v.W)}\" />", 1, "", forcemultiline: true);
	}

	public override void WriteMatrix3x4Array(string id, Matrix3x4[] arr)
	{
		WriteArray(id, arr, (Matrix3x4 v) => "<Item>" + string.Join(' ', FloatUtil.ToStrings(v.ToArray())) + "</Item>", 1, "", forcemultiline: true);
	}

	public override void WriteMatrix4x4Array(string id, Matrix4x4[] arr)
	{
		WriteArray(id, arr, (Matrix4x4 v) => "<Item>" + string.Join(' ', FloatUtil.ToStrings(v.ToArray())) + "</Item>", 1, "", forcemultiline: true);
	}

	public override void WriteJenkHashArray(string id, JenkHash[] arr)
	{
		string[] array = ((arr == null) ? null : new string[arr.Length]);
		int num = arr?.Length ?? 0;
		for (int i = 0; i < num; i++)
		{
			array[i] = arr[i].ToString();
		}
		WriteStrings(id, array);
	}

	public override void WriteStructArray<T>(string id, T[] v)
	{
		if (v == null)
		{
			return;
		}
		if (v.Length == 0)
		{
			WriteElement("<" + id + " />");
			return;
		}
		BeginNode(id);
		for (int i = 0; i < v.Length; i++)
		{
			T v2 = v[i];
			WriteStruct("Item", in v2);
		}
		EndNode(id);
	}

	public override void WriteNodeArray<T>(string id, T[] v, Func<T, string> typeFunc = null, bool indexAttrs = false)
	{
		if (v == null)
		{
			return;
		}
		if (v.Length == 0)
		{
			WriteElement("<" + id + " />");
			return;
		}
		BeginNode(id);
		MetaNode currentNode = CurrentNode;
		for (int i = 0; i < v.Length; i++)
		{
			T val = v[i];
			if (val == null)
			{
				WriteElement("<Item type=\"null\" />");
				continue;
			}
			CurrentNode = val;
			BeginNode("Item");
			if (indexAttrs)
			{
				WriteInt32("@i", i);
			}
			if (typeFunc != null)
			{
				string v2 = typeFunc(val);
				WriteString("@type", v2);
			}
			val.Write(this);
			EndNode("Item");
		}
		CurrentNode = currentNode;
		EndNode(id);
	}

	public override void WriteNodeArrays<T>(string id, T[][] v, Func<T, string> typeFunc = null, bool indexAttrs = false)
	{
		if (v == null)
		{
			return;
		}
		if (v.Length == 0)
		{
			WriteElement("<" + id + " />");
			return;
		}
		BeginNode(id);
		MetaNode currentNode = CurrentNode;
		for (int i = 0; i < v.Length; i++)
		{
			T[] array = v[i];
			if (array == null || array.Length == 0)
			{
				WriteElement("<Item />");
				continue;
			}
			BeginNode("Item");
			if (indexAttrs)
			{
				WriteInt32("@i", i);
			}
			for (int j = 0; j < array.Length; j++)
			{
				T val = array[j];
				if (val == null)
				{
					WriteElement("<Item type=\"null\" />");
					continue;
				}
				CurrentNode = val;
				BeginNode("Item");
				if (indexAttrs)
				{
					WriteInt32("@i", j);
				}
				if (typeFunc != null)
				{
					string v2 = typeFunc(val);
					WriteString("@type", v2);
				}
				val.Write(this);
				EndNode("Item");
			}
			EndNode("Item");
		}
		CurrentNode = currentNode;
		EndNode(id);
	}

	protected override void BeginNode(string id)
	{
		int count = ContextStack.Count;
		ContextStack.Push(Context);
		Context = new WriteContext
		{
			Indent = count,
			Indent2 = count + 1,
			IndentStr2 = new string(' ', count + 1),
			ID = id,
			Attributes = GetBuilder(),
			Elements = GetBuilder()
		};
	}

	protected override void EndNode(string id)
	{
		string value = Context.Attributes?.ToString() ?? "";
		string value2 = Context.Elements?.ToString() ?? "";
		ReturnBuilder(Context.Attributes);
		ReturnBuilder(Context.Elements);
		if (!ContextStack.TryPop(out Context))
		{
			throw new Exception("XmlMetaNodeWriter.EndNode broke!");
		}
		string indentStr = Context.IndentStr2;
		WriteElement(CurrentXml = (string.IsNullOrEmpty(value2) ? $"{indentStr}<{id}{value} />{Environment.NewLine}" : $"{indentStr}<{id}{value}>{Environment.NewLine}{value2}{indentStr}</{id}>{Environment.NewLine}"), indent: false, newline: false);
	}
}
