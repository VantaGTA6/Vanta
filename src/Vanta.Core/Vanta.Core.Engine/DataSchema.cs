using System.Collections.Generic;
using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataSchema
{
	public Dictionary<uint, DataSchemaClass> Classes;

	public Dictionary<uint, DataSchemaEnum> Enums;

	public virtual void BuildLookups(DataSchemaClass[] classes, DataSchemaEnum[] enums)
	{
		if (classes != null)
		{
			Classes = new Dictionary<uint, DataSchemaClass>();
			foreach (DataSchemaClass dataSchemaClass in classes)
			{
				dataSchemaClass.BuildFieldsLookup(this);
				Classes[dataSchemaClass.Name] = dataSchemaClass;
			}
		}
		if (enums != null)
		{
			Enums = new Dictionary<uint, DataSchemaEnum>();
			foreach (DataSchemaEnum dataSchemaEnum in enums)
			{
				Enums[dataSchemaEnum.Name] = dataSchemaEnum;
			}
		}
	}

	public virtual DataSchemaClass GetClass(string name)
	{
		return GetClass(JenkHash.GenHash(name));
	}

	public virtual DataSchemaEnum GetEnum(string name)
	{
		return GetEnum(JenkHash.GenHash(name));
	}

	public DataSchemaClass GetClass(JenkHash name)
	{
		if (Classes != null && Classes.TryGetValue(name, out var value))
		{
			return value;
		}
		return null;
	}

	public DataSchemaEnum GetEnum(JenkHash name)
	{
		if (Enums != null && Enums.TryGetValue(name, out var value))
		{
			return value;
		}
		return null;
	}

	public DataBag2 CreateInstance(JenkHash className)
	{
		DataSchemaClass dataSchemaClass = GetClass(className);
		if (dataSchemaClass == null)
		{
			return null;
		}
		return new DataBag2(dataSchemaClass);
	}
}
