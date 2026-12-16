using System;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct MaterialTexture : MetaNode
{
	public string Name;

	public int Index;

	public int Group;

	public string Value;

	public TextureCreateFunc CreateFunc;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Index = reader.ReadInt32("@Index");
		Group = reader.ReadInt32("@Group");
		Value = reader.ReadString("@Value");
		CreateFunc = reader.ReadNode<TextureCreateFunc>("CreateFunc");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteInt32("@Index", Index);
		writer.WriteInt32("@Group", Group);
		writer.WriteString("@Value", Value);
		writer.WriteNode("CreateFunc", CreateFunc);
	}

	public Texture Instantiate(in ContentInstParams instParams)
	{
		Texture value = CreateFunc?.Texture;
		if (value == null)
		{
			value = CreateFunc?.Instantiate(in instParams);
		}
		if (value == null)
		{
			instParams.TexDict?.TryGetValue(Value ?? "", out value);
		}
		return value;
	}

	public int GetRequiredTextureCount(Material baseMat)
	{
		int index = Index;
		if (index < 0)
		{
			return 0;
		}
		MaterialTexture[] array = baseMat?.Textures;
		if (array == null)
		{
			return index + 1;
		}
		int num = index + 1;
		if (index >= array.Length)
		{
			return num;
		}
		int num2 = array[index].Group;
		for (int i = 0; i < array.Length; i++)
		{
			MaterialTexture materialTexture = array[i];
			if (materialTexture.Group == num2)
			{
				num = Math.Max(num, materialTexture.Index + 1);
			}
		}
		return num;
	}

	public override string ToString()
	{
		return $"{Name} : {Index} : {Group} : {Value}";
	}
}
