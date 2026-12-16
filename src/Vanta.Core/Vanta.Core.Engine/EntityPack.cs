using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Physics.Vehicles;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class EntityPack : FilePack
{
	public string Name;

	public string EntityType;

	public PhysicsObjectType PhysicsType;

	public BaseFieldDef[] Fields;

	public TextureDef[] Textures;

	public EntityComponentDef[] Components;

	public EntityAnimDef Animation;

	public PieceDef Piece;

	public override void Load(byte[] data)
	{
		XmlMetaNodeReader.Read(data, this);
	}

	public override byte[] Save()
	{
		return XmlMetaNodeWriter.GetBytes("Vanta_Entity", this);
	}

	public override void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		EntityType = reader.ReadString("EntityType");
		PhysicsType = reader.ReadEnum("PhysicsType", PhysicsObjectType.Static);
		Fields = reader.ReadNodeArray<BaseFieldDef>("Fields");
		Textures = reader.ReadNodeArray<TextureDef>("Textures");
		Components = reader.ReadNodeArray<EntityComponentDef>("Components");
		Animation = reader.ReadNode<EntityAnimDef>("Animation");
		Piece = reader.ReadNode<PieceDef>("Piece");
	}

	public override void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Name", Name);
		writer.WriteString("EntityType", EntityType);
		writer.WriteEnum("PhysicsType", in PhysicsType);
		writer.WriteNodeArray("Fields", Fields);
		writer.WriteNodeArray("Textures", Textures);
		writer.WriteNodeArray("Components", Components);
		writer.WriteNode("Animation", Animation);
		writer.WriteNode("Piece", Piece);
	}

	public Entity Instantiate(in ContentInstParams instParams)
	{
		Dictionary<string, Texture> dictionary = instParams.TexDict;
		if (Textures != null)
		{
			if (dictionary == null)
			{
				dictionary = new Dictionary<string, Texture>();
			}
			TextureDef[] textures = Textures;
			for (int i = 0; i < textures.Length; i++)
			{
				TextureDef textureDef = textures[i];
				if (!string.IsNullOrEmpty(textureDef.Name))
				{
					Texture texture = textureDef.CreateFunc?.Texture;
					if (texture != null)
					{
						dictionary[textureDef.Name] = texture;
					}
				}
			}
		}
		ContentInstParams instParams2 = instParams;
		instParams2.TexDict = dictionary;
		Piece piece = Piece?.Instantiate(in instParams2);
		Entity entity = null;
		entity = ((!(EntityType == "Vehicle")) ? new Entity(piece)
		{
			PhysicsType = PhysicsType
		} : new Vehicle
		{
			Piece = piece
		});
		if (entity == null)
		{
			return null;
		}
		entity.Name = Name;
		if (Components != null)
		{
			List<Bone> list = new List<Bone>();
			List<Light> list2 = new List<Light>();
			List<Model> list3 = new List<Model>();
			List<VehicleWheel> list4 = new List<VehicleWheel>();
			Dictionary<string, EntityComponentDef> dictionary2 = new Dictionary<string, EntityComponentDef>();
			Dictionary<string, EntityComponentDef> dictionary3 = new Dictionary<string, EntityComponentDef>();
			Dictionary<string, Bone> dictionary4 = new Dictionary<string, Bone>();
			Dictionary<string, Collider> dictionary5 = new Dictionary<string, Collider>();
			List<Collider> list5 = new List<Collider>();
			Collider collider = piece?.Collider;
			Dictionary<string, VehicleWheel> dictionary6 = new Dictionary<string, VehicleWheel>();
			Skeleton skeleton = piece?.Skeleton;
			if (skeleton?.Bones != null)
			{
				list.AddRange(skeleton.Bones);
			}
			EntityComponentDef[] components = Components;
			for (int i = 0; i < components.Length; i++)
			{
				EntityComponentDef value = components[i];
				if (!string.IsNullOrEmpty(value.Name))
				{
					dictionary3[value.Name] = value;
					if (value.IsTemplate)
					{
						dictionary2[value.Name] = value;
					}
					else if (value.IsBone)
					{
						Bone bone = new Bone
						{
							Name = value.Name,
							Position = value.Position,
							Rotation = QuaternionExt.CreateFromEulerAnglesDeg(in value.Rotation),
							Index = list.Count
						};
						bone.ResetAnimTransform();
						list.Add(bone);
						dictionary4[value.Name] = bone;
					}
				}
			}
			components = Components;
			for (int i = 0; i < components.Length; i++)
			{
				EntityComponentDef entityComponentDef = components[i];
				if (string.IsNullOrEmpty(entityComponentDef.Name) || entityComponentDef.IsTemplate || !entityComponentDef.IsBone || string.IsNullOrEmpty(entityComponentDef.Parent))
				{
					continue;
				}
				dictionary4.TryGetValue(entityComponentDef.Name, out var value2);
				if (value2 != null)
				{
					dictionary4.TryGetValue(entityComponentDef.Parent, out var value3);
					if (value3 != null)
					{
						value2.Parent = value3;
					}
				}
			}
			components = Components;
			for (int i = 0; i < components.Length; i++)
			{
				EntityComponentDef entityComponentDef2 = components[i];
				if (string.IsNullOrEmpty(entityComponentDef2.Name) || entityComponentDef2.IsTemplate)
				{
					continue;
				}
				bool flag = !string.IsNullOrEmpty(entityComponentDef2.Parent);
				string key = (entityComponentDef2.IsBone ? entityComponentDef2.Name : entityComponentDef2.Parent) ?? "";
				dictionary4.TryGetValue(key, out var value4);
				int num = value4?.Index ?? (-1);
				PieceDef piece2 = entityComponentDef2.Piece;
				if (!string.IsNullOrEmpty(entityComponentDef2.Template))
				{
					dictionary2.TryGetValue(entityComponentDef2.Template, out var value5);
					piece2 = value5.Piece;
				}
				if (piece2 == null)
				{
					continue;
				}
				Piece piece3 = piece2.Instantiate(in instParams2);
				if (piece3 == null)
				{
					continue;
				}
				if (piece3.AllModels != null)
				{
					Model[] allModels = piece3.AllModels;
					foreach (Model model in allModels)
					{
						if (model != null)
						{
							if (piece2 != entityComponentDef2.Piece)
							{
								model.Name = entityComponentDef2.Name;
							}
							if (num >= 0)
							{
								model.SetBoneIndex(num);
							}
							list3.Add(model);
						}
					}
				}
				if (piece3.Collider != null)
				{
					Collider collider2 = piece3.Collider;
					collider2.Name = entityComponentDef2.Name;
					if (!flag)
					{
						collider = collider2;
						collider2.BoneIndex = -1;
					}
					else
					{
						collider2.BoneIndex = num;
					}
					dictionary5[entityComponentDef2.Name] = collider2;
				}
			}
			components = Components;
			for (int i = 0; i < components.Length; i++)
			{
				EntityComponentDef entityComponentDef3 = components[i];
				if (string.IsNullOrEmpty(entityComponentDef3.Name) || entityComponentDef3.IsTemplate)
				{
					continue;
				}
				dictionary5.TryGetValue(entityComponentDef3.Name, out var value6);
				if (value6 == null)
				{
					continue;
				}
				list5.Clear();
				EntityComponentDef[] components2 = Components;
				for (int j = 0; j < components2.Length; j++)
				{
					EntityComponentDef entityComponentDef4 = components2[j];
					if (!(entityComponentDef4.Parent != entityComponentDef3.Name))
					{
						dictionary5.TryGetValue(entityComponentDef4.Name, out var value7);
						if (value7 != null)
						{
							list5.Add(value7);
						}
					}
				}
				if (list5.Count > 0)
				{
					Collider collider3 = value6;
					EditablePart[] partChildren = list5.ToArray();
					collider3.PartChildren = partChildren;
				}
				list5.Clear();
			}
			if (dictionary4.Count > 0)
			{
				skeleton = new Skeleton
				{
					Bones = list.ToArray(),
					AnimateRenderables = true
				};
				skeleton.BuildBonesDictionary();
				skeleton.UpdateBoneTransforms();
			}
			if (entity is Vehicle vehicle)
			{
				components = Components;
				for (int i = 0; i < components.Length; i++)
				{
					EntityComponentDef entityComponentDef5 = components[i];
					if (!string.IsNullOrEmpty(entityComponentDef5.Name) && !entityComponentDef5.IsTemplate && entityComponentDef5.VehicleWheel != null)
					{
						dictionary5.TryGetValue(entityComponentDef5.Name ?? "", out var value8);
						dictionary5.TryGetValue(entityComponentDef5.Parent ?? "", out var value9);
						dictionary4.TryGetValue(entityComponentDef5.Name ?? "", out var _);
						dictionary6.TryGetValue(entityComponentDef5.VehicleWheel.PairWheel ?? "", out var value11);
						if (entityComponentDef5.VehicleWheel.RestPosition == default(Vector3))
						{
							entityComponentDef5.VehicleWheel.RestPosition = entityComponentDef5.Position;
						}
						VehicleWheel vehicleWheel = new VehicleWheel(vehicle, value8, value9, value11, entityComponentDef5.VehicleWheel);
						list4.Add(vehicleWheel);
						dictionary6[entityComponentDef5.Name] = vehicleWheel;
					}
				}
				if (list4.Count > 0)
				{
					vehicle.Wheels = list4.ToArray();
					vehicle.CalculateSteeringCenter();
					vehicle.InitChassisConstraints(collider, createSpinStabilizer: true);
				}
			}
			components = Components;
			for (int i = 0; i < components.Length; i++)
			{
				EntityComponentDef entityComponentDef6 = components[i];
				if (string.IsNullOrEmpty(entityComponentDef6.Name) || entityComponentDef6.IsTemplate)
				{
					continue;
				}
				string key2 = (entityComponentDef6.IsBone ? entityComponentDef6.Name : entityComponentDef6.Parent) ?? "";
				dictionary4.TryGetValue(key2, out var value12);
				if (entityComponentDef6.Constraints != null)
				{
					EntityConstraintDef[] constraints = entityComponentDef6.Constraints;
					for (int j = 0; j < constraints.Length; j++)
					{
						_ = ref constraints[j];
					}
				}
				if (entityComponentDef6.Light != null)
				{
					Light light = entityComponentDef6.Light.Clone();
					light.Params.BoneIndex = value12?.Index ?? (-1);
					light.Params.UseBone = value12 != null;
					light.Entity = entity;
					list2.Add(light);
				}
				_ = entityComponentDef6.Cloth;
				_ = entityComponentDef6.Particle;
			}
			if (piece == null)
			{
				piece = new Piece(Name, list3.ToArray())
				{
					Skeleton = skeleton,
					Collider = collider
				};
			}
			else
			{
				PieceLod[] lods = piece.Lods;
				PieceLod pieceLod = ((lods != null && lods.Length != 0) ? piece.Lods[0] : null);
				if (pieceLod == null)
				{
					pieceLod = new PieceLod();
					piece.Lods = new PieceLod[1] { pieceLod };
				}
				Model[] array = pieceLod.Models;
				ArrayUtil.Append(ref array, list3.ToArray());
				pieceLod.Models = array;
				piece.Skeleton = skeleton;
				piece.Collider = collider;
				piece.UpdateAllModels();
				piece.UpdateBounds();
			}
			entity.SetPiece(piece);
			entity.SetSkeleton(skeleton);
			if (list2.Count > 0)
			{
				entity.SetLights(list2.ToArray());
				if (entity is Vehicle)
				{
					entity.EnableLights(enable: false);
				}
			}
		}
		if (Fields != null)
		{
			BaseFieldDef[] fields = Fields;
			for (int i = 0; i < fields.Length; i++)
			{
				BaseFieldDef baseFieldDef = fields[i];
				if (baseFieldDef.Field != null)
				{
					entity.SetFieldValue(baseFieldDef.Field, in baseFieldDef.Value);
				}
			}
		}
		return entity;
	}

	public static Entity Instantiate(in ContentInstParams instParams, string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		return ContentManager.Get<EntityPack>("Entities/" + name + ".cxex", cached: true, in instParams)?.Instantiate(in instParams);
	}

	public static Entity Instantiate(string name)
	{
		return Instantiate(default(ContentInstParams), name);
	}

	public static Entity CreateTestCar()
	{
		Vehicle vehicle = new Vehicle();
		vehicle.CreateTestCar();
		vehicle.SetFieldValue(new BaseField("Test String"), new BaseValue("Test string value"));
		vehicle.SetFieldValue(new BaseField("Test Choice", new string[3] { "Option 1", "Option 2", "Option 3" }), new BaseValue("Option 1"));
		vehicle.SetFieldValue(new BaseField("Test Multi Choice", new string[4] { "Option 1", "Option 2", "Option 3", "Option 4" }, multiChoice: true), new BaseValue("Option 2, Option 3"));
		vehicle.SetFieldValue(new BaseField("Test Int", -1000L, 1000L), new BaseValue(100));
		vehicle.SetFieldValue(new BaseField("Test Float", 0f, 1000f), new BaseValue(100f));
		return vehicle;
	}

	public static Entity CreateTestCar2()
	{
		Vehicle vehicle = new Vehicle();
		vehicle.CreateTestCar2();
		return vehicle;
	}
}
