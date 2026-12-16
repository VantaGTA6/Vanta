using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Xml;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class XmlMetaNodeReader : MetaNodeReader
{
	public XmlDocument Document;

	public XmlElement RootElement;

	public XmlElement CurrentElement;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static XmlNode GetChild(XmlNode node, string id)
	{
		return node?.SelectSingleNode(id);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static XmlAttribute GetAttribute(XmlNode node, string attribute)
	{
		return node?.Attributes[attribute];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static string GetStringAttribute(XmlNode node, string def = null, string attribute = "value")
	{
		XmlAttribute attribute2 = GetAttribute(node, attribute);
		if (attribute2 == null)
		{
			return def;
		}
		return attribute2.InnerText;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static bool GetBoolAttribute(XmlNode node, bool def = false, string attribute = "value")
	{
		if (bool.TryParse(GetStringAttribute(node, null, attribute), out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static int GetIntAttribute(XmlNode node, int def = 0, string attribute = "value")
	{
		if (int.TryParse(GetStringAttribute(node, null, attribute), out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static long GetLongAttribute(XmlNode node, long def = 0L, string attribute = "value")
	{
		string stringAttribute = GetStringAttribute(node, null, attribute);
		if (stringAttribute != null && stringAttribute.StartsWith("0x"))
		{
			return Convert.ToInt64(stringAttribute.Substring(2), 16);
		}
		if (long.TryParse(stringAttribute, out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static uint GetUIntAttribute(XmlNode node, uint def = 0u, string attribute = "value")
	{
		string stringAttribute = GetStringAttribute(node, null, attribute);
		if (stringAttribute != null && stringAttribute.StartsWith("0x"))
		{
			return Convert.ToUInt32(stringAttribute.Substring(2), 16);
		}
		if (uint.TryParse(stringAttribute, out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static ulong GetULongAttribute(XmlNode node, ulong def = 0uL, string attribute = "value")
	{
		string stringAttribute = GetStringAttribute(node, null, attribute);
		if (stringAttribute != null && stringAttribute.StartsWith("0x"))
		{
			return Convert.ToUInt64(stringAttribute.Substring(2), 16);
		}
		if (ulong.TryParse(stringAttribute, out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static double GetDoubleAttribute(XmlNode node, double def = 0.0, string attribute = "value")
	{
		if (double.TryParse(GetStringAttribute(node, null, attribute), NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
		{
			return result;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static float GetFloatAttribute(XmlNode node, float def = 0f, string attribute = "value")
	{
		if (FloatUtil.TryParse(GetStringAttribute(node, null, attribute), out var f))
		{
			return f;
		}
		return def;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector2 GetVector2Attributes(XmlNode node, Vector2 def = default(Vector2), string x = "x", string y = "y")
	{
		float floatAttribute = GetFloatAttribute(node, def.X, x);
		float floatAttribute2 = GetFloatAttribute(node, def.Y, y);
		return new Vector2(floatAttribute, floatAttribute2);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector3 GetVector3Attributes(XmlNode node, Vector3 def = default(Vector3), string x = "x", string y = "y", string z = "z")
	{
		float floatAttribute = GetFloatAttribute(node, def.X, x);
		float floatAttribute2 = GetFloatAttribute(node, def.Y, y);
		float floatAttribute3 = GetFloatAttribute(node, def.Z, z);
		return new Vector3(floatAttribute, floatAttribute2, floatAttribute3);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static Vector4 GetVector4Attributes(XmlNode node, Vector4 def = default(Vector4), string x = "x", string y = "y", string z = "z", string w = "w")
	{
		float floatAttribute = GetFloatAttribute(node, def.X, x);
		float floatAttribute2 = GetFloatAttribute(node, def.Y, y);
		float floatAttribute3 = GetFloatAttribute(node, def.Z, z);
		float floatAttribute4 = GetFloatAttribute(node, def.W, w);
		return new Vector4(floatAttribute, floatAttribute2, floatAttribute3, floatAttribute4);
	}

	public static XmlMetaNodeReader Create(string xml, string folder = "")
	{
		XmlDocument xmlDocument = Xml.TryLoadXmlDocument(xml);
		XmlElement xmlElement = xmlDocument?.DocumentElement;
		if (xmlElement == null)
		{
			return null;
		}
		return new XmlMetaNodeReader
		{
			Document = xmlDocument,
			RootElement = xmlElement,
			ExternalsFolder = folder
		};
	}

	public static XmlMetaNodeReader Create(byte[] data, string folder = "")
	{
		return Create(TextUtil.GetUTF8Text(data), folder);
	}

	public static T GetMetaNode<T>(string xml, Func<string, T> createFunc = null, string folder = "") where T : MetaNode, new()
	{
		XmlDocument xmlDocument = Xml.TryLoadXmlDocument(xml);
		XmlElement xmlElement = xmlDocument?.DocumentElement;
		if (xmlElement == null)
		{
			return default;
		}
		return new XmlMetaNodeReader
		{
			Document = xmlDocument,
			RootElement = xmlElement,
			ExternalsFolder = folder
		}.ReadNode(xmlElement.Name, createFunc);
	}

	public static void Read<T>(string xml, T n, string folder = "") where T : MetaNode, new()
	{
		XmlMetaNodeReader xmlMetaNodeReader = Create(xml, folder);
		xmlMetaNodeReader?.ReadRoot(xmlMetaNodeReader.RootElement.Name, n);
	}

	public static void Read<T>(byte[] data, T n, string folder = "") where T : MetaNode, new()
	{
		XmlMetaNodeReader xmlMetaNodeReader = Create(data, folder);
		xmlMetaNodeReader?.ReadRoot(xmlMetaNodeReader.RootElement.Name, n);
	}

	public override bool ReadBool(string id, bool def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetBoolAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetBoolAttribute(GetChild(CurrentElement, id), def);
	}

	public override byte ReadByte(string id, byte def)
	{
		return (byte)ReadUInt32(id, def);
	}

	public override sbyte ReadSByte(string id, sbyte def)
	{
		return (sbyte)ReadInt32(id, def);
	}

	public override short ReadInt16(string id, short def)
	{
		return (short)ReadInt32(id, def);
	}

	public override int ReadInt32(string id, int def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetIntAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetIntAttribute(GetChild(CurrentElement, id), def);
	}

	public override long ReadInt64(string id, long def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetLongAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetLongAttribute(GetChild(CurrentElement, id), def);
	}

	public override ushort ReadUInt16(string id, ushort def)
	{
		return (ushort)ReadUInt32(id, def);
	}

	public override uint ReadUInt32(string id, uint def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetUIntAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetUIntAttribute(GetChild(CurrentElement, id), def);
	}

	public override ulong ReadUInt64(string id, ulong def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetULongAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetULongAttribute(GetChild(CurrentElement, id), def);
	}

	public override float ReadSingle(string id, float def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetFloatAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetFloatAttribute(GetChild(CurrentElement, id), def);
	}

	public override double ReadDouble(string id, double def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetDoubleAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetDoubleAttribute(GetChild(CurrentElement, id), def);
	}

	public override string ReadString(string id, string def)
	{
		if (MetaNodeUtil.IsAttribute(id))
		{
			return GetStringAttribute(CurrentElement, def, MetaNodeUtil.GetAttributeName(id));
		}
		return GetChild(CurrentElement, id)?.InnerText ?? def;
	}

	public override Colour ReadColour(string id, in Colour def)
	{
		XmlNode child = GetChild(CurrentElement, id);
		uint uIntAttribute = GetUIntAttribute(child, def.R, "r");
		uint uIntAttribute2 = GetUIntAttribute(child, def.G, "g");
		uint uIntAttribute3 = GetUIntAttribute(child, def.B, "b");
		uint uIntAttribute4 = GetUIntAttribute(child, def.A, "a");
		return new Colour((byte)uIntAttribute, (byte)uIntAttribute2, (byte)uIntAttribute3, (byte)uIntAttribute4);
	}

	public override ColourF ReadColourF(string id, in ColourF def)
	{
		XmlNode child = GetChild(CurrentElement, id);
		float floatAttribute = GetFloatAttribute(child, def.Red, "r");
		float floatAttribute2 = GetFloatAttribute(child, def.Green, "g");
		float floatAttribute3 = GetFloatAttribute(child, def.Blue, "b");
		float floatAttribute4 = GetFloatAttribute(child, def.Alpha, "a");
		return new ColourF(floatAttribute, floatAttribute2, floatAttribute3, floatAttribute4);
	}

	public override Vector2 ReadVector2(string id, in Vector2 def)
	{
		return GetVector2Attributes(GetChild(CurrentElement, id), def);
	}

	public override Vector3 ReadVector3(string id, in Vector3 def)
	{
		return GetVector3Attributes(GetChild(CurrentElement, id), def);
	}

	public override Vector4 ReadVector4(string id, in Vector4 def)
	{
		return GetVector4Attributes(GetChild(CurrentElement, id), def);
	}

	public override Matrix3x4 ReadMatrix3x4(string id, in Matrix3x4 def)
	{
		float[] childRawFloatArray = Xml.GetChildRawFloatArray(CurrentElement, id);
		if (childRawFloatArray != null && childRawFloatArray.Length == 12)
		{
			return new Matrix3x4(childRawFloatArray);
		}
		return def;
	}

	public override Matrix4x4 ReadMatrix4x4(string id, in Matrix4x4 def)
	{
		float[] childRawFloatArray = Xml.GetChildRawFloatArray(CurrentElement, id);
		if (childRawFloatArray != null && childRawFloatArray.Length == 16)
		{
			return Matrix4x4Ext.FromArray(childRawFloatArray);
		}
		return def;
	}

	public override JenkHash ReadJenkHash(string id, in JenkHash def)
	{
		string text = ReadString(id, null);
		if (text == null)
		{
			return def;
		}
		JenkIndex.Ensure(text, "XML");
		return new JenkHash(text);
	}

	public override bool[] ReadBoolArray(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList xmlNodeList = xmlNode.SelectNodes("Item");
		if (xmlNodeList.Count > 0)
		{
			bool[] array = new bool[xmlNodeList.Count];
			for (int i = 0; i < xmlNodeList.Count; i++)
			{
				XmlNode xmlNode2 = xmlNodeList[i];
				if (xmlNode2 != null)
				{
					array[i] = Xml.GetBoolAttribute(xmlNode2);
				}
			}
			return array;
		}
		return Xml.GetChildRawBoolArrayNullable(CurrentElement, id);
	}

	public override byte[] ReadByteArray(string id)
	{
		int childIntAttribute = Xml.GetChildIntAttribute(CurrentElement, id, "base");
		if (childIntAttribute != 0)
		{
			return Xml.GetChildRawByteArrayNullable(CurrentElement, id, childIntAttribute);
		}
		return Xml.GetChildRawByteArrayNullable(CurrentElement, id, 10);
	}

	public override sbyte[] ReadSByteArray(string id)
	{
		return Xml.GetChildRawSByteArrayNullable(CurrentElement, id, 10);
	}

	public override short[] ReadInt16Array(string id)
	{
		return Xml.GetChildRawShortArrayNullable(CurrentElement, id);
	}

	public override int[] ReadInt32Array(string id)
	{
		return Xml.GetChildRawIntArrayNullable(CurrentElement, id);
	}

	public override long[] ReadInt64Array(string id)
	{
		return Xml.GetChildRawLongArrayNullable(CurrentElement, id);
	}

	public override ushort[] ReadUInt16Array(string id)
	{
		return Xml.GetChildRawUshortArrayNullable(CurrentElement, id);
	}

	public override uint[] ReadUInt32Array(string id)
	{
		return Xml.GetChildRawUintArrayNullable(CurrentElement, id);
	}

	public override ulong[] ReadUInt64Array(string id)
	{
		return Xml.GetChildRawUlongArrayNullable(CurrentElement, id);
	}

	public override float[] ReadSingleArray(string id)
	{
		return Xml.GetChildRawFloatArrayNullable(CurrentElement, id);
	}

	public override double[] ReadDoubleArray(string id)
	{
		return Xml.GetChildRawDoubleArrayNullable(CurrentElement, id);
	}

	public override string[] ReadStringArray(string id)
	{
		return Xml.GetChildStringItemArrayNullable(CurrentElement, id);
	}

	public override Colour[] ReadColourArray(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Colour> list = new List<Colour>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				uint uIntAttribute = Xml.GetUIntAttribute(node, "r");
				uint uIntAttribute2 = Xml.GetUIntAttribute(node, "g");
				uint uIntAttribute3 = Xml.GetUIntAttribute(node, "b");
				uint uIntAttribute4 = Xml.GetUIntAttribute(node, "a");
				list.Add(new Colour((byte)uIntAttribute, (byte)uIntAttribute2, (byte)uIntAttribute3, (byte)uIntAttribute4));
			}
		}
		return list.ToArray();
	}

	public override ColourF[] ReadColourFArray(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<ColourF> list = new List<ColourF>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				float floatAttribute = Xml.GetFloatAttribute(node, "r");
				float floatAttribute2 = Xml.GetFloatAttribute(node, "g");
				float floatAttribute3 = Xml.GetFloatAttribute(node, "b");
				float floatAttribute4 = Xml.GetFloatAttribute(node, "a");
				list.Add(new ColourF(floatAttribute, floatAttribute2, floatAttribute3, floatAttribute4));
			}
		}
		return list.ToArray();
	}

	public override Vector2[] ReadVector2Array(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Vector2> list = new List<Vector2>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				list.Add(GetVector2Attributes(node));
			}
		}
		return list.ToArray();
	}

	public override Vector3[] ReadVector3Array(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Vector3> list = new List<Vector3>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				list.Add(GetVector3Attributes(node));
			}
		}
		return list.ToArray();
	}

	public override Vector4[] ReadVector4Array(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Vector4> list = new List<Vector4>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				list.Add(GetVector4Attributes(node));
			}
		}
		return list.ToArray();
	}

	public override Matrix3x4[] ReadMatrix3x4Array(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Matrix3x4> list = new List<Matrix3x4>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				list.Add(new Matrix3x4(Xml.GetRawFloatArray(node)));
			}
		}
		return list.ToArray();
	}

	public override Matrix4x4[] ReadMatrix4x4Array(string id)
	{
		XmlNode xmlNode = CurrentElement.SelectSingleNode(id);
		if (xmlNode == null)
		{
			return null;
		}
		XmlNodeList? xmlNodeList = xmlNode.SelectNodes("Item");
		List<Matrix4x4> list = new List<Matrix4x4>();
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement node)
			{
				list.Add(Matrix4x4Ext.FromArray(Xml.GetRawFloatArray(node)));
			}
		}
		return list.ToArray();
	}

	public override JenkHash[] ReadJenkHashArray(string id)
	{
		string[] array = ReadStringArray(id);
		if (array == null)
		{
			return null;
		}
		JenkHash[] array2 = new JenkHash[array.Length];
		for (int i = 0; i < array2.Length; i++)
		{
			JenkIndex.Ensure(array[i], "XML");
			array2[i] = new JenkHash(array[i]);
		}
		return array2;
	}

	public override T[] ReadStructArray<T>(string id)
	{
		if (!BeginNode(id))
		{
			return null;
		}
		XmlNodeList? xmlNodeList = CurrentElement.SelectNodes("Item");
		List<T> list = new List<T>();
		XmlElement currentElement = CurrentElement;
		foreach (object item in xmlNodeList)
		{
			if (item is XmlElement currentElement2)
			{
				CurrentElement = currentElement2;
				list.Add(ReadStructProc<T>());
			}
		}
		CurrentElement = currentElement;
		EndNode(id);
		return list.ToArray();
	}

	public override T[] ReadNodeArray<T>(string id, Func<string, T> createFunc)
	{
		if (!BeginNode(id))
		{
			return null;
		}
		XmlNodeList? xmlNodeList = CurrentElement.SelectNodes("Item");
		List<T> list = new List<T>();
		XmlElement currentElement = CurrentElement;
		foreach (object item2 in xmlNodeList)
		{
			if (!(item2 is XmlElement xmlElement))
			{
				continue;
			}
			CurrentElement = xmlElement;
			string text = null;
			if (xmlElement.HasAttributes)
			{
				text = ReadString("@type", "");
				if (text == "null")
				{
					list.Add(default);
					continue;
				}
			}
			T item = ((createFunc == null) ? new T() : createFunc(text));
			item.Read(this);
			list.Add(item);
		}
		CurrentElement = currentElement;
		EndNode(id);
		return list.ToArray();
	}

	public override T[][] ReadNodeArrays<T>(string id, Func<string, T> createFunc = null)
	{
		if (!BeginNode(id))
		{
			return null;
		}
		XmlNodeList? xmlNodeList = CurrentElement.SelectNodes("Item");
		List<T> list = new List<T>();
		List<T[]> list2 = new List<T[]>();
		XmlElement currentElement = CurrentElement;
		foreach (object item2 in xmlNodeList)
		{
			if (!(item2 is XmlElement xmlElement))
			{
				continue;
			}
			list.Clear();
			foreach (object item3 in xmlElement.SelectNodes("Item"))
			{
				if (!(item3 is XmlElement xmlElement2))
				{
					continue;
				}
				CurrentElement = xmlElement2;
				string text = null;
				if (xmlElement2.HasAttributes)
				{
					text = ReadString("@type", "");
					if (text == "null")
					{
						list.Add(default);
						continue;
					}
				}
				T item = ((createFunc == null) ? new T() : createFunc(text));
				item.Read(this);
				list.Add(item);
			}
			list2.Add((list.Count > 0) ? list.ToArray() : null);
		}
		CurrentElement = currentElement;
		EndNode(id);
		return list2.ToArray();
	}

	protected override bool BeginNode(string id)
	{
		if (CurrentElement == null)
		{
			CurrentElement = RootElement;
			return true;
		}
		if (CurrentElement.SelectSingleNode(id) is XmlElement currentElement)
		{
			CurrentElement = currentElement;
			return true;
		}
		return false;
	}

	protected override void EndNode(string id)
	{
		if (CurrentElement == RootElement)
		{
			CurrentElement = null;
			return;
		}
		CurrentElement = CurrentElement?.ParentNode as XmlElement;
		if (CurrentElement != null)
		{
			return;
		}
		throw new Exception("XmlMetaNodeReader.EndNode broke!");
	}
}
