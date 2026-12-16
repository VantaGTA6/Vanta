using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class PieceDef : MetaNode
{
	public enum PieceType
	{
		Simple,
		Compound,
		Animated
	}

	public struct ComponentDef : MetaNode
	{
		public PrimitiveDef Primitive;

		public GeometryDef Geometry;

		public Text3DDef Text3D;

		public void Read(MetaNodeReader reader)
		{
			Primitive = reader.ReadNode<PrimitiveDef>("Primitive");
			Geometry = reader.ReadNode<GeometryDef>("Geometry");
			Text3D = reader.ReadNode<Text3DDef>("Text3D");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteNode("Primitive", Primitive);
			writer.WriteNode("Geometry", Geometry);
			writer.WriteNode("Text3D", Text3D);
		}
	}

	public class PrimitiveDef : MetaNode
	{
		public string Type;

		public Colour Colour;

		public float Density;

		public float Mass;

		public bool DisableCollision;

		public bool CollisionOnly;

		public Vector3 Position;

		public Vector3 Rotation;

		public Vector3 Size;

		public Vector3 Radius;

		public Vector3 Length;

		public Vector3 Detail;

		public Material Material;

		public void Read(MetaNodeReader reader)
		{
			Type = reader.ReadString("@Type");
			Colour = Colour.FromAbgr(reader.ReadUInt32("@Colour", uint.MaxValue));
			Density = reader.ReadSingle("@Density");
			Mass = reader.ReadSingle("@Mass");
			DisableCollision = reader.ReadBool("@DisableCollision");
			CollisionOnly = reader.ReadBool("@CollisionOnly");
			Position = reader.ReadVector3("Position", default(Vector3));
			Rotation = reader.ReadVector3("Rotation", default(Vector3));
			Size = reader.ReadVector3("Size", default(Vector3));
			Radius = reader.ReadVector3("Radius", default(Vector3));
			Length = reader.ReadVector3("Length", default(Vector3));
			Detail = reader.ReadVector3("Detail", default(Vector3));
			Material = reader.ReadNode<Material>("Material");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteString("@Type", Type);
			writer.WriteString("@Colour", "0x" + Colour.ToHexString());
			writer.WriteSingle("@Density", Density);
			writer.WriteSingle("@Mass", Mass);
			writer.WriteBool("@DisableCollision", DisableCollision);
			writer.WriteBool("@CollisionOnly", CollisionOnly);
			writer.WriteVector3("Position", in Position);
			writer.WriteVector3("Rotation", in Rotation);
			writer.WriteVector3("Size", in Size);
			writer.WriteVector3("Radius", in Radius);
			writer.WriteVector3("Length", in Length);
			writer.WriteVector3("Detail", in Detail);
			writer.WriteNode("Material", Material);
		}

		public Shape Instantiate(in ContentInstParams instParams, bool useTransform = true)
		{
			Shape shape = InstantiateShape((uint)Colour.ToRgba(), useTransform ? GetShapeTransform() : ((Matrix3x4?)null));
			if (shape == null)
			{
				return null;
			}
			Material?.Instantiate(shape, in instParams);
			if (DisableCollision)
			{
				shape.Collider = null;
			}
			return shape;
		}

		public Shape InstantiateShape(uint rgba, Matrix3x4? matrix)
		{
			return Type switch
			{
				"Box" => Shape.CreateBox(Size, rgba, Density, matrix), 
				"Cone" => Shape.CreateCone((int)Detail.X, invert: false, Radius.X, Length.X, rgba), 
				"Pipe" => Shape.CreatePipe((int)Detail.X, endcaps: true, outside: true, inside: true, Radius.Y, Radius.X, Length.X, rgba, matrix, Mass), 
				"Sphere" => Shape.CreateSphere((int)Detail.X, invert: false, Radius.X, rgba, Density), 
				"Capsule" => Shape.CreateCapsule((int)Detail.X, invert: false, Radius.X, Length.X, recenter: true, rgba, matrix, Density), 
				"Cylinder" => Shape.CreateCylinder((int)Detail.X, invert: false, Radius.X, Length.X, recenter: true, rgba, matrix, Density), 
				"Torus" => Shape.CreateTorus((int)Detail.X, (int)Detail.Y, invert: false, Radius.X, Radius.Y, rgba, matrix), 
				"Arrow" => Shape.CreateArrow((int)Detail.X, (int)Detail.Y, invert: false, Length.X, Radius.X, Length.Y, Radius.Y, rgba, matrix), 
				_ => null, 
			};
		}

		public Matrix3x4? GetShapeTransform()
		{
			return Shape.GetShapeTransform(in Position, in Rotation);
		}

		public override string ToString()
		{
			return Type ?? base.ToString();
		}
	}

	public class GeometryDef : MetaNode
	{
		public string Name;

		public float Mass;

		public float Scale;

		public float Detail;

		public float Density;

		public bool CollisionOnly;

		public Vector3 Position;

		public Vector3 Rotation;

		public Material Material;

		public void Read(MetaNodeReader reader)
		{
			Name = reader.ReadString("@Name");
			Mass = reader.ReadSingle("@Mass");
			Scale = reader.ReadSingle("@Scale", 1f);
			Detail = reader.ReadSingle("@Detail", 1f);
			Density = reader.ReadSingle("@Density", 1f);
			CollisionOnly = reader.ReadBool("@CollisionOnly");
			Position = reader.ReadVector3("Position", default(Vector3));
			Rotation = reader.ReadVector3("Rotation", default(Vector3));
			Material = reader.ReadNode<Material>("Material");
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteString("@Name", Name);
			writer.WriteSingle("@Mass", Mass);
			writer.WriteSingle("@Scale", Scale);
			writer.WriteSingle("@Detail", Detail);
			writer.WriteSingle("@Density", Density);
			writer.WriteBool("@CollisionOnly", CollisionOnly);
			writer.WriteVector3("Position", in Position);
			writer.WriteVector3("Rotation", in Rotation);
			writer.WriteNode("Material", Material);
		}

		public Piece Instantiate(in ContentInstParams instParams)
		{
			if (string.IsNullOrEmpty(Name))
			{
				return null;
			}
			Piece piece = Geometry.Instantiate(in instParams, Name, Detail, Scale, Density, GetShapeTransform());
			if (piece == null)
			{
				return null;
			}
			if (Mass != 0f && piece.Collider != null)
			{
				piece.Collider.Mass = Mass;
				piece.Collider.ComputeBasicBodyInertia(ColliderType.Box, piece.Collider.PartSize);
			}
			Material?.Instantiate(piece, in instParams);
			return piece;
		}

		public Matrix3x4? GetShapeTransform()
		{
			return Shape.GetShapeTransform(in Position, in Rotation);
		}

		public override string ToString()
		{
			return Name ?? base.ToString();
		}
	}

	public class Text3DDef : MetaNode
	{
		public string Font;

		public float FontSize;

		public Colour Colour;

		public float Shadow;

		public float Scale;

		public string TextDef;

		public bool CastShadows;

		public Vector3 Position;

		public Vector3 Rotation;

		public Vector2 MaxSize;

		public Vector2 TextThresh;

		public string Text;

		public Mesh InstantiateMesh(in ContentInstParams instParams)
		{
			UIFont uIFont = UIFont.LargeFont;
			string font = Font;
			if (font != null && (font == null || font.Length != 0))
			{
				uIFont = font switch
				{
					"SmallFont" => UIFont.SmallFont, 
					"MediumFont" => UIFont.MediumFont, 
					"LargeFont" => UIFont.LargeFont, 
					_ => new UIFont(Font, FontSize), 
				};
			}
			string text = Text;
			if (string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(TextDef))
			{
				// TextDef texts (the test car's "PatronNumberplate") came from the removed patrons list.
				text = "VANTA";
			}
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Vector2? maxsize = ((MaxSize != default(Vector2)) ? new Vector2?(MaxSize) : ((Vector2?)null));
			Vector2? textThresh = ((TextThresh != default(Vector2)) ? new Vector2?(TextThresh) : ((Vector2?)null));
			Matrix3x4? shapeTransform = GetShapeTransform();
			Mesh text3D = uIFont.GetText3D(text, Colour, Shadow, maxsize, shapeTransform, Scale, textThresh);
			if (!CastShadows)
			{
				text3D.DontCastShadows = true;
			}
			return text3D;
		}

		public Piece Instantiate(in ContentInstParams instParams)
		{
			Mesh mesh = InstantiateMesh(in instParams);
			return (mesh != null) ? new Piece(mesh) : null;
		}

		public Matrix3x4? GetShapeTransform()
		{
			return Shape.GetShapeTransform(in Position, in Rotation);
		}

		public void Read(MetaNodeReader reader)
		{
			Font = reader.ReadString("@Font", "LargeFont");
			FontSize = reader.ReadSingle("@FontSize", 24f);
			Colour = Colour.FromAbgr(reader.ReadUInt32("@Colour", uint.MaxValue));
			Shadow = reader.ReadSingle("@Shadow");
			Scale = reader.ReadSingle("@Scale", 1f);
			TextDef = reader.ReadString("@TextDef");
			CastShadows = reader.ReadBool("@CastShadows", def: true);
			Position = reader.ReadVector3("Position", default(Vector3));
			Rotation = reader.ReadVector3("Rotation", default(Vector3));
			MaxSize = reader.ReadVector2("MaxSize", default(Vector2));
			TextThresh = reader.ReadVector2("TextThresh", default(Vector2));
			Text = reader.ReadString("Text")?.Trim();
		}

		public void Write(MetaNodeWriter writer)
		{
			writer.WriteString("@Font", Font);
			writer.WriteSingle("@FontSize", FontSize);
			writer.WriteString("@Colour", "0x" + Colour.ToHexString());
			writer.WriteSingle("@Shadow", Shadow);
			writer.WriteSingle("@Scale", Scale);
			writer.WriteString("@TextDef", TextDef);
			writer.WriteBool("@CastShadows", CastShadows);
			writer.WriteVector3("Position", in Position);
			writer.WriteVector3("Rotation", in Rotation);
			writer.WriteVector2("MaxSize", in MaxSize);
			writer.WriteVector2("TextThresh", in TextThresh);
			writer.WriteString("Text", Text);
		}
	}

	public string Name;

	public bool ArrayShared;

	public bool RenderInMainView = true;

	public bool RenderInShadowView = true;

	public bool RenderInEnvmapView = true;

	public float LodDist = 10000f;

	public PieceType Type;

	public ComponentDef Component;

	public ComponentDef[] Components;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		ArrayShared = reader.ReadBool("@ArrayShared");
		RenderInMainView = reader.ReadBool("@RenderInMainView", def: true);
		RenderInShadowView = reader.ReadBool("@RenderInShadowView", def: true);
		RenderInEnvmapView = reader.ReadBool("@RenderInEnvmapView", def: true);
		LodDist = reader.ReadSingle("@LodDist", 10000f);
		Type = reader.ReadEnum("@Type", PieceType.Simple);
		Components = reader.ReadNodeArray<ComponentDef>("Components");
		if (Components == null)
		{
			Component.Read(reader);
		}
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteBool("@ArrayShared", ArrayShared);
		writer.WriteBool("@RenderInMainView", RenderInMainView);
		writer.WriteBool("@RenderInShadowView", RenderInShadowView);
		writer.WriteBool("@RenderInEnvmapView", RenderInEnvmapView);
		writer.WriteSingle("@LodDist", LodDist);
		writer.WriteEnum("@Type", in Type);
		if (Components != null)
		{
			writer.WriteNodeArray("Components", Components);
		}
		else
		{
			Component.Write(writer);
		}
	}

	public Piece Instantiate(in ContentInstParams instParams)
	{
		Piece piece = null;
		if (Type == PieceType.Simple)
		{
			if (Components != null)
			{
				List<Mesh> list = new List<Mesh>();
				Collider collider = null;
				ComponentDef[] components = Components;
				for (int i = 0; i < components.Length; i++)
				{
					ComponentDef componentDef = components[i];
					Piece piece2 = null;
					if (componentDef.Primitive != null)
					{
						Shape shape = componentDef.Primitive.Instantiate(in instParams);
						if (!componentDef.Primitive.DisableCollision && collider == null)
						{
							if (collider == null)
							{
								collider = shape?.Collider;
							}
							if (collider == null)
							{
								collider = new Collider(ColliderType.Mesh)
								{
									PartMesh = shape
								};
							}
							if (collider != null && componentDef.Primitive.Mass != 0f)
							{
								collider.Mass = componentDef.Primitive.Mass;
								collider.ComputeBodyInertia();
							}
						}
						if (shape != null && !componentDef.Primitive.CollisionOnly)
						{
							list.Add(shape);
						}
					}
					if (componentDef.Geometry != null)
					{
						piece2 = componentDef.Geometry.Instantiate(in instParams);
						if (!componentDef.Geometry.CollisionOnly)
						{
							piece2?.GetAllMeshes(list);
						}
					}
					if (componentDef.Text3D != null)
					{
						Mesh mesh = componentDef.Text3D.InstantiateMesh(in instParams);
						if (mesh != null)
						{
							list.Add(mesh);
						}
					}
					if (collider == null)
					{
						collider = piece2?.Collider;
					}
				}
				piece = new Piece(Name, LodDist, list.ToArray())
				{
					Collider = collider
				};
			}
			else if (Component.Primitive != null)
			{
				Shape shape2 = Component.Primitive.Instantiate(in instParams);
				if (shape2 == null)
				{
					return null;
				}
				piece = new Piece(shape2, LodDist);
				if (!string.IsNullOrEmpty(Name))
				{
					piece.Name = Name;
				}
				if (!Component.Primitive.DisableCollision)
				{
					if (piece.Collider == null)
					{
						piece.Collider = new Collider(ColliderType.Mesh)
						{
							PartMesh = shape2
						};
					}
					if (piece.Collider != null && Component.Primitive.Mass != 0f)
					{
						piece.Collider.Mass = Component.Primitive.Mass;
						piece.Collider.ComputeBodyInertia();
					}
				}
			}
			else if (Component.Geometry != null)
			{
				piece = Component.Geometry.Instantiate(in instParams);
			}
			else if (Component.Text3D != null)
			{
				piece = Component.Text3D.Instantiate(in instParams);
			}
		}
		else if (Type == PieceType.Compound)
		{
			ComponentDef[] array = Components ?? new ComponentDef[1] { Component };
			Shape[] array2 = new Shape[array.Length];
			Matrix3x4[] array3 = new Matrix3x4[array.Length];
			for (int j = 0; j < array.Length; j++)
			{
				PrimitiveDef primitive = array[j].Primitive;
				if (primitive != null)
				{
					array2[j] = primitive.Instantiate(in instParams, useTransform: false) ?? Shape.CreateBox(Vector3.One, uint.MaxValue, 1f);
					array3[j] = primitive.GetShapeTransform() ?? Matrix3x4.Identity;
					_ = primitive.CollisionOnly;
					Collider collider2 = array2[j].Collider;
					if (collider2 != null && primitive.Mass != 0f)
					{
						collider2.Mass = primitive.Mass;
						collider2.ComputeBodyInertia();
					}
				}
				else
				{
					array2[j] = Shape.CreateBox(Vector3.One, uint.MaxValue, 1f);
					array3[j] = Matrix3x4.Identity;
				}
			}
			piece = Piece.CreateCompound(Name, array2, array3);
		}
		else
		{
			_ = Type;
			_ = 2;
		}
		if (piece != null)
		{
			if (!string.IsNullOrEmpty(Name))
			{
				piece.Name = Name;
			}
			PieceLod[] lods = piece.Lods;
			if (lods != null && lods.Length != 0)
			{
				piece.Lods[0].LodDist = LodDist;
			}
			if (piece.AllModels != null)
			{
				Model[] allModels = piece.AllModels;
				foreach (Model model in allModels)
				{
					if (model != null)
					{
						model.RenderInMainView = RenderInMainView;
						model.RenderInShadowView = RenderInShadowView;
						model.RenderInEnvmapView = RenderInEnvmapView;
					}
				}
			}
		}
		return piece;
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
