using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using SharpDX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderVarBuffer
{
	public string Name;

	public Dictionary<string, ShaderVar> Vars = new Dictionary<string, ShaderVar>();

	public int Size;

	public byte[] Data;

	public SharpDX.Direct3D11.Buffer Buffer;

	public bool IsShared;

	public bool IsDirty;

	public bool IsCached;

	private DataSchemaClass CachedClass;

	public ShaderVar this[string name]
	{
		get
		{
			if (Vars.TryGetValue(name, out var value))
			{
				return value;
			}
			return null;
		}
	}

	public ShaderVarBuffer()
	{
	}

	public ShaderVarBuffer(params ShaderVar[] vars)
	{
		if (vars != null)
		{
			Init(calcOffsets: false, vars);
		}
	}

	public ShaderVarBuffer(bool calcOffsets, params ShaderVar[] vars)
	{
		if (vars != null)
		{
			Init(calcOffsets, vars);
		}
	}

	public void Init(bool calcOffsets, params ShaderVar[] vars)
	{
		int num = 0;
		foreach (ShaderVar shaderVar in vars)
		{
			Vars[shaderVar.Name] = shaderVar;
			shaderVar.Owner = this;
			if (calcOffsets)
			{
				shaderVar.Offset = num;
				num += shaderVar.Length;
			}
		}
		Size = CalcSize();
		if (!IsCached)
		{
			Data = new byte[Size];
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Create(Device d)
	{
		if (!IsCached)
		{
			Buffer = new SharpDX.Direct3D11.Buffer(d, Size, ResourceUsage.Dynamic, BindFlags.ConstantBuffer, CpuAccessFlags.Write, ResourceOptionFlags.None, 0);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Dispose()
	{
		if (!IsCached && Buffer != null)
		{
			Buffer.Dispose();
		}
		Buffer = null;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Update(DeviceContext c)
	{
		if (!IsCached)
		{
			DataBox dataBox = c.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None);
			Marshal.Copy(Data, 0, dataBox.DataPointer, Data.Length);
			c.UnmapSubresource(Buffer, 0);
			IsDirty = false;
		}
	}

	public DataSchemaClass GetDataSchemaClass()
	{
		if (CachedClass != null)
		{
			return CachedClass;
		}
		DataSchemaClass dataSchemaClass = new DataSchemaClass();
		dataSchemaClass.Name = new JenkHash(Name);
		JenkIndex.Ensure(Name, "Shader");
		List<DataSchemaField> list = new List<DataSchemaField>();
		foreach (KeyValuePair<string, ShaderVar> var in Vars)
		{
			JenkIndex.Ensure(var.Key, "Shader");
			ShaderVar value = var.Value;
			DataSchemaField dataSchemaField = new DataSchemaField();
			dataSchemaField.Name = new JenkHash(var.Key);
			dataSchemaField.Offset = value.Offset;
			dataSchemaField.DataType = ShaderVarTypes.GetDataBagType(value.Type);
			dataSchemaField.ArrayType = ShaderVarTypes.GetDataBagArrayType(value.Type);
			dataSchemaField.ArraySize = ShaderVarTypes.GetDataBagArraySize(value.Type, (uint)value.Count);
			list.Add(dataSchemaField);
		}
		dataSchemaClass.Fields = list.ToArray();
		dataSchemaClass.DataSize = (uint)Size;
		dataSchemaClass.BuildFieldsLookup(null);
		CachedClass = dataSchemaClass;
		return dataSchemaClass;
	}

	public DataBag2 GetDataBag()
	{
		return new DataBag2(GetDataSchemaClass());
	}

	public int CalcSize()
	{
		int num = 0;
		foreach (KeyValuePair<string, ShaderVar> var in Vars)
		{
			num = Math.Max(num, var.Value.Offset + var.Value.Length);
		}
		return num;
	}
}
