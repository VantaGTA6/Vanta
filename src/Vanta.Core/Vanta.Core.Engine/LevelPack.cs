using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class LevelPack : FilePack
{
	public struct SettingDef : MetaNode
	{
		public string Name;

		public string Type;

		public bool DefaultBool;

		public void Read(MetaNodeReader reader)
		{
			Name = reader.ReadString("@Name");
			Type = reader.ReadString("@Type");
			DefaultBool = reader.ReadBool("@Default");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteString("@Name", Name);
			writer.WriteString("@Type", Type);
			writer.WriteBool("@Default", DefaultBool);
		}

		public override string ToString()
		{
			return Name ?? base.ToString();
		}
	}

	public struct EntityDef : MetaNode
	{
		public string Name;

		public string Condition;

		public string EditorGroup;

		public string EntityDefName;

		public PhysicsObjectType PhysicsType;

		public Vector3I Array;

		public Vector3 Position;

		public Vector3 Rotation;

		public Vector3 ArrayPosition;

		public Vector3 ArrayRotation;

		public ContentArrayParam[] ArrayParams;

		public PieceDef Piece;

		public Light[] Lights;

		public EntityAnimDef Animation;

		public void Read(MetaNodeReader reader)
		{
			Name = reader.ReadString("@Name");
			Condition = reader.ReadString("@Condition");
			EditorGroup = reader.ReadString("@EditorGroup");
			EntityDefName = reader.ReadString("@EntityDef");
			PhysicsType = reader.ReadEnum("@PhysicsType", PhysicsObjectType.Static);
			Array.X = reader.ReadInt32("@ArrayX", 1);
			Array.Y = reader.ReadInt32("@ArrayY", 1);
			Array.Z = reader.ReadInt32("@ArrayZ", 1);
			Position = reader.ReadVector3("Position", default(Vector3));
			Rotation = reader.ReadVector3("Rotation", default(Vector3));
			ArrayPosition = reader.ReadVector3("ArrayPosition", default(Vector3));
			ArrayRotation = reader.ReadVector3("ArrayRotation", default(Vector3));
			ArrayParams = reader.ReadNodeArray<ContentArrayParam>("ArrayParams");
			Piece = reader.ReadNode<PieceDef>("Piece");
			Lights = reader.ReadNodeArray<Light>("Lights");
			Animation = reader.ReadNode<EntityAnimDef>("Animation");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteString("@Name", Name);
			writer.WriteString("@Condition", Condition);
			writer.WriteString("@EditorGroup", EditorGroup);
			writer.WriteString("@EntityDef", EntityDefName);
			writer.WriteEnum("@PhysicsType", in PhysicsType);
			writer.WriteInt32("@ArrayX", Array.X);
			writer.WriteInt32("@ArrayY", Array.Y);
			writer.WriteInt32("@ArrayZ", Array.Z);
			writer.WriteVector3("Position", in Position);
			writer.WriteVector3("Rotation", in Rotation);
			writer.WriteVector3("ArrayPosition", in ArrayPosition);
			writer.WriteVector3("ArrayRotation", in ArrayRotation);
			writer.WriteNodeArray("ArrayParams", ArrayParams);
			writer.WriteNode("Piece", Piece);
			writer.WriteNodeArray("Lights", Lights);
			writer.WriteNode("Animation", Animation);
		}

		public Entity Instantiate(SceneManager sceneMan, Dictionary<string, Texture> texDict, Vector3I arrayIndex = default(Vector3I))
		{
			Vector3 arrayVec = arrayIndex.ToVector3();
			Dictionary<string, Vector4> paramVals = ContentArrayParam.Instantiate(ArrayParams, in arrayVec);
			ContentInstParams instParams = new ContentInstParams(sceneMan, texDict, paramVals);
			Vector3 position = Position;
			if (ArrayPosition != Vector3.Zero)
			{
				position += ArrayPosition * arrayVec;
			}
			Quaternion orientation = QuaternionExt.CreateFromEulerAnglesDeg(in Rotation);
			if (ArrayRotation != Vector3.Zero)
			{
				orientation *= QuaternionExt.CreateFromEulerAnglesDeg(ArrayRotation * arrayVec);
			}
			Entity entity = EntityPack.Instantiate(in instParams, EntityDefName);
			if (entity == null)
			{
				Piece piece = Piece?.Instantiate(in instParams);
				entity = new Entity
				{
					PhysicsType = PhysicsType,
					Piece = piece,
					Name = piece?.Name
				};
			}
			if (Lights != null)
			{
				Piece piece2 = entity.Piece ?? new Piece();
				piece2.Lights = Light.Instantiate(Lights, entity, piece2);
				piece2.UpdateBounds();
				if (entity.Piece == null)
				{
					entity.SetPiece(piece2);
				}
				else
				{
					entity.EnsurePieceLightInstances();
				}
			}
			if (!string.IsNullOrEmpty(Name))
			{
				entity.Name = Name;
			}
			entity.EditorGroup = EditorGroup;
			entity.SetTransform(in position, in orientation);
			if (Animation != null)
			{
				entity.Animator = new EntityAnimator(entity, Animation);
			}
			return entity;
		}

		public override string ToString()
		{
			return Name ?? base.ToString();
		}
	}

	public Level Level;

	public string Name;

	public Vector3 Spawn;

	public SettingDef[] Settings;

	public TextureDef[] Textures;

	public EntityDef[] Entities;

	public override void Load(byte[] data)
	{
		XmlMetaNodeReader.Read(data, this);
	}

	public override byte[] Save()
	{
		return XmlMetaNodeWriter.GetBytes("Vanta_Level", this);
	}

	public override void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		Spawn = reader.ReadVector3("Spawn", default(Vector3));
		Settings = reader.ReadNodeArray<SettingDef>("Settings");
		Textures = reader.ReadNodeArray<TextureDef>("Textures");
		Entities = reader.ReadNodeArray<EntityDef>("Entities");
	}

	public override void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Name", Name);
		writer.WriteVector3("Spawn", in Spawn);
		writer.WriteNodeArray("Settings", Settings);
		writer.WriteNodeArray("Textures", Textures);
		writer.WriteNodeArray("Entities", Entities);
	}

	public Level Instantiate(SceneManager sceneMan, Dictionary<string, bool> settings)
	{
		StreamingLevelInst streamingLevelInst = new StreamingLevelInst(Name)
		{
			FilePack = this
		};
		streamingLevelInst.InitRenderData();
		streamingLevelInst.InitPhysicsSim();
		if (settings == null)
		{
			settings = new Dictionary<string, bool>();
		}
		if (Settings != null)
		{
			SettingDef[] settings2 = Settings;
			for (int i = 0; i < settings2.Length; i++)
			{
				SettingDef settingDef = settings2[i];
				if (!string.IsNullOrEmpty(settingDef.Name) && !settings.ContainsKey(settingDef.Name))
				{
					settings[settingDef.Name] = settingDef.DefaultBool;
				}
			}
		}
		Dictionary<string, Texture> dictionary = new Dictionary<string, Texture>();
		if (Textures != null)
		{
			TextureDef[] textures = Textures;
			for (int i = 0; i < textures.Length; i++)
			{
				TextureDef textureDef = textures[i];
				if (!string.IsNullOrEmpty(textureDef.Name))
				{
					dictionary[textureDef.Name] = textureDef.CreateFunc?.Texture;
				}
			}
		}
		if (Entities != null)
		{
			EntityDef[] entities = Entities;
			for (int i = 0; i < entities.Length; i++)
			{
				EntityDef entityDef = entities[i];
				if (!string.IsNullOrEmpty(entityDef.Condition) && settings.TryGetValue(entityDef.Condition, out var value) && !value)
				{
					continue;
				}
				Vector3I a = entityDef.Array;
				if (a != Vector3I.One)
				{
					int num = ((a.X != 1) ? 1 : 0) + ((a.Y != 1) ? 1 : 0) + ((a.Z != 1) ? 1 : 0);
					for (int j = 0; j < a.X; j++)
					{
						for (int k = 0; k < a.Y; k++)
						{
							for (int l = 0; l < a.Z; l++)
							{
								Vector3I arrayIndex = new Vector3I(j, k, l);
								if (num == 1)
								{
									arrayIndex = new Vector3I(Math.Max(Math.Max(j, k), l));
								}
								Entity e = entityDef.Instantiate(sceneMan, dictionary, arrayIndex);
								streamingLevelInst.Add(e);
							}
						}
					}
				}
				else
				{
					Entity e2 = entityDef.Instantiate(sceneMan, dictionary);
					streamingLevelInst.Add(e2);
				}
			}
		}
		Level = streamingLevelInst;
		return streamingLevelInst;
	}
}
