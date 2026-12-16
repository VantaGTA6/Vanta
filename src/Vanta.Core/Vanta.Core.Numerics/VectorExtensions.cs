using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Numerics;

public static class VectorExtensions
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Abs(this Vector2 v)
	{
		return new Vector2(MathF.Abs(v.X), MathF.Abs(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Exp(this Vector2 v)
	{
		return new Vector2(MathF.Exp(v.X), MathF.Exp(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Pow(this Vector2 v, float f)
	{
		return new Vector2(MathF.Pow(v.X, f), MathF.Pow(v.Y, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Sign(this Vector2 v)
	{
		return new Vector2(MathF.Sign(v.X), MathF.Sign(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Clamp(this Vector2 v, float min, float max)
	{
		return new Vector2(Math.Min(Math.Max(v.X, min), max), Math.Min(Math.Max(v.Y, min), max));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Saturate(this Vector2 v)
	{
		return new Vector2(Math.Min(Math.Max(v.X, 0f), 1f), Math.Min(Math.Max(v.Y, 0f), 1f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Min(this Vector2 v, float f)
	{
		return new Vector2(Math.Min(v.X, f), Math.Min(v.Y, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Max(this Vector2 v, float f)
	{
		return new Vector2(Math.Max(v.X, f), Math.Max(v.Y, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Floor(this Vector2 v)
	{
		return new Vector2(MathF.Floor(v.X), MathF.Floor(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Ceiling(this Vector2 v)
	{
		return new Vector2(MathF.Ceiling(v.X), MathF.Ceiling(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Frac(this Vector2 v)
	{
		return v - new Vector2(MathF.Floor(v.X), MathF.Floor(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Mod(this Vector2 v, Vector2 m)
	{
		return new Vector2(v.X % m.X, v.Y % m.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Round(this Vector2 v)
	{
		return new Vector2(MathF.Round(v.X), MathF.Round(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 QuantizeUp(this Vector2 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Ceiling() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 QuantizeDown(this Vector2 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Floor() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 QuantizeRound(this Vector2 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Round() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 XY(this Vector3 v)
	{
		return new Vector2(v.X, v.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 XY(this Vector4 v)
	{
		return new Vector2(v.X, v.Y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Select(this Vector2 control, Vector2 v1, Vector2 v2)
	{
		Vector2 result = default;
		result.X = ((control.X == 0f) ? v1.X : v2.X);
		result.Y = ((control.Y == 0f) ? v1.Y : v2.Y);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SmoothStep(this Vector2 v)
	{
		return new Vector2(FloatUtil.SmoothStep(v.X), FloatUtil.SmoothStep(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SmoothStepInv(this Vector2 v)
	{
		return new Vector2(FloatUtil.SmoothStepInv(v.X), FloatUtil.SmoothStepInv(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Sanitize(this Vector2 v)
	{
		return new Vector2(FloatUtil.Sanitize(v.X), FloatUtil.Sanitize(v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SafeDivide(this Vector2 v, in Vector2 denom, in Vector2 defaultVal = default(Vector2), float epsilon2 = 1E-10f)
	{
		Vector2 vector = denom * denom;
		float x = ((vector.X < epsilon2) ? defaultVal.X : (v.X / denom.X));
		float y = ((vector.Y < epsilon2) ? defaultVal.Y : (v.Y / denom.Y));
		return new Vector2(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 GetSafeNormal(this Vector2 v, in Vector2 defaultVal = default(Vector2), float epsilon2 = 1E-08f)
	{
		float num = v.LengthSquared();
		if (num == 1f)
		{
			return v;
		}
		if (num < epsilon2)
		{
			return defaultVal;
		}
		float num2 = 1f / MathF.Sqrt(num);
		return v * num2;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 GreaterThan(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X > m.X) ? 1 : 0, (v.Y > m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 GreaterEqual(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X >= m.X) ? 1 : 0, (v.Y >= m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 LessThan(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X < m.X) ? 1 : 0, (v.Y < m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 LessEqual(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X <= m.X) ? 1 : 0, (v.Y <= m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 Equal(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X == m.X) ? 1 : 0, (v.Y == m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 NotEqual(this Vector2 v, Vector2 m)
	{
		return new Vector2((v.X != m.X) ? 1 : 0, (v.Y != m.Y) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int CompareTo(this Vector2 a, Vector2 b)
	{
		int num = a.X.CompareTo(b.X);
		if (num != 0)
		{
			return num;
		}
		num = a.Y.CompareTo(b.Y);
		if (num != 0)
		{
			return num;
		}
		return 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(this Vector2 v)
	{
		if (float.IsFinite(v.X))
		{
			return float.IsFinite(v.Y);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Abs(this Vector3 v)
	{
		return new Vector3(MathF.Abs(v.X), MathF.Abs(v.Y), MathF.Abs(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Exp(this Vector3 v)
	{
		return new Vector3(MathF.Exp(v.X), MathF.Exp(v.Y), MathF.Exp(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Pow(this Vector3 v, float f)
	{
		return new Vector3(MathF.Pow(v.X, f), MathF.Pow(v.Y, f), MathF.Pow(v.Z, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Sign(this Vector3 v)
	{
		return new Vector3(MathF.Sign(v.X), MathF.Sign(v.Y), MathF.Sign(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Clamp(this Vector3 v, float min, float max)
	{
		return new Vector3(Math.Min(Math.Max(v.X, min), max), Math.Min(Math.Max(v.Y, min), max), Math.Min(Math.Max(v.Z, min), max));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Saturate(this Vector3 v)
	{
		return new Vector3(Math.Min(Math.Max(v.X, 0f), 1f), Math.Min(Math.Max(v.Y, 0f), 1f), Math.Min(Math.Max(v.Z, 0f), 1f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Min(this Vector3 v, float f)
	{
		return new Vector3(Math.Min(v.X, f), Math.Min(v.Y, f), Math.Min(v.Z, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Max(this Vector3 v, float f)
	{
		return new Vector3(Math.Max(v.X, f), Math.Max(v.Y, f), Math.Max(v.Z, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Floor(this Vector3 v)
	{
		return new Vector3(MathF.Floor(v.X), MathF.Floor(v.Y), MathF.Floor(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Ceiling(this Vector3 v)
	{
		return new Vector3(MathF.Ceiling(v.X), MathF.Ceiling(v.Y), MathF.Ceiling(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Frac(this Vector3 v)
	{
		return v - new Vector3(MathF.Floor(v.X), MathF.Floor(v.Y), MathF.Floor(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Mod(this Vector3 v, Vector3 m)
	{
		return new Vector3(v.X % m.X, v.Y % m.Y, v.Z % m.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Round(this Vector3 v)
	{
		return new Vector3(MathF.Round(v.X), MathF.Round(v.Y), MathF.Round(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 QuantizeUp(this Vector3 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Ceiling() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 QuantizeDown(this Vector3 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Floor() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 QuantizeRound(this Vector3 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Round() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 XYZ(this Vector4 v)
	{
		return new Vector3(v.X, v.Y, v.Z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Select(this Vector3 control, Vector3 v1, Vector3 v2)
	{
		Vector3 result = default;
		result.X = ((control.X == 0f) ? v1.X : v2.X);
		result.Y = ((control.Y == 0f) ? v1.Y : v2.Y);
		result.Z = ((control.Z == 0f) ? v1.Z : v2.Z);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 SmoothStep(this Vector3 v)
	{
		return new Vector3(FloatUtil.SmoothStep(v.X), FloatUtil.SmoothStep(v.Y), FloatUtil.SmoothStep(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 SmoothStepInv(this Vector3 v)
	{
		return new Vector3(FloatUtil.SmoothStepInv(v.X), FloatUtil.SmoothStepInv(v.Y), FloatUtil.SmoothStepInv(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Sanitize(this Vector3 v)
	{
		return new Vector3(FloatUtil.Sanitize(v.X), FloatUtil.Sanitize(v.Y), FloatUtil.Sanitize(v.Z));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 SafeDivide(this Vector3 v, in Vector3 denom, in Vector3 defaultVal = default(Vector3), float epsilon2 = 1E-10f)
	{
		Vector3 vector = denom * denom;
		float x = ((vector.X < epsilon2) ? defaultVal.X : (v.X / denom.X));
		float y = ((vector.Y < epsilon2) ? defaultVal.Y : (v.Y / denom.Y));
		float z = ((vector.Z < epsilon2) ? defaultVal.Z : (v.Z / denom.Z));
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetSafeNormal(this Vector3 v, in Vector3 defaultVal = default(Vector3), float epsilon2 = 1E-08f)
	{
		float num = v.LengthSquared();
		if (num == 1f)
		{
			return v;
		}
		if (num < epsilon2)
		{
			return defaultVal;
		}
		float num2 = 1f / MathF.Sqrt(num);
		return v * num2;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetPerpVecNorm(this Vector3 n)
	{
		return Vector3.Normalize(n.GetPerpVec());
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetPerpVec(this Vector3 n)
	{
		float num = MathF.Abs(n.X);
		float num2 = MathF.Abs(n.Y);
		float num3 = MathF.Abs(n.Z);
		if (num < num2 && num < num3)
		{
			return Vector3.Cross(n, Vector3.UnitX);
		}
		if (num2 < num3)
		{
			return Vector3.Cross(n, Vector3.UnitY);
		}
		return Vector3.Cross(n, Vector3.UnitZ);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GetAxisVec(this Vector3 n)
	{
		float num = MathF.Abs(n.X);
		float num2 = MathF.Abs(n.Y);
		float num3 = MathF.Abs(n.Z);
		if (num >= num2 && num >= num3)
		{
			return Vector3.UnitX;
		}
		if (num2 >= num3)
		{
			return Vector3.UnitY;
		}
		return Vector3.UnitZ;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GreaterThan(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X > m.X) ? 1 : 0, (v.Y > m.Y) ? 1 : 0, (v.Z > m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 GreaterEqual(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X >= m.X) ? 1 : 0, (v.Y >= m.Y) ? 1 : 0, (v.Z >= m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 LessThan(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X < m.X) ? 1 : 0, (v.Y < m.Y) ? 1 : 0, (v.Z < m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 LessEqual(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X <= m.X) ? 1 : 0, (v.Y <= m.Y) ? 1 : 0, (v.Z <= m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 Equal(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X == m.X) ? 1 : 0, (v.Y == m.Y) ? 1 : 0, (v.Z == m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 NotEqual(this Vector3 v, Vector3 m)
	{
		return new Vector3((v.X != m.X) ? 1 : 0, (v.Y != m.Y) ? 1 : 0, (v.Z != m.Z) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int CompareTo(this Vector3 a, Vector3 b)
	{
		int num = a.X.CompareTo(b.X);
		if (num != 0)
		{
			return num;
		}
		num = a.Y.CompareTo(b.Y);
		if (num != 0)
		{
			return num;
		}
		num = a.Z.CompareTo(b.Z);
		if (num != 0)
		{
			return num;
		}
		return 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(this Vector3 v)
	{
		if (float.IsFinite(v.X) && float.IsFinite(v.Y))
		{
			return float.IsFinite(v.Z);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Abs(this Vector4 v)
	{
		return new Vector4(MathF.Abs(v.X), MathF.Abs(v.Y), MathF.Abs(v.Z), MathF.Abs(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Exp(this Vector4 v)
	{
		return new Vector4(MathF.Exp(v.X), MathF.Exp(v.Y), MathF.Exp(v.Z), MathF.Exp(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Pow(this Vector4 v, float f)
	{
		return new Vector4(MathF.Pow(v.X, f), MathF.Pow(v.Y, f), MathF.Pow(v.Z, f), MathF.Pow(v.W, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Sign(this Vector4 v)
	{
		return new Vector4(MathF.Sign(v.X), MathF.Sign(v.Y), MathF.Sign(v.Z), MathF.Sign(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Clamp(this Vector4 v, float min, float max)
	{
		return new Vector4(Math.Min(Math.Max(v.X, min), max), Math.Min(Math.Max(v.Y, min), max), Math.Min(Math.Max(v.Z, min), max), Math.Min(Math.Max(v.W, min), max));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Saturate(this Vector4 v)
	{
		return new Vector4(Math.Min(Math.Max(v.X, 0f), 1f), Math.Min(Math.Max(v.Y, 0f), 1f), Math.Min(Math.Max(v.Z, 0f), 1f), Math.Min(Math.Max(v.W, 0f), 1f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Min(this Vector4 v, float f)
	{
		return new Vector4(Math.Min(v.X, f), Math.Min(v.Y, f), Math.Min(v.Z, f), Math.Min(v.W, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Max(this Vector4 v, float f)
	{
		return new Vector4(Math.Max(v.X, f), Math.Max(v.Y, f), Math.Max(v.Z, f), Math.Max(v.W, f));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Floor(this Vector4 v)
	{
		return new Vector4(MathF.Floor(v.X), MathF.Floor(v.Y), MathF.Floor(v.Z), MathF.Floor(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Ceiling(this Vector4 v)
	{
		return new Vector4(MathF.Ceiling(v.X), MathF.Ceiling(v.Y), MathF.Ceiling(v.Z), MathF.Ceiling(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Frac(this Vector4 v)
	{
		return v - new Vector4(MathF.Floor(v.X), MathF.Floor(v.Y), MathF.Floor(v.Z), MathF.Floor(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Mod(this Vector4 v, Vector4 m)
	{
		return new Vector4(v.X % m.X, v.Y % m.Y, v.Z % m.Z, v.W % m.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Round(this Vector4 v)
	{
		return new Vector4(MathF.Round(v.X), MathF.Round(v.Y), MathF.Round(v.Z), MathF.Round(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 QuantizeUp(this Vector4 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Ceiling() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 QuantizeDown(this Vector4 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Floor() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 QuantizeRound(this Vector4 v, float size)
	{
		if (size != 0f)
		{
			return (v / size).Round() * size;
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Select(this Vector4 control, Vector4 v1, Vector4 v2)
	{
		Vector4 result = default;
		result.X = ((control.X == 0f) ? v1.X : v2.X);
		result.Y = ((control.Y == 0f) ? v1.Y : v2.Y);
		result.Z = ((control.Z == 0f) ? v1.Z : v2.Z);
		result.W = ((control.W == 0f) ? v1.W : v2.W);
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 SmoothStep(this Vector4 v)
	{
		return new Vector4(FloatUtil.SmoothStep(v.X), FloatUtil.SmoothStep(v.Y), FloatUtil.SmoothStep(v.Z), FloatUtil.SmoothStep(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 SmoothStepInv(this Vector4 v)
	{
		return new Vector4(FloatUtil.SmoothStepInv(v.X), FloatUtil.SmoothStepInv(v.Y), FloatUtil.SmoothStepInv(v.Z), FloatUtil.SmoothStepInv(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Sanitize(this Vector4 v)
	{
		return new Vector4(FloatUtil.Sanitize(v.X), FloatUtil.Sanitize(v.Y), FloatUtil.Sanitize(v.Z), FloatUtil.Sanitize(v.W));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 SafeDivide(this Vector4 v, in Vector4 denom, in Vector4 defaultVal = default(Vector4), float epsilon2 = 1E-10f)
	{
		Vector4 vector = denom * denom;
		float x = ((vector.X < epsilon2) ? defaultVal.X : (v.X / denom.X));
		float y = ((vector.Y < epsilon2) ? defaultVal.Y : (v.Y / denom.Y));
		float z = ((vector.Z < epsilon2) ? defaultVal.Z : (v.Z / denom.Z));
		float w = ((vector.W < epsilon2) ? defaultVal.W : (v.W / denom.W));
		return new Vector4(x, y, z, w);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 GetSafeNormal(this Vector4 v, in Vector4 defaultVal = default(Vector4), float epsilon2 = 1E-08f)
	{
		float num = v.LengthSquared();
		if (num == 1f)
		{
			return v;
		}
		if (num < epsilon2)
		{
			return defaultVal;
		}
		float num2 = 1f / MathF.Sqrt(num);
		return v * num2;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 GreaterThan(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X > m.X) ? 1 : 0, (v.Y > m.Y) ? 1 : 0, (v.Z > m.Z) ? 1 : 0, (v.W > m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 GreaterEqual(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X >= m.X) ? 1 : 0, (v.Y >= m.Y) ? 1 : 0, (v.Z >= m.Z) ? 1 : 0, (v.W >= m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 LessThan(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X < m.X) ? 1 : 0, (v.Y < m.Y) ? 1 : 0, (v.Z < m.Z) ? 1 : 0, (v.W < m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 LessEqual(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X <= m.X) ? 1 : 0, (v.Y <= m.Y) ? 1 : 0, (v.Z <= m.Z) ? 1 : 0, (v.W <= m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 Equal(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X == m.X) ? 1 : 0, (v.Y == m.Y) ? 1 : 0, (v.Z == m.Z) ? 1 : 0, (v.W == m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 NotEqual(this Vector4 v, Vector4 m)
	{
		return new Vector4((v.X != m.X) ? 1 : 0, (v.Y != m.Y) ? 1 : 0, (v.Z != m.Z) ? 1 : 0, (v.W != m.W) ? 1 : 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Quaternion ToQuaternion(this Vector4 v)
	{
		return new Quaternion(v.X, v.Y, v.Z, v.W);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int CompareTo(this Vector4 a, Vector4 b)
	{
		int num = a.X.CompareTo(b.X);
		if (num != 0)
		{
			return num;
		}
		num = a.Y.CompareTo(b.Y);
		if (num != 0)
		{
			return num;
		}
		num = a.Z.CompareTo(b.Z);
		if (num != 0)
		{
			return num;
		}
		num = a.W.CompareTo(b.W);
		if (num != 0)
		{
			return num;
		}
		return 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(this Vector4 v)
	{
		if (float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z))
		{
			return float.IsFinite(v.W);
		}
		return false;
	}
}
