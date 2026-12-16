using System;
using System.Collections.Generic;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Material : MetaNode
{
	public string Name;

	public string Base;

	public MaterialShader Shader;

	public MaterialSetting[] Settings;

	public MaterialTexture[] Textures;

	public MaterialTextureCoord[] TextureCoords;

	public MaterialVertexColour[] VertexColours;

	public Material BaseMaterial;

	public bool WriteAttributes;

	public static Material[] BaseMaterials;

	public static Dictionary<string, Material> BaseMaterialsDict;

	public virtual void UpdateSetting(MaterialSetting s)
	{
	}

	public virtual void EnsureTextures()
	{
	}

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name") ?? reader.ReadString("@Name");
		Base = reader.ReadString("Base") ?? reader.ReadString("@Base");
		Shader = reader.ReadNode<MaterialShader>("Shader");
		Settings = reader.ReadNodeArray<MaterialSetting>("Settings");
		Textures = reader.ReadNodeArray<MaterialTexture>("Textures");
		TextureCoords = reader.ReadNodeArray<MaterialTextureCoord>("TextureCoords");
		VertexColours = reader.ReadNodeArray<MaterialVertexColour>("VertexColours");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString(WriteAttributes ? "@Name" : "Name", Name);
		writer.WriteString(WriteAttributes ? "@Base" : "Base", Base);
		writer.WriteNode("Shader", Shader);
		writer.WriteNodeArray("Settings", Settings);
		writer.WriteNodeArray("Textures", Textures);
		writer.WriteNodeArray("TextureCoords", TextureCoords);
		writer.WriteNodeArray("VertexColours", VertexColours);
	}

	public void Instantiate(Mesh mesh, in ContentInstParams instParams)
	{
		if (mesh != null)
		{
			if (BaseMaterial == null)
			{
				BaseMaterial = GetBaseMaterial(Base ?? Name ?? "Default");
			}
			MaterialShader materialShader = Shader ?? ((BaseMaterial?.Name != "Default") ? BaseMaterial.Shader : null);
			if (materialShader != null)
			{
				mesh.SetCoreShader(materialShader.Name, materialShader.Bucket);
				mesh.ShaderState = materialShader.State;
			}
			Texture[] textures = InstantiateTextures(in instParams);
			DataBag2 shaderInputs = InstantiateInputs(in instParams, mesh.Shader);
			mesh.Textures = textures;
			mesh.ShaderInputs = shaderInputs;
			mesh.MaterialInst = this;
		}
	}

	public void Instantiate(Piece piece, in ContentInstParams instParams)
	{
		Model[] array = piece?.AllModels;
		if (array == null)
		{
			return;
		}
		Model[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Mesh[] array3 = array2[i]?.Meshes;
			if (array3 == null)
			{
				continue;
			}
			Mesh[] array4 = array3;
			foreach (Mesh mesh in array4)
			{
				if (mesh != null)
				{
					Instantiate(mesh, in instParams);
				}
			}
		}
	}

	public Texture[] InstantiateTextures(in ContentInstParams instParams)
	{
		if (Textures == null)
		{
			return null;
		}
		int num = 0;
		MaterialTexture[] textures = Textures;
		foreach (MaterialTexture materialTexture in textures)
		{
			num = Math.Max(num, materialTexture.GetRequiredTextureCount(BaseMaterial));
		}
		if (num <= 0)
		{
			return null;
		}
		Texture[] array = new Texture[num];
		textures = Textures;
		for (int i = 0; i < textures.Length; i++)
		{
			MaterialTexture materialTexture2 = textures[i];
			if (materialTexture2.Index >= 0)
			{
				array[materialTexture2.Index] = materialTexture2.Instantiate(in instParams);
			}
		}
		return array;
	}

	public DataBag2 InstantiateInputs(in ContentInstParams instParams, Shader shaderInst)
	{
		if (Settings == null)
		{
			return null;
		}
		if (shaderInst == null)
		{
			return null;
		}
		DataBag2 dataBag = shaderInst.CreateShaderInputs();
		if (dataBag == null)
		{
			return null;
		}
		MaterialSetting[] settings = Settings;
		for (int i = 0; i < settings.Length; i++)
		{
			MaterialSetting materialSetting = settings[i];
			if (!materialSetting.Optional)
			{
				bool flag = instParams.TryGetParamValue(materialSetting.ParamDef, out var valuevec);
				JenkHash f = new JenkHash(materialSetting.Name);
				BaseValue v = (flag ? new BaseValue(in valuevec) : materialSetting.Value);
				if (flag && materialSetting.Value.Type == BaseFieldType.Integer)
				{
					v = new BaseValue((long)valuevec.X);
				}
				dataBag.SetValue(f, in v);
			}
		}
		return dataBag;
	}

	static Material()
	{
		BaseMaterials = new Material[3]
		{
			ContentManager.GetCore<MaterialPack>("Materials/Default.cxmx")?.Material,
			ContentManager.GetCore<MaterialPack>("Materials/Refract.cxmx")?.Material,
			ContentManager.GetCore<MaterialPack>("Materials/Cloud.cxmx")?.Material
		};
		BaseMaterialsDict = new Dictionary<string, Material>();
		Material[] baseMaterials = BaseMaterials;
		foreach (Material material in baseMaterials)
		{
			if (material != null)
			{
				BaseMaterialsDict[material.Name] = material;
			}
		}
	}

	private static Material GetBaseMaterial(string name)
	{
		BaseMaterialsDict.TryGetValue(name, out var value);
		if (value == null)
		{
			return BaseMaterials[0];
		}
		return value;
	}

	public override string ToString()
	{
		return Name ?? Base;
	}
}
