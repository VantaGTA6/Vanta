using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class Setting
{
	public string Name;

	public string Info;

	public SettingType Type;

	public bool RequireRestart;

	public bool DebugOnly;

	private ulong ULongValue;

	private ulong ULongDefaultValue;

	private string StringValue;

	private string StringDefaultValue;

	private Vector4 VectorValue;

	private Vector4 VectorDefaultValue;

	private int DropDownIndexValue;

	public string[] DropDownOptions;

	public event EventHandler<Setting> SettingChanged;

	public Setting(string name, string loadedValue)
	{
		Name = name;
		Type = SettingType.String;
		StringValue = loadedValue;
	}

	public Setting(string name, SettingType type, object defaultValue, bool requireRestart, bool debugOnly, string info, string[] options)
	{
		Name = name;
		Info = info;
		Type = type;
		RequireRestart = requireRestart;
		DebugOnly = debugOnly;
		DropDownOptions = options;
		switch (type)
		{
		case SettingType.Int:
			ULongValue = (ULongDefaultValue = (ulong)(int)defaultValue);
			break;
		case SettingType.UInt:
			ULongValue = (ULongDefaultValue = (ulong)defaultValue);
			break;
		case SettingType.Bool:
			ULongValue = (ULongDefaultValue = (((bool)defaultValue) ? 1uL : 0uL));
			break;
		case SettingType.Long:
			ULongValue = (ULongDefaultValue = (ulong)(long)defaultValue);
			break;
		case SettingType.ULong:
			ULongValue = (ULongDefaultValue = (ulong)defaultValue);
			break;
		case SettingType.Float:
			VectorValue = (VectorDefaultValue = new Vector4((float)defaultValue));
			break;
		case SettingType.String:
			StringValue = (StringDefaultValue = (string)defaultValue);
			break;
		case SettingType.Vector2:
			VectorValue = (VectorDefaultValue = new Vector4((Vector2)defaultValue, 0f, 0f));
			break;
		case SettingType.Vector3:
			VectorValue = (VectorDefaultValue = new Vector4((Vector3)defaultValue, 0f));
			break;
		case SettingType.Vector4:
			VectorValue = (VectorDefaultValue = (Vector4)defaultValue);
			break;
		}
	}

	public void Reset()
	{
		ULongValue = ULongDefaultValue;
		StringValue = StringDefaultValue;
		VectorValue = VectorDefaultValue;
		RaiseChangedEvent();
	}

	public bool Parse(string s)
	{
		switch (Type)
		{
		case SettingType.Int:
		{
			if (int.TryParse(s, out var result4))
			{
				Set(result4);
				return true;
			}
			return false;
		}
		case SettingType.UInt:
		{
			if (uint.TryParse(s, out var result2))
			{
				Set(result2);
				return true;
			}
			return false;
		}
		case SettingType.Bool:
		{
			if (bool.TryParse(s, out var result5))
			{
				Set(result5);
				return true;
			}
			return false;
		}
		case SettingType.Long:
		{
			if (long.TryParse(s, out var result))
			{
				Set(result);
				return true;
			}
			return false;
		}
		case SettingType.ULong:
		{
			if (ulong.TryParse(s, out var result3))
			{
				Set(result3);
				return true;
			}
			return false;
		}
		case SettingType.Float:
		{
			if (FloatUtil.TryParse(s, out var f))
			{
				Set(f);
				return true;
			}
			return false;
		}
		case SettingType.String:
			Set(s);
			return true;
		case SettingType.Vector2:
			Set(FloatUtil.ParseVector2String(s));
			return true;
		case SettingType.Vector3:
			Set(FloatUtil.ParseVector3String(s));
			return true;
		case SettingType.Vector4:
			Set(FloatUtil.ParseVector4String(s));
			return true;
		default:
			return false;
		}
	}

	public void Set(object value)
	{
		switch (Type)
		{
		case SettingType.Int:
			Set((int)value);
			break;
		case SettingType.UInt:
			Set((uint)value);
			break;
		case SettingType.Bool:
			Set((bool)value);
			break;
		case SettingType.Long:
			Set((long)value);
			break;
		case SettingType.ULong:
			Set((ulong)value);
			break;
		case SettingType.Float:
			Set((float)value);
			break;
		case SettingType.String:
			Set((string)value);
			break;
		case SettingType.Vector2:
			Set((Vector2)value);
			break;
		case SettingType.Vector3:
			Set((Vector3)value);
			break;
		case SettingType.Vector4:
			Set((Vector4)value);
			break;
		}
	}

	public void Set(int value)
	{
		ULongValue = (ulong)value;
		RaiseChangedEvent();
	}

	public void Set(uint value)
	{
		ULongValue = value;
		RaiseChangedEvent();
	}

	public void Set(bool value)
	{
		ULongValue = (value ? 1uL : 0uL);
		RaiseChangedEvent();
	}

	public void Set(long value)
	{
		ULongValue = (ulong)value;
		RaiseChangedEvent();
	}

	public void Set(ulong value)
	{
		ULongValue = value;
		RaiseChangedEvent();
	}

	public void Set(float value)
	{
		VectorValue = new Vector4(value);
		RaiseChangedEvent();
	}

	public void Set(string value)
	{
		StringValue = value;
		if (DropDownOptions != null)
		{
			bool flag = false;
			for (int i = 0; i < DropDownOptions.Length; i++)
			{
				if (string.Equals(DropDownOptions[i], value, StringComparison.OrdinalIgnoreCase))
				{
					DropDownIndexValue = i;
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				DropDownIndexValue = 0;
			}
		}
		else
		{
			DropDownIndexValue = 0;
		}
		RaiseChangedEvent();
	}

	public void Set(Vector2 value)
	{
		VectorValue = new Vector4(value, 0f, 0f);
		RaiseChangedEvent();
	}

	public void Set(Vector3 value)
	{
		VectorValue = new Vector4(value, 0f);
		RaiseChangedEvent();
	}

	public void Set(Vector4 value)
	{
		VectorValue = value;
		RaiseChangedEvent();
	}

	public void SetEnum<T>(T value) where T : struct
	{
		Set(value.ToString());
	}

	public object Get()
	{
		return Type switch
		{
			SettingType.Int => (object)GetInt(), 
			SettingType.UInt => GetUInt(), 
			SettingType.Bool => GetBool(), 
			SettingType.Long => GetLong(), 
			SettingType.ULong => GetULong(), 
			SettingType.Float => GetFloat(), 
			SettingType.String => GetString(), 
			SettingType.Vector2 => GetVector2(), 
			SettingType.Vector3 => GetVector3(), 
			SettingType.Vector4 => GetVector4(), 
			_ => null, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetInt()
	{
		return (int)ULongValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public uint GetUInt()
	{
		return (uint)ULongValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool GetBool()
	{
		return ULongValue != 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public long GetLong()
	{
		return (long)ULongValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ulong GetULong()
	{
		return ULongValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetFloat()
	{
		return VectorValue.X;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public string GetString()
	{
		return StringValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2 GetVector2()
	{
		return new Vector2(VectorValue.X, VectorValue.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 GetVector3()
	{
		return VectorValue.XYZ();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 GetVector4()
	{
		return VectorValue;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public T GetEnum<T>(in T defaultVal = default(T)) where T : struct
	{
		if (Enum.TryParse<T>(GetString(), out var result))
		{
			return result;
		}
		return defaultVal;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetDropdownIndex()
	{
		return DropDownIndexValue;
	}

	public override string ToString()
	{
		return Type switch
		{
			SettingType.Int => GetInt().ToString(), 
			SettingType.UInt => GetUInt().ToString(), 
			SettingType.Bool => GetBool().ToString(), 
			SettingType.Long => GetLong().ToString(), 
			SettingType.ULong => GetULong().ToString(), 
			SettingType.Float => FloatUtil.ToString(GetFloat()), 
			SettingType.String => GetString().ToString(), 
			SettingType.Vector2 => FloatUtil.GetVector2String(GetVector2()), 
			SettingType.Vector3 => FloatUtil.GetVector3String(GetVector3()), 
			SettingType.Vector4 => FloatUtil.GetVector4String(GetVector4()), 
			_ => base.ToString(), 
		};
	}

	private void RaiseChangedEvent()
	{
		if (SettingChanged != null)
		{
			SettingChanged(this, this);
		}
	}

	public static string Get(string name)
	{
		if (Settings.AllSettings.TryGetValue(name?.ToLowerInvariant(), out var value))
		{
			return value.ToString();
		}
		return null;
	}

	public static void Set(string name, string value)
	{
		if (Settings.AllSettings.TryGetValue(name?.ToLowerInvariant(), out var value2))
		{
			value2.Parse(value);
		}
	}
}
