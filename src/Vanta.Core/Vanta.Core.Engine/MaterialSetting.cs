using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct MaterialSetting : MetaNode
{
	public string Name;

	public string Enum;

	public string ParamDef;

	public bool Optional;

	public JenkHash ShaderInput;

	public BaseValue Value;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Enum = reader.ReadString("@Enum");
		ParamDef = reader.ReadString("@ParamDef");
		Optional = reader.ReadBool("@Optional");
		ShaderInput = reader.ReadJenkHash("@ShaderInput", default(JenkHash));
		Value.Read(reader);
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Enum", Enum);
		writer.WriteString("@ParamDef", ParamDef);
		writer.WriteBool("@Optional", Optional);
		writer.WriteJenkHash("@ShaderInput", in ShaderInput);
		Value.Write(writer);
	}

	public override string ToString()
	{
		if (string.IsNullOrEmpty(Enum))
		{
			return $"{Name} : {Value}";
		}
		return $"{Name} : {Enum} : {Value}";
	}
}
