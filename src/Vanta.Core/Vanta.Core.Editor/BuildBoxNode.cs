using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class BuildBoxNode : BuildNode
{
	public struct BoxInst
	{
		public Vector3I Position;

		public BoxFaceI Materials;

		public BoxFaceI Colours;

		public int Shape;

		public byte SizeX;

		public byte SizeY;

		public byte SizeZ;

		public byte Rotation;
	}

	[InlineArray(6)]
	public struct BoxFaceI
	{
		public int Element;
	}

	public float BoxSize = 0.5f;

	public List<BoxInst> Boxes = new List<BoxInst>();

	public override bool IsEmpty => Boxes.Count == 0;

	public BuildBoxNode(BuildEntity be, float boxSize)
		: base(be, "Box")
	{
		SetBoxSize(boxSize);
	}

	public void SetBoxSize(float boxSize)
	{
		BoxSize = boxSize;
		HasChanged = true;
	}

	public void AddBox(in BoxInst box)
	{
		Boxes.Add(box);
		HasChanged = true;
	}

	public override void BuildGeometry()
	{
		base.BuildGeometry();
		Shape shape = Shape.CreateBox(Vector3.One * BoxSize);
		ShapeVertex[] vertices = shape.GetVertices();
		vertices[4].Colour = new Colour(128, 128, 255);
		vertices[12].Colour = new Colour(128, 255, 128);
		vertices[20].Colour = new Colour(255, 128, 128);
		shape.SetVertices(vertices);
		Model model = new Model();
		Mesh[] meshes = new Shape[1] { shape };
		model.Meshes = meshes;
		model.Name = "Box";
		FinalModel = model;
	}
}
