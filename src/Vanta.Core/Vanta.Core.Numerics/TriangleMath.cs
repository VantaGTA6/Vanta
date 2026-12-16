using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class TriangleMath
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float AreaPart(ref Vector3 v1, ref Vector3 v2, ref Vector3 v3, out float angle)
	{
		Vector3 value = v2 - v1;
		Vector3 value2 = v3 - v1;
		Vector3 vector = Vector3.Normalize(value);
		Vector3 vector2 = Vector3.Normalize(value2);
		float num = value.Length();
		float num2 = value2.Length();
		float x = MathF.Acos(Vector3.Dot(vector, vector2));
		float result = 0.5f * num * num2 * MathF.Sin(x);
		angle = MathF.Abs(x);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Area(ref Vector3 v1, ref Vector3 v2, ref Vector3 v3)
	{
		float num = AreaPart(ref v1, ref v2, ref v3, out var angle);
		float result = AreaPart(ref v2, ref v3, ref v1, out var angle2);
		float num2 = AreaPart(ref v3, ref v1, ref v2, out var angle3);
		float num3 = (float)Math.PI;
		float num4 = Math.Min(angle, Math.Abs(angle - num3));
		float num5 = Math.Min(angle2, Math.Abs(angle2 - num3));
		float num6 = Math.Min(angle3, Math.Abs(angle3 - num3));
		if (num4 >= num5 && num != 0f)
		{
			if (num4 >= num6 || num2 == 0f)
			{
				return num;
			}
			return num2;
		}
		if (num5 >= num6 || num2 == 0f)
		{
			return result;
		}
		return num2;
	}
}
