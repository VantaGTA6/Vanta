using System;
using System.ComponentModel;

namespace Vanta.Forms.Controls.FCTB;

internal class FCTBDescriptionProvider : TypeDescriptionProvider
{
	public FCTBDescriptionProvider(Type type)
		: base(GetDefaultTypeProvider(type))
	{
	}

	private static TypeDescriptionProvider GetDefaultTypeProvider(Type type)
	{
		return TypeDescriptor.GetProvider(type);
	}

	public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object instance)
	{
		return new FCTBTypeDescriptor(base.GetTypeDescriptor(objectType, instance), instance);
	}
}
