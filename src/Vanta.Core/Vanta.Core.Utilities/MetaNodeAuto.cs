using System;
using System.Reflection;
using Vanta.Core.Engine;

namespace Vanta.Core.Utilities;

public abstract class MetaNodeAuto : MetaNode
{
	protected class MetaIgnoreAttribute : Attribute
	{
	}

	public void Read(MetaNodeReader reader)
	{
		Type type = reader.GetType();
		MemberInfo[] members = GetType().GetMembers();
		foreach (MemberInfo memberInfo in members)
		{
			if (memberInfo.IsDefined(typeof(MetaIgnoreAttribute)))
			{
				continue;
			}
			string name = memberInfo.Name;
			PropertyInfo propertyInfo = memberInfo as PropertyInfo;
			FieldInfo fieldInfo = memberInfo as FieldInfo;
			object obj = null;
			Type type2 = fieldInfo?.FieldType ?? propertyInfo?.PropertyType;
			if (!(type2 == null))
			{
				if (type2.IsAssignableTo(typeof(MetaNode)))
				{
					obj = type.GetMethod("ReadNode").MakeGenericMethod(type2)?.Invoke(reader, new object[2] { name, null });
				}
				else if (type2.IsAssignableTo(typeof(MetaNode[])))
				{
					Type elementType = type2.GetElementType();
					obj = type.GetMethod("ReadNodeArray").MakeGenericMethod(elementType)?.Invoke(reader, new object[2] { name, null });
				}
				else if (type2.IsAssignableTo(typeof(MetaNode[][])))
				{
					Type elementType2 = type2.GetElementType().GetElementType();
					obj = type.GetMethod("ReadNodeArrays").MakeGenericMethod(elementType2)?.Invoke(reader, new object[2] { name, null });
				}
				else if (type2.IsEnum)
				{
					obj = type.GetMethod("ReadEnum").MakeGenericMethod(type2)?.Invoke(reader, new object[2] { name, null });
				}
				else if (type2.IsArray)
				{
					Type elementType3 = type2.GetElementType();
					obj = ((!elementType3.IsEnum) ? reader.ReadBasicType(name, type2.Name) : type.GetMethod("ReadEnumArray").MakeGenericMethod(elementType3)?.Invoke(reader, new object[1] { name }));
				}
				else
				{
					obj = reader.ReadBasicType(name, type2.Name);
				}
				if (fieldInfo != null)
				{
					fieldInfo.SetValue(this, obj);
				}
				else if (propertyInfo != null)
				{
					propertyInfo.SetValue(this, obj);
				}
			}
		}
	}

	public void Write(MetaNodeWriter writer)
	{
	}

	public static T Create<T>(DataBag2 bag) where T : MetaNode, new()
	{
		return DataBagMetaNodeReader.GetMetaNode<T>(bag);
	}
}
