using System;
using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class DataBag2ValuePropertyDescriptor : PropertyDescriptor
{
	private DataBag2 Bag;

	private JenkHash Key;

	public override Type ComponentType => Bag.GetType();

	public override bool IsReadOnly => false;

	public override Type PropertyType => Bag.Get(Key)?.GetType() ?? typeof(string);

	public DataBag2ValuePropertyDescriptor(DataBag2 bag, JenkHash key)
		: base(key.ToString(), null)
	{
		Bag = bag;
		Key = key;
	}

	public override bool CanResetValue(object component)
	{
		return true;
	}

	public override object GetValue(object component)
	{
		return Bag.Get(Key) ?? "";
	}

	public override void ResetValue(object component)
	{
	}

	public override void SetValue(object component, object value)
	{
		Bag.Set(Key, value);
	}

	public override bool ShouldSerializeValue(object component)
	{
		return true;
	}
}
