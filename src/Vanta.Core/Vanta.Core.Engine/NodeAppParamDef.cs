namespace Vanta.Core.Engine;

public struct NodeAppParamDef
{
	public string Name;

	public BaseFieldType Type;

	public string DefaultString => NodeAppOpInput.GetDefaultString(Type);
}
