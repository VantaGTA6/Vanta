using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class BuildDrawShape : BaseObject
{
	public BuildDrawNode DrawNode;

	public BuildDrawPoint[] Points;

	public bool IsClosed;

	public BoundingBox BoundingBox;

	public bool IsEmpty
	{
		get
		{
			if (Points != null)
			{
				return Points.Length == 0;
			}
			return true;
		}
	}

	public BuildDrawPoint GetLastPoint()
	{
		if (Points == null)
		{
			return null;
		}
		if (Points.Length == 0)
		{
			return null;
		}
		return Points[Points.Length - 1];
	}

	public BuildDrawPoint CreatePoint(in Vector3 p)
	{
		BuildDrawPoint item = new BuildDrawPoint
		{
			Shape = this,
			Position = p
		};
		item.Index = Points?.Length ?? 0;
		ArrayUtil.Append(ref Points, in item);
		UpdateBounds();
		return item;
	}

	public void DeletePoint(BuildDrawPoint p)
	{
		ArrayUtil.Delete(ref Points, in p);
		if (Points == null)
		{
			return;
		}
		for (int i = 0; i < Points.Length; i++)
		{
			BuildDrawPoint buildDrawPoint = Points[i];
			if (buildDrawPoint != null)
			{
				buildDrawPoint.Index = i;
			}
		}
		UpdateBounds();
	}

	public bool TryCloseShape(in Vector3 p, float tolerance)
	{
		if (Points == null)
		{
			return false;
		}
		if (Points.Length < 3)
		{
			return false;
		}
		BuildDrawPoint buildDrawPoint = Points[0];
		if (buildDrawPoint == null)
		{
			return false;
		}
		Vector3 vector = buildDrawPoint.Position - new Vector3(tolerance);
		Vector3 vector2 = buildDrawPoint.Position + new Vector3(tolerance);
		if (p.X < vector.X)
		{
			return false;
		}
		if (p.X > vector2.X)
		{
			return false;
		}
		if (p.Y < vector.Y)
		{
			return false;
		}
		if (p.Y > vector2.Y)
		{
			return false;
		}
		IsClosed = true;
		return true;
	}

	public void ReOpenShape()
	{
		IsClosed = false;
	}

	public void UpdateBounds()
	{
		if (Points == null || Points.Length == 0)
		{
			BoundingBox = default;
			return;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int i = 0; i < Points.Length; i++)
		{
			BuildDrawPoint buildDrawPoint = Points[i];
			if (buildDrawPoint != null)
			{
				vector = Vector3.Min(vector, buildDrawPoint.Position);
				vector2 = Vector3.Max(vector2, buildDrawPoint.Position);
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

	public void ResetValidation()
	{
		if (Points == null || Points.Length == 0)
		{
			return;
		}
		for (int i = 0; i < Points.Length; i++)
		{
			BuildDrawPoint buildDrawPoint = Points[i];
			if (buildDrawPoint != null)
			{
				buildDrawPoint.IsValid = true;
			}
		}
	}

	public bool Validate()
	{
		if (Points == null)
		{
			return false;
		}
		if (Points.Length == 0)
		{
			return false;
		}
		bool result = true;
		for (int i = 0; i < Points.Length; i++)
		{
			int num = i + 1;
			if (num >= Points.Length)
			{
				num = 0;
			}
			BuildDrawPoint buildDrawPoint = Points[i];
			BuildDrawPoint buildDrawPoint2 = Points[num];
			if (buildDrawPoint == null || buildDrawPoint2 == null)
			{
				continue;
			}
			int num2 = Points.Length - ((i == 0) ? 1 : 0);
			for (int j = i + 2; j < num2; j++)
			{
				num = j + 1;
				if (num >= Points.Length)
				{
					num = 0;
				}
				BuildDrawPoint buildDrawPoint3 = Points[j];
				BuildDrawPoint buildDrawPoint4 = Points[num];
				if (buildDrawPoint3 != null && buildDrawPoint4 != null && SegmentsIntersect(buildDrawPoint, buildDrawPoint2, buildDrawPoint3, buildDrawPoint4))
				{
					buildDrawPoint.IsValid = false;
					buildDrawPoint3.IsValid = false;
					result = false;
				}
			}
		}
		return result;
	}

	public bool Validate(BuildDrawShape other)
	{
		if (Points == null)
		{
			return false;
		}
		if (Points.Length == 0)
		{
			return false;
		}
		BuildDrawPoint[] array = other?.Points;
		if (array == null)
		{
			return false;
		}
		if (array.Length == 0)
		{
			return false;
		}
		bool result = true;
		for (int i = 0; i < Points.Length; i++)
		{
			int num = i + 1;
			if (num >= Points.Length)
			{
				num = 0;
			}
			BuildDrawPoint buildDrawPoint = Points[i];
			BuildDrawPoint buildDrawPoint2 = Points[num];
			if (buildDrawPoint == null || buildDrawPoint2 == null)
			{
				continue;
			}
			for (int j = 0; j < array.Length; j++)
			{
				num = j + 1;
				if (num >= array.Length)
				{
					num = 0;
				}
				BuildDrawPoint buildDrawPoint3 = array[j];
				BuildDrawPoint buildDrawPoint4 = array[num];
				if (buildDrawPoint3 != null && buildDrawPoint4 != null && SegmentsIntersect(buildDrawPoint, buildDrawPoint2, buildDrawPoint3, buildDrawPoint4))
				{
					buildDrawPoint.IsValid = false;
					buildDrawPoint3.IsValid = false;
					result = false;
				}
			}
		}
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool SegmentsIntersect(BuildDrawPoint p1, BuildDrawPoint p2, BuildDrawPoint p3, BuildDrawPoint p4)
	{
		BuildDrawPointType type = p1.Type;
		BuildDrawPointType type2 = p3.Type;
		Vector2 v = p1.Position.XY();
		Vector2 v2 = p2.Position.XY();
		Vector2 v3 = p3.Position.XY();
		Vector2 v4 = p4.Position.XY();
		Vector2 p5;
		return type switch
		{
			BuildDrawPointType.Line => type2 switch
			{
				BuildDrawPointType.Line => LineMath.SegmentSegmentIntersection(in v, in v2, in v3, in v4, out p5), 
				BuildDrawPointType.Arc => false, 
				_ => false, 
			}, 
			BuildDrawPointType.Arc => type2 switch
			{
				BuildDrawPointType.Line => false, 
				BuildDrawPointType.Arc => false, 
				_ => false, 
			}, 
			_ => false, 
		};
	}
}
