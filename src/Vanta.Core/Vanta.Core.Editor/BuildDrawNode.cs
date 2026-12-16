using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class BuildDrawNode : BuildNode
{
	public BuildDrawShape[] Shapes;

	public BuildDrawingOverlay DrawingOverlay = new BuildDrawingOverlay();

	public Shape FinalShape;

	public override bool IsEmpty
	{
		get
		{
			if (Shapes != null)
			{
				return Shapes.Length == 0;
			}
			return true;
		}
	}

	public BuildDrawNode(BuildEntity be)
		: base(be, "Drawing")
	{
		DrawingOverlay.SetTransform(be.Position, be.Orientation);
	}

	public override void SetTransform(in Vector3 position, in Quaternion orientation)
	{
		base.SetTransform(in position, in orientation);
		DrawingOverlay.SetTransform(in WorldPosition, in WorldOrientation);
	}

	public override void UpdateBounds()
	{
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		if (Shapes != null)
		{
			for (int i = 0; i < Shapes.Length; i++)
			{
				BuildDrawShape buildDrawShape = Shapes[i];
				if (buildDrawShape != null)
				{
					BoundingBox boundingBox = buildDrawShape.BoundingBox;
					vector = Vector3.Min(vector, boundingBox.Minimum);
					vector2 = Vector3.Max(vector2, boundingBox.Maximum);
				}
			}
		}
		if (vector.X > vector2.X)
		{
			BoundingBox = default;
		}
		else
		{
			BoundingBox = new BoundingBox(vector, vector2);
		}
	}

	public override void UpdateWorldTransform()
	{
		base.UpdateWorldTransform();
		DrawingOverlay.SetTransform(in WorldPosition, in WorldOrientation);
	}

	public BuildDrawShape GetLastShape()
	{
		if (Shapes == null)
		{
			return null;
		}
		if (Shapes.Length == 0)
		{
			return null;
		}
		return Shapes[Shapes.Length - 1];
	}

	public BuildDrawShape CreateShape()
	{
		BuildDrawShape item = new BuildDrawShape
		{
			DrawNode = this
		};
		item.Index = Shapes?.Length ?? 0;
		ArrayUtil.Append(ref Shapes, in item);
		return item;
	}

	public void DeleteShape(BuildDrawShape s)
	{
		ArrayUtil.Delete(ref Shapes, in s);
		if (Shapes == null)
		{
			return;
		}
		for (int i = 0; i < Shapes.Length; i++)
		{
			BuildDrawShape buildDrawShape = Shapes[i];
			if (buildDrawShape != null)
			{
				buildDrawShape.Index = i;
			}
		}
	}

	public void UpdateGeometry()
	{
		UpdateBounds();
		Validate();
		DrawingOverlay.SetDrawing(this);
		BuildGeometry();
		if (BuildEntity != null && FinalShape != null)
		{
			BuildEntity.EnsurePiece();
			BuildEntity.Piece?.UpdateBounds();
			BuildEntity.UpdateBounds();
		}
	}

	public bool Validate()
	{
		if (Shapes == null)
		{
			return false;
		}
		if (Shapes.Length == 0)
		{
			return false;
		}
		bool result = true;
		for (int i = 0; i < Shapes.Length; i++)
		{
			Shapes[i]?.ResetValidation();
		}
		for (int j = 0; j < Shapes.Length; j++)
		{
			BuildDrawShape buildDrawShape = Shapes[j];
			if (buildDrawShape == null)
			{
				continue;
			}
			if (!buildDrawShape.Validate())
			{
				result = false;
			}
			for (int k = j + 1; k < Shapes.Length; k++)
			{
				BuildDrawShape buildDrawShape2 = Shapes[k];
				if (buildDrawShape2 != null && !buildDrawShape.Validate(buildDrawShape2))
				{
					result = false;
				}
			}
		}
		return result;
	}

	public BuildDrawPoint FindPoint(in Vector3 p, float tolerance)
	{
		if (Shapes == null)
		{
			return null;
		}
		BuildDrawShape[] shapes = Shapes;
		foreach (BuildDrawShape buildDrawShape in shapes)
		{
			if (buildDrawShape == null || buildDrawShape.Points == null)
			{
				continue;
			}
			BuildDrawPoint[] points = buildDrawShape.Points;
			foreach (BuildDrawPoint buildDrawPoint in points)
			{
				Vector3 vector = buildDrawPoint.Position - new Vector3(tolerance);
				Vector3 vector2 = buildDrawPoint.Position + new Vector3(tolerance);
				if (!(p.X < vector.X) && !(p.X > vector2.X) && !(p.Y < vector.Y) && !(p.Y > vector2.Y))
				{
					return buildDrawPoint;
				}
			}
		}
		return null;
	}

	public override void BuildGeometry()
	{
		List<(Vector2, int, int)> pointList = new List<(Vector2, int, int)>();
		HashSet<(int, int)> edgeSet = new HashSet<(int, int)>();
		if (Shapes != null)
		{
			BuildDrawShape[] shapes = Shapes;
			foreach (BuildDrawShape buildDrawShape in shapes)
			{
				if (buildDrawShape == null)
				{
					continue;
				}
				BuildDrawPoint[] points = buildDrawShape.Points;
				if (points == null || points.Length < 2)
				{
					continue;
				}
				int num = points.Length - 1;
				int count = pointList.Count;
				for (int j = 0; j < points.Length; j++)
				{
					BuildDrawPoint buildDrawPoint = points[j];
					if (buildDrawPoint != null)
					{
						Vector2 item = buildDrawPoint.Position.XY();
						points[(j == 0) ? num : (j - 1)]?.Position.XY();
						points[(j != num) ? (j + 1) : 0]?.Position.XY();
						if (buildDrawPoint.Type == BuildDrawPointType.Line)
						{
							int count2 = pointList.Count;
							int item2 = ((j == 0) ? (count + num) : (count2 - 1));
							int num2 = ((j == num) ? count : (count2 + 1));
							pointList.Add((item, item2, num2));
							edgeSet.Add((count2, num2));
						}
					}
				}
			}
		}
		if (pointList.Count < 3)
		{
			return;
		}
		tryConnectPoints(0.6f);
		tryConnectPoints(0f);
		int[] array = new int[pointList.Count];
		int[] array2 = new int[pointList.Count];
		int num3 = 0;
		foreach (var item11 in edgeSet)
		{
			array[item11.Item1]++;
			array[item11.Item2]++;
		}
		for (int k = 0; k < pointList.Count; k++)
		{
			array2[k] = num3;
			num3 += array[k];
		}
		int[] array3 = new int[num3];
		Array.Clear(array);
		foreach (var item12 in edgeSet)
		{
			int num4 = array[item12.Item1];
			int num5 = array[item12.Item2];
			int num6 = array2[item12.Item1];
			int num7 = array2[item12.Item2];
			array3[num6 + num4] = item12.Item2;
			array3[num7 + num5] = item12.Item1;
			array[item12.Item1] = num4 + 1;
			array[item12.Item2] = num5 + 1;
		}
		HashSet<(int, int, int)> triSet = new HashSet<(int, int, int)>();
		foreach (var item13 in edgeSet)
		{
			int num8 = array[item13.Item1];
			int num9 = array[item13.Item2];
			int num10 = array2[item13.Item1];
			int num11 = array2[item13.Item2];
			for (int l = 0; l < num8; l++)
			{
				int num12 = array3[num10 + l];
				if (edgeExists(item13.Item2, num12))
				{
					tryAddTri(item13.Item1, item13.Item2, num12);
				}
			}
			for (int m = 0; m < num9; m++)
			{
				int num13 = array3[num11 + m];
				if (edgeExists(item13.Item1, num13))
				{
					tryAddTri(item13.Item1, item13.Item2, num13);
				}
			}
		}
		ushort[] array4 = new ushort[triSet.Count * 3];
		int num14 = 0;
		foreach (var item14 in triSet)
		{
			array4[num14++] = (ushort)item14.Item1;
			array4[num14++] = (ushort)item14.Item2;
			array4[num14++] = (ushort)item14.Item3;
		}
		ShapeVertex[] array5 = new ShapeVertex[pointList.Count];
		for (int n = 0; n < pointList.Count; n++)
		{
			ref ShapeVertex reference = ref array5[n];
			Vector2 item3 = pointList[n].Item1;
			reference.Position = new Vector4(item3.X, item3.Y, 0f, 1f);
			reference.Normal = Vector3.UnitZ;
			reference.Tangent = Vector4.UnitX;
			reference.Texcoord = item3;
			reference.Colour = Colour.White;
		}
		if (FinalShape == null)
		{
			FinalShape = Shape.Create("DrawNodeShape", array5, array4);
		}
		else
		{
			FinalShape.SetVertices(array5);
			FinalShape.SetIndices(array4);
			FinalShape.UpdateBounds();
			FinalShape.BuildBVH();
			FinalShape.UpdateType = MeshUpdateType.Full;
			FinalShape.UpdateThisFrame = true;
		}
		if (FinalModel == null)
		{
			FinalModel = new Model(FinalShape);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		static bool angleBetween(float a, float b1, float b2)
		{
			while (b1 < b2)
			{
				b1 += (float)Math.PI * 2f;
			}
			while (a < b2)
			{
				a += (float)Math.PI * 2f;
			}
			while (a > b1)
			{
				a -= (float)Math.PI * 2f;
			}
			if (a < b1)
			{
				return a > b2;
			}
			return false;
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		static float angleDiffAbs(float a1, float a2)
		{
			return MathF.Abs(FloatUtil.AngleDiff(a1, a2));
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		bool edgeExists(int num15, int num16)
		{
			if (num15 == num16)
			{
				return false;
			}
			if (edgeSet.Contains((num15, num16)))
			{
				return true;
			}
			if (edgeSet.Contains((num16, num15)))
			{
				return true;
			}
			return false;
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		static float lineAngle(in Vector2 p1, in Vector2 p2)
		{
			return MathF.Atan2(p2.Y - p1.Y, p2.X - p1.X) + (float)Math.PI;
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		void tryAddTri(int num15, int num16, int num17)
		{
			if (!triSet.Contains((num15, num16, num17)) && !triSet.Contains((num15, num17, num16)) && !triSet.Contains((num16, num15, num17)) && !triSet.Contains((num16, num17, num15)) && !triSet.Contains((num17, num15, num16)) && !triSet.Contains((num17, num16, num15)))
			{
				Vector2 item4 = pointList[num15].Item1;
				Vector2 item5 = pointList[num16].Item1;
				Vector2 item6 = pointList[num17].Item1;
				Vector3 safeNormal = new Vector3(item4 - item6, 0f).GetSafeNormal(default(Vector3));
				Vector3 safeNormal2 = new Vector3(item5 - item6, 0f).GetSafeNormal(default(Vector3));
				if (Vector3.Cross(safeNormal, safeNormal2).Z > 0f)
				{
					triSet.Add((num15, num16, num17));
				}
				else
				{
					triSet.Add((num15, num17, num16));
				}
			}
		}
		void tryConnectPoints(float thresh)
		{
			List<(int, float, float)> list = new List<(int, float, float)>();
			for (int num15 = 0; num15 < pointList.Count; num15++)
			{
				list.Clear();
				Vector2 p = pointList[num15].Item1;
				int item4 = pointList[num15].Item2;
				int item5 = pointList[num15].Item3;
				Vector2 p2 = pointList[item4].Item1;
				Vector2 p3 = pointList[item5].Item1;
				float num16 = lineAngle(in p, in p2);
				float num17 = lineAngle(in p, in p3);
				for (int num18 = num15 + 1; num18 < pointList.Count; num18++)
				{
					if (!edgeSet.Contains((num15, num18)) && !edgeSet.Contains((num18, num15)) && num18 != item5 && num18 != item4)
					{
						Vector2 p4 = pointList[num18].Item1;
						float num19 = lineAngle(in p, in p4);
						if (!(angleDiffAbs(num19, num16) <= thresh) && !(angleDiffAbs(num19, num17) <= thresh) && angleBetween(num19, num16, num17))
						{
							bool flag = false;
							Vector2 p5;
							foreach (var item15 in edgeSet)
							{
								if (item15.Item1 != num15 && item15.Item1 != num18 && item15.Item2 != num15 && item15.Item2 != num18)
								{
									Vector2 v = pointList[item15.Item1].Item1;
									Vector2 v2 = pointList[item15.Item2].Item1;
									if (LineMath.SegmentSegmentIntersection(in p, in p4, in v, in v2, out p5))
									{
										flag = true;
										break;
									}
								}
							}
							if (!flag)
							{
								int item6 = num18;
								p5 = p4 - p;
								list.Add((item6, num19, p5.Length()));
							}
						}
					}
				}
				for (int num20 = 0; num20 < list.Count; num20++)
				{
					int item7 = list[num20].Item1;
					float item8 = list[num20].Item2;
					float item9 = list[num20].Item3;
					if (thresh > 0f)
					{
						bool flag2 = false;
						for (int num21 = num20 + 1; num21 < list.Count; num21++)
						{
							float item10 = list[num21].Item2;
							if (list[num21].Item3 < item9 && angleDiffAbs(item10, item8) < thresh)
							{
								flag2 = true;
								break;
							}
						}
						if (flag2)
						{
							continue;
						}
					}
					edgeSet.Add((num15, item7));
				}
			}
		}
	}
}
