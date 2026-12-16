using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public static class Xml
{
	public const string Header = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";

	public static void Indent(StringBuilder sb, int indent)
	{
		for (int i = 0; i < indent; i++)
		{
			sb.Append(" ");
		}
	}

	public static void ErrorXml(StringBuilder sb, int indent, string msg)
	{
		Indent(sb, indent);
		sb.Append("<error>");
		sb.Append(msg);
		sb.Append("</error>");
		sb.AppendLine();
	}

	public static void OpenTag(StringBuilder sb, int indent, string name, bool appendLine = true, string metaName = "")
	{
		Indent(sb, indent);
		sb.Append("<");
		sb.Append(name);
		if (string.IsNullOrWhiteSpace(metaName))
		{
			sb.Append(">");
		}
		else
		{
			sb.Append(" name=\"" + metaName + "\">");
		}
		if (appendLine)
		{
			sb.AppendLine();
		}
	}

	public static void CloseTag(StringBuilder sb, int indent, string name, bool appendLine = true)
	{
		Indent(sb, indent);
		sb.Append("</");
		sb.Append(name);
		sb.Append(">");
		if (appendLine)
		{
			sb.AppendLine();
		}
	}

	public static void ValueTag(StringBuilder sb, int indent, string name, string val, string attr = "value")
	{
		Indent(sb, indent);
		sb.Append("<");
		sb.Append(name);
		sb.Append(" ");
		sb.Append(attr);
		sb.Append("=\"");
		sb.Append(val);
		sb.Append("\" />");
		sb.AppendLine();
	}

	public static void OneLineTag(StringBuilder sb, int indent, string name, string text, string attrstr = "")
	{
		Indent(sb, indent);
		sb.Append("<");
		sb.Append(name);
		sb.Append(attrstr);
		sb.Append(">");
		sb.Append(text);
		sb.Append("</");
		sb.Append(name);
		sb.Append(">");
		sb.AppendLine();
	}

	public static void SelfClosingTag(StringBuilder sb, int indent, string val)
	{
		Indent(sb, indent);
		sb.Append("<");
		sb.Append(val);
		sb.Append(" />");
		sb.AppendLine();
	}

	public static void StringTag(StringBuilder sb, int indent, string name, string text, string attrstr = "")
	{
		if (!string.IsNullOrEmpty(text))
		{
			if (text.EndsWith('\n'))
			{
				OpenTag(sb, indent, name);
				sb.Append(text);
				CloseTag(sb, indent, name);
			}
			else
			{
				OneLineTag(sb, indent, name, text, attrstr);
			}
		}
		else
		{
			SelfClosingTag(sb, indent, name + attrstr);
		}
	}

	public static void WriteRawArrayContent<T>(StringBuilder sb, int ind, T[] arr, Func<T, string> formatter = null, int arrRowSize = 10) where T : struct
	{
		int num = arr?.Length ?? 0;
		for (int i = 0; i < num; i++)
		{
			int num2 = i % arrRowSize;
			if (num2 == 0)
			{
				Indent(sb, ind);
			}
			if (num2 > 0)
			{
				sb.Append(" ");
			}
			string value = ((formatter != null) ? formatter(arr[i]) : arr[i].ToString());
			sb.Append(value);
			bool flag = num2 == arrRowSize - 1;
			bool flag2 = i == num - 1;
			if (flag | flag2)
			{
				sb.AppendLine();
			}
		}
	}

	public static void WriteRawArray<T>(StringBuilder sb, int ind, string name, T[] arr, Func<T, string> formatter = null, int arrRowSize = 10, string attributes = "", bool forcemultiline = false) where T : struct
	{
		int num = arr?.Length ?? 0;
		int indent = ind + 1;
		string text = name + attributes;
		if (num > 0)
		{
			if (num <= arrRowSize && !forcemultiline)
			{
				OpenTag(sb, ind, text, appendLine: false);
				for (int i = 0; i < num; i++)
				{
					if (i > 0)
					{
						sb.Append(" ");
					}
					string value = ((formatter != null) ? formatter(arr[i]) : arr[i].ToString());
					sb.Append(value);
				}
				CloseTag(sb, 0, name);
				return;
			}
			OpenTag(sb, ind, text);
			for (int j = 0; j < num; j++)
			{
				int num2 = j % arrRowSize;
				if (num2 == 0)
				{
					Indent(sb, indent);
				}
				if (num2 > 0)
				{
					sb.Append(" ");
				}
				string value2 = ((formatter != null) ? formatter(arr[j]) : arr[j].ToString());
				sb.Append(value2);
				bool flag = num2 == arrRowSize - 1;
				bool flag2 = j == num - 1;
				if (flag | flag2)
				{
					sb.AppendLine();
				}
			}
			CloseTag(sb, ind, name);
		}
		else
		{
			SelfClosingTag(sb, ind, text);
		}
	}

	public static void WriteItemArray<T>(StringBuilder sb, int ind, string name, T[] arr, Func<T, string> formatter) where T : struct
	{
		int num = arr?.Length ?? 0;
		int indent = ind + 1;
		if (num > 0)
		{
			OpenTag(sb, ind, name);
			for (int i = 0; i < num; i++)
			{
				Indent(sb, indent);
				sb.Append("<Item>");
				sb.Append(formatter(arr[i]));
				sb.AppendLine("</Item>");
			}
			CloseTag(sb, ind, name);
		}
		else
		{
			SelfClosingTag(sb, ind, name);
		}
	}

	public static void WriteHashItemArray(StringBuilder sb, int ind, string name, JenkHash[] arr)
	{
		int num = arr?.Length ?? 0;
		if (num > 0)
		{
			OpenTag(sb, ind, name);
			int indent = ind + 1;
			for (int i = 0; i < num; i++)
			{
				string text = arr[i].ToString();
				StringTag(sb, indent, "Item", text);
			}
			CloseTag(sb, ind, name);
		}
		else
		{
			SelfClosingTag(sb, ind, name);
		}
	}

	public static void WriteStringItemArray(StringBuilder sb, int ind, string name, string[] arr)
	{
		int num = arr?.Length ?? 0;
		if (num > 0)
		{
			OpenTag(sb, ind, name);
			int indent = ind + 1;
			for (int i = 0; i < num; i++)
			{
				string text = arr[i];
				StringTag(sb, indent, "Item", text);
			}
			CloseTag(sb, ind, name);
		}
		else
		{
			SelfClosingTag(sb, ind, name);
		}
	}

	public static string FormatHash(JenkHash h)
	{
		string text = JenkIndex.TryGetString(h);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return h.ToString();
	}

	public static string FormatVector2(Vector2 v)
	{
		return FloatUtil.GetVector2String(v);
	}

	public static string FormatVector3(Vector3 v)
	{
		return FloatUtil.GetVector3String(v);
	}

	public static string FormatVector4(Vector4 v)
	{
		return FloatUtil.GetVector4String(v);
	}

	public static string FormatHexByte(byte b)
	{
		return Convert.ToString(b, 16).ToUpperInvariant().PadLeft(2, '0');
	}

	public static string FormatHexULong(ulong u)
	{
		return "0x" + u.ToString("X").PadLeft(16, '0');
	}

	public static string Escape(string unescaped)
	{
		if (unescaped == null)
		{
			return null;
		}
		XmlElement xmlElement = new XmlDocument().CreateElement("root");
		xmlElement.InnerText = unescaped;
		string innerXml = xmlElement.InnerXml;
		_ = innerXml != unescaped;
		return innerXml;
	}

	public static XmlDocument TryLoadXmlDocument(string xml)
	{
		XmlDocument xmlDocument = new XmlDocument();
		if (!string.IsNullOrEmpty(xml))
		{
			try
			{
				xmlDocument.LoadXml(xml);
			}
			catch
			{
				xml = xml.Trim();
				if (!xml.Substring(0, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>".Length).ToLowerInvariant().StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>".ToLowerInvariant()))
				{
					xml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" + xml;
				}
				if (xml.Contains("<xi:include") && !xml.Contains("xmlns:xi=\"http://www.w3.org/2001/XInclude\""))
				{
					int num = 0;
					num = xml.IndexOf('>', 0);
					if (num != -1)
					{
						num = xml.IndexOf('>', num + 1);
					}
					if (num != -1)
					{
						string text = xml.Substring(0, num);
						string text2 = xml.Substring(num);
						xml = text + " xmlns:xi=\"http://www.w3.org/2001/XInclude\"" + text2;
					}
				}
				try
				{
					xmlDocument.LoadXml(xml);
				}
				catch
				{
					return null;
				}
			}
		}
		return xmlDocument;
	}

	public static string GetStringAttribute(XmlNode node, string attribute = "value")
	{
		return node?.Attributes[attribute]?.InnerText;
	}

	public static char GetCharAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return '\0';
		}
		string text = node.Attributes[attribute]?.InnerText;
		char result = '\0';
		if (!string.IsNullOrEmpty(text))
		{
			result = text[0];
		}
		return result;
	}

	public static bool GetBoolAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return false;
		}
		bool.TryParse(node.Attributes[attribute]?.InnerText, out var result);
		return result;
	}

	public static int GetIntAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0;
		}
		int.TryParse(node.Attributes[attribute]?.InnerText, out var result);
		return result;
	}

	public static long GetLongAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0L;
		}
		string text = node.Attributes[attribute]?.InnerText;
		if (text != null && text.StartsWith("0x"))
		{
			return Convert.ToInt64(text.Substring(2), 16);
		}
		long.TryParse(text, out var result);
		return result;
	}

	public static uint GetUIntAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0u;
		}
		string text = node.Attributes[attribute]?.InnerText;
		if (text != null && text.StartsWith("0x"))
		{
			return Convert.ToUInt32(text.Substring(2), 16);
		}
		uint.TryParse(text, out var result);
		return result;
	}

	public static ulong GetULongAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0uL;
		}
		string text = node.Attributes[attribute]?.InnerText;
		if (text != null && text.StartsWith("0x"))
		{
			return Convert.ToUInt64(text.Substring(2), 16);
		}
		ulong.TryParse(text, out var result);
		return result;
	}

	public static double GetDoubleAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0.0;
		}
		double.TryParse(node.Attributes[attribute]?.InnerText, NumberStyles.Any, CultureInfo.InvariantCulture, out var result);
		return result;
	}

	public static float GetFloatAttribute(XmlNode node, string attribute = "value")
	{
		if (node == null)
		{
			return 0f;
		}
		FloatUtil.TryParse(node.Attributes[attribute]?.InnerText, out var f);
		return f;
	}

	public static Vector2 GetVector2Attributes(XmlNode node, string x = "x", string y = "y")
	{
		float floatAttribute = GetFloatAttribute(node, x);
		float floatAttribute2 = GetFloatAttribute(node, y);
		return new Vector2(floatAttribute, floatAttribute2);
	}

	public static Vector3 GetVector3Attributes(XmlNode node, string x = "x", string y = "y", string z = "z")
	{
		float floatAttribute = GetFloatAttribute(node, x);
		float floatAttribute2 = GetFloatAttribute(node, y);
		float floatAttribute3 = GetFloatAttribute(node, z);
		return new Vector3(floatAttribute, floatAttribute2, floatAttribute3);
	}

	public static Vector4 GetVector4Attributes(XmlNode node, string x = "x", string y = "y", string z = "z", string w = "w")
	{
		float floatAttribute = GetFloatAttribute(node, x);
		float floatAttribute2 = GetFloatAttribute(node, y);
		float floatAttribute3 = GetFloatAttribute(node, z);
		float floatAttribute4 = GetFloatAttribute(node, w);
		return new Vector4(floatAttribute, floatAttribute2, floatAttribute3, floatAttribute4);
	}

	public static string GetChildInnerText(XmlNode node, string name)
	{
		return node?.SelectSingleNode(name)?.InnerText;
	}

	public static bool GetChildBoolInnerText(XmlNode node, string name)
	{
		if (node == null)
		{
			return false;
		}
		bool.TryParse(node.SelectSingleNode(name)?.InnerText, out var result);
		return result;
	}

	public static int GetChildIntInnerText(XmlNode node, string name)
	{
		if (node == null)
		{
			return 0;
		}
		int.TryParse(node.SelectSingleNode(name)?.InnerText, out var result);
		return result;
	}

	public static float GetChildFloatInnerText(XmlNode node, string name)
	{
		if (node == null)
		{
			return 0f;
		}
		FloatUtil.TryParse(node.SelectSingleNode(name)?.InnerText, out var f);
		return f;
	}

	public static T GetChildEnumInnerText<T>(XmlNode node, string name) where T : struct
	{
		if (node == null)
		{
			return new T();
		}
		return GetEnumValue<T>(node.SelectSingleNode(name)?.InnerText);
	}

	public static T GetEnumValue<T>(string val) where T : struct
	{
		if (string.IsNullOrEmpty(val))
		{
			return default;
		}
		Enum.TryParse<T>(val, out var result);
		return result;
	}

	public static bool GetChildBoolAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return false;
		}
		bool.TryParse(node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText, out var result);
		return result;
	}

	public static int GetChildIntAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0;
		}
		int.TryParse(node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText, out var result);
		return result;
	}

	public static long GetChildLongAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0L;
		}
		long.TryParse(node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText, out var result);
		return result;
	}

	public static uint GetChildUIntAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0u;
		}
		string text = node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText;
		if (text != null && text.StartsWith("0x"))
		{
			return Convert.ToUInt32(text.Substring(2), 16);
		}
		uint.TryParse(text, out var result);
		return result;
	}

	public static ulong GetChildULongAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0uL;
		}
		string text = node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText;
		if (text != null && text.StartsWith("0x"))
		{
			return Convert.ToUInt64(text.Substring(2), 16);
		}
		ulong.TryParse(text, out var result);
		return result;
	}

	public static float GetChildFloatAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0f;
		}
		FloatUtil.TryParse(node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText, out var f);
		return f;
	}

	public static double GetChildDoubleAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return 0.0;
		}
		double.TryParse(node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText, NumberStyles.Any, CultureInfo.InvariantCulture, out var result);
		return result;
	}

	public static string GetChildStringAttribute(XmlNode node, string name, string attribute = "value")
	{
		if (node == null)
		{
			return string.Empty;
		}
		return node.SelectSingleNode(name)?.Attributes[attribute]?.InnerText;
	}

	public static Vector2 GetChildVector2Attributes(XmlNode node, string name, string x = "x", string y = "y")
	{
		float childFloatAttribute = GetChildFloatAttribute(node, name, x);
		float childFloatAttribute2 = GetChildFloatAttribute(node, name, y);
		return new Vector2(childFloatAttribute, childFloatAttribute2);
	}

	public static Vector3 GetChildVector3Attributes(XmlNode node, string name, string x = "x", string y = "y", string z = "z")
	{
		float childFloatAttribute = GetChildFloatAttribute(node, name, x);
		float childFloatAttribute2 = GetChildFloatAttribute(node, name, y);
		float childFloatAttribute3 = GetChildFloatAttribute(node, name, z);
		return new Vector3(childFloatAttribute, childFloatAttribute2, childFloatAttribute3);
	}

	public static Vector4 GetChildVector4Attributes(XmlNode node, string name, string x = "x", string y = "y", string z = "z", string w = "w")
	{
		float childFloatAttribute = GetChildFloatAttribute(node, name, x);
		float childFloatAttribute2 = GetChildFloatAttribute(node, name, y);
		float childFloatAttribute3 = GetChildFloatAttribute(node, name, z);
		float childFloatAttribute4 = GetChildFloatAttribute(node, name, w);
		return new Vector4(childFloatAttribute, childFloatAttribute2, childFloatAttribute3, childFloatAttribute4);
	}

	public static XmlElement GetChild(XmlElement element, string name)
	{
		return element.SelectSingleNode(name) as XmlElement;
	}

	public static XmlElement AddChild(XmlDocument doc, XmlNode node, string name)
	{
		XmlElement xmlElement = doc.CreateElement(name);
		node.AppendChild(xmlElement);
		return xmlElement;
	}

	public static XmlElement AddChildWithInnerText(XmlDocument doc, XmlNode node, string name, string innerText)
	{
		XmlElement xmlElement = AddChild(doc, node, name);
		xmlElement.InnerText = innerText;
		return xmlElement;
	}

	public static XmlElement AddChildWithAttribute(XmlDocument doc, XmlNode node, string name, string attributeName, string attributeValue)
	{
		XmlElement xmlElement = AddChild(doc, node, name);
		xmlElement.SetAttribute(attributeName, attributeValue);
		return xmlElement;
	}

	public static byte[] GetRawByteArray(XmlNode node, int fromBase = 16)
	{
		if (node == null)
		{
			return new byte[0];
		}
		List<byte> list = new List<byte>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string value = array[i];
				if (!string.IsNullOrEmpty(value))
				{
					byte item = Convert.ToByte(value, fromBase);
					list.Add(item);
				}
			}
		}
		return list.ToArray();
	}

	public static byte[] GetChildRawByteArray(XmlNode node, string name, int fromBase = 16)
	{
		return GetRawByteArray(node.SelectSingleNode(name), fromBase);
	}

	public static byte[] GetChildRawByteArrayNullable(XmlNode node, string name, int fromBase = 16)
	{
		byte[] rawByteArray = GetRawByteArray(node.SelectSingleNode(name), fromBase);
		if (rawByteArray == null || rawByteArray.Length == 0)
		{
			return null;
		}
		return rawByteArray;
	}

	public static ushort[] GetRawUshortArray(XmlNode node)
	{
		if (node == null)
		{
			return new ushort[0];
		}
		List<ushort> list = new List<ushort>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string text = array[i];
				if (!string.IsNullOrEmpty(text))
				{
					ushort result = 0;
					ushort.TryParse(text, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static ushort[] GetChildRawUshortArray(XmlNode node, string name)
	{
		return GetRawUshortArray(node.SelectSingleNode(name));
	}

	public static ushort[] GetChildRawUshortArrayNullable(XmlNode node, string name)
	{
		ushort[] rawUshortArray = GetRawUshortArray(node.SelectSingleNode(name));
		if (rawUshortArray == null || rawUshortArray.Length == 0)
		{
			return null;
		}
		return rawUshortArray;
	}

	public static uint[] GetRawUintArray(XmlNode node)
	{
		if (node == null)
		{
			return new uint[0];
		}
		List<uint> list = new List<uint>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string text = array[i];
				if (!string.IsNullOrEmpty(text))
				{
					uint result = 0u;
					uint.TryParse(text, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static uint[] GetChildRawUintArray(XmlNode node, string name)
	{
		return GetRawUintArray(node.SelectSingleNode(name));
	}

	public static uint[] GetChildRawUintArrayNullable(XmlNode node, string name)
	{
		uint[] rawUintArray = GetRawUintArray(node.SelectSingleNode(name));
		if (rawUintArray == null || rawUintArray.Length == 0)
		{
			return null;
		}
		return rawUintArray;
	}

	public static ulong[] GetRawUlongArray(XmlNode node)
	{
		if (node == null)
		{
			return new ulong[0];
		}
		List<ulong> list = new List<ulong>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (string.IsNullOrEmpty(array[i]))
			{
				continue;
			}
			string text = array[i];
			if (!string.IsNullOrEmpty(text))
			{
				ulong result = 0uL;
				if (text != null && text.StartsWith("0x"))
				{
					result = Convert.ToUInt64(text.Substring(2), 16);
				}
				else
				{
					ulong.TryParse(text, out result);
				}
				list.Add(result);
			}
		}
		return list.ToArray();
	}

	public static ulong[] GetChildRawUlongArray(XmlNode node, string name)
	{
		return GetRawUlongArray(node.SelectSingleNode(name));
	}

	public static ulong[] GetChildRawUlongArrayNullable(XmlNode node, string name)
	{
		ulong[] rawUlongArray = GetRawUlongArray(node.SelectSingleNode(name));
		if (rawUlongArray == null || rawUlongArray.Length == 0)
		{
			return null;
		}
		return rawUlongArray;
	}

	public static sbyte[] GetRawSByteArray(XmlNode node, int fromBase = 16)
	{
		if (node == null)
		{
			return new sbyte[0];
		}
		List<sbyte> list = new List<sbyte>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string value = array[i];
				if (!string.IsNullOrEmpty(value))
				{
					sbyte item = Convert.ToSByte(value, fromBase);
					list.Add(item);
				}
			}
		}
		return list.ToArray();
	}

	public static sbyte[] GetChildRawSByteArray(XmlNode node, string name, int fromBase = 16)
	{
		return GetRawSByteArray(node.SelectSingleNode(name), fromBase);
	}

	public static sbyte[] GetChildRawSByteArrayNullable(XmlNode node, string name, int fromBase = 16)
	{
		sbyte[] rawSByteArray = GetRawSByteArray(node.SelectSingleNode(name), fromBase);
		if (rawSByteArray == null || rawSByteArray.Length == 0)
		{
			return null;
		}
		return rawSByteArray;
	}

	public static short[] GetRawShortArray(XmlNode node)
	{
		if (node == null)
		{
			return new short[0];
		}
		List<short> list = new List<short>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string text = array[i];
				if (!string.IsNullOrEmpty(text))
				{
					short result = 0;
					short.TryParse(text, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static short[] GetChildRawShortArray(XmlNode node, string name)
	{
		return GetRawShortArray(node.SelectSingleNode(name));
	}

	public static short[] GetChildRawShortArrayNullable(XmlNode node, string name)
	{
		short[] rawShortArray = GetRawShortArray(node.SelectSingleNode(name));
		if (rawShortArray == null || rawShortArray.Length == 0)
		{
			return null;
		}
		return rawShortArray;
	}

	public static int[] GetRawIntArray(XmlNode node)
	{
		if (node == null)
		{
			return new int[0];
		}
		List<int> list = new List<int>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string text = array[i];
				if (!string.IsNullOrEmpty(text))
				{
					int result = 0;
					int.TryParse(text, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static int[] GetChildRawIntArray(XmlNode node, string name)
	{
		return GetRawIntArray(node.SelectSingleNode(name));
	}

	public static int[] GetChildRawIntArrayNullable(XmlNode node, string name)
	{
		int[] rawIntArray = GetRawIntArray(node.SelectSingleNode(name));
		if (rawIntArray == null || rawIntArray.Length == 0)
		{
			return null;
		}
		return rawIntArray;
	}

	public static long[] GetRawLongArray(XmlNode node)
	{
		if (node == null)
		{
			return new long[0];
		}
		List<long> list = new List<long>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string text = array[i];
				if (!string.IsNullOrEmpty(text))
				{
					long result = 0L;
					long.TryParse(text, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static long[] GetChildRawLongArray(XmlNode node, string name)
	{
		return GetRawLongArray(node.SelectSingleNode(name));
	}

	public static long[] GetChildRawLongArrayNullable(XmlNode node, string name)
	{
		long[] rawLongArray = GetRawLongArray(node.SelectSingleNode(name));
		if (rawLongArray == null || rawLongArray.Length == 0)
		{
			return null;
		}
		return rawLongArray;
	}

	public static bool[] GetRawBoolArray(XmlNode node)
	{
		if (node == null)
		{
			return new bool[0];
		}
		List<bool> list = new List<bool>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			if (!string.IsNullOrEmpty(array[i]))
			{
				string value = array[i];
				if (!string.IsNullOrEmpty(value))
				{
					bool result = false;
					bool.TryParse(value, out result);
					list.Add(result);
				}
			}
		}
		return list.ToArray();
	}

	public static bool[] GetChildRawBoolArray(XmlNode node, string name)
	{
		return GetRawBoolArray(node.SelectSingleNode(name));
	}

	public static bool[] GetChildRawBoolArrayNullable(XmlNode node, string name)
	{
		bool[] rawBoolArray = GetRawBoolArray(node.SelectSingleNode(name));
		if (rawBoolArray == null || rawBoolArray.Length == 0)
		{
			return null;
		}
		return rawBoolArray;
	}

	public static double[] GetRawDoubleArray(XmlNode node)
	{
		if (node == null)
		{
			return new double[0];
		}
		List<double> list = new List<double>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i]?.Trim();
			if (!string.IsNullOrEmpty(text))
			{
				double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var result);
				list.Add(result);
			}
		}
		return list.ToArray();
	}

	public static double[] GetChildRawDoubleArray(XmlNode node, string name)
	{
		return GetRawDoubleArray(node.SelectSingleNode(name));
	}

	public static double[] GetChildRawDoubleArrayNullable(XmlNode node, string name)
	{
		double[] rawDoubleArray = GetRawDoubleArray(node.SelectSingleNode(name));
		if (rawDoubleArray == null || rawDoubleArray.Length == 0)
		{
			return null;
		}
		return rawDoubleArray;
	}

	public static float[] GetRawFloatArray(XmlNode node)
	{
		if (node == null)
		{
			return new float[0];
		}
		List<float> list = new List<float>();
		string[] array = Regex.Split(node.InnerText, "[\\s\\r\\n\\t]");
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i]?.Trim();
			if (!string.IsNullOrEmpty(text))
			{
				float item = FloatUtil.Parse(text);
				list.Add(item);
			}
		}
		return list.ToArray();
	}

	public static float[] GetChildRawFloatArray(XmlNode node, string name)
	{
		return GetRawFloatArray(node.SelectSingleNode(name));
	}

	public static float[] GetChildRawFloatArrayNullable(XmlNode node, string name)
	{
		float[] rawFloatArray = GetRawFloatArray(node.SelectSingleNode(name));
		if (rawFloatArray == null || rawFloatArray.Length == 0)
		{
			return null;
		}
		return rawFloatArray;
	}

	public static Vector2[] GetRawVector2Array(XmlNode node)
	{
		if (node == null)
		{
			return new Vector2[0];
		}
		float num = 0f;
		float num2 = 0f;
		List<Vector2> list = new List<Vector2>();
		string[] array = node.InnerText.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i]?.Trim();
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			string[] array2 = text.Split(',');
			int num3 = 0;
			num = 0f;
			num2 = 0f;
			for (int j = 0; j < array2.Length; j++)
			{
				string text2 = array2[j]?.Trim();
				if (!string.IsNullOrEmpty(text2))
				{
					float num4 = FloatUtil.Parse(text2);
					switch (num3)
					{
					case 0:
						num = num4;
						break;
					case 1:
						num2 = num4;
						break;
					}
					num3++;
				}
			}
			if (num3 >= 2)
			{
				Vector2 item = new Vector2(num, num2);
				list.Add(item);
			}
		}
		return list.ToArray();
	}

	public static Vector2[] GetChildRawVector2Array(XmlNode node, string name)
	{
		return GetRawVector2Array(node.SelectSingleNode(name));
	}

	public static Vector3[] GetRawVector3Array(XmlNode node)
	{
		if (node == null)
		{
			return new Vector3[0];
		}
		float num = 0f;
		float num2 = 0f;
		float z = 0f;
		List<Vector3> list = new List<Vector3>();
		string[] array = node.InnerText.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i]?.Trim();
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			string[] array2 = text.Split(',');
			int num3 = 0;
			num = 0f;
			num2 = 0f;
			for (int j = 0; j < array2.Length; j++)
			{
				string text2 = array2[j]?.Trim();
				if (!string.IsNullOrEmpty(text2))
				{
					float num4 = FloatUtil.Parse(text2);
					switch (num3)
					{
					case 0:
						num = num4;
						break;
					case 1:
						num2 = num4;
						break;
					case 2:
						z = num4;
						break;
					}
					num3++;
				}
			}
			if (num3 >= 3)
			{
				Vector3 item = new Vector3(num, num2, z);
				list.Add(item);
			}
		}
		return list.ToArray();
	}

	public static Vector3[] GetChildRawVector3Array(XmlNode node, string name)
	{
		return GetRawVector3Array(node.SelectSingleNode(name));
	}

	public static Vector3[] GetChildRawVector3ArrayNullable(XmlNode node, string name)
	{
		Vector3[] rawVector3Array = GetRawVector3Array(node.SelectSingleNode(name));
		if (rawVector3Array == null || rawVector3Array.Length == 0)
		{
			return null;
		}
		return rawVector3Array;
	}

	public static Vector4[] GetRawVector4Array(XmlNode node)
	{
		if (node == null)
		{
			return new Vector4[0];
		}
		float num = 0f;
		float num2 = 0f;
		float z = 0f;
		float w = 0f;
		List<Vector4> list = new List<Vector4>();
		string[] array = node.InnerText.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i]?.Trim();
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			string[] array2 = text.Split(',');
			int num3 = 0;
			num = 0f;
			num2 = 0f;
			for (int j = 0; j < array2.Length; j++)
			{
				string text2 = array2[j]?.Trim();
				if (!string.IsNullOrEmpty(text2))
				{
					float num4 = FloatUtil.Parse(text2);
					switch (num3)
					{
					case 0:
						num = num4;
						break;
					case 1:
						num2 = num4;
						break;
					case 2:
						z = num4;
						break;
					case 3:
						w = num4;
						break;
					}
					num3++;
				}
			}
			if (num3 >= 4)
			{
				Vector4 item = new Vector4(num, num2, z, w);
				list.Add(item);
			}
		}
		return list.ToArray();
	}

	public static Vector4[] GetChildRawVector4Array(XmlNode node, string name)
	{
		return GetRawVector4Array(node.SelectSingleNode(name));
	}

	public static Vector4[] GetChildRawVector4ArrayNullable(XmlNode node, string name)
	{
		Vector4[] rawVector4Array = GetRawVector4Array(node.SelectSingleNode(name));
		if (rawVector4Array == null || rawVector4Array.Length == 0)
		{
			return null;
		}
		return rawVector4Array;
	}

	public static Matrix4x4 GetMatrix(XmlNode node)
	{
		if (node == null)
		{
			return Matrix4x4.Identity;
		}
		float[] rawFloatArray = GetRawFloatArray(node);
		if (rawFloatArray == null || rawFloatArray.Length != 16)
		{
			return Matrix4x4.Identity;
		}
		return Matrix4x4Ext.FromArray(rawFloatArray);
	}

	public static Matrix4x4 GetChildMatrix(XmlNode node, string name)
	{
		return GetMatrix(node.SelectSingleNode(name));
	}

	public static JenkHash[] GetHashItemArray(XmlNode node)
	{
		XmlNodeList xmlNodeList = node.SelectNodes("Item");
		if (xmlNodeList.Count == 0)
		{
			xmlNodeList = node.SelectNodes("item");
		}
		List<JenkHash> list = new List<JenkHash>();
		foreach (XmlNode item in xmlNodeList)
		{
			if (item is XmlElement xmlElement)
			{
				list.Add(new JenkHash(xmlElement.InnerText));
				JenkIndex.Ensure(xmlElement.InnerText, "XML");
			}
		}
		return list.ToArray();
	}

	public static string[] GetStringItemArray(XmlNode node)
	{
		XmlNodeList xmlNodeList = node.SelectNodes("Item");
		if (xmlNodeList.Count == 0)
		{
			xmlNodeList = node.SelectNodes("item");
		}
		List<string> list = new List<string>();
		foreach (XmlNode item in xmlNodeList)
		{
			if (item is XmlElement xmlElement)
			{
				list.Add(xmlElement.InnerText);
			}
		}
		return list.ToArray();
	}

	public static string[] GetChildStringItemArray(XmlNode node, string name)
	{
		return GetStringItemArray(node.SelectSingleNode(name));
	}

	public static string[] GetChildStringItemArrayNullable(XmlNode node, string name)
	{
		XmlNode xmlNode = node.SelectSingleNode(name);
		if (xmlNode == null)
		{
			return null;
		}
		string[] stringItemArray = GetStringItemArray(xmlNode);
		if (stringItemArray == null || stringItemArray.Length == 0)
		{
			return null;
		}
		return stringItemArray;
	}
}
