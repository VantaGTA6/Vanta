using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIIcons
{
	public abstract class UIIcon : Texture
	{
		public UIIcon(string name, ushort size)
		{
			Sampler = TextureSampler.LinearClamp;
			Format = TextureFormat.A8;
			Width = size;
			Height = size;
			Stride = size;
			MipLevels = 1;
			Name = name;
			ImmediateLoad = true;
		}

		public void Init(Vector2[] fillBasicShape, float scale = 1f, float spread = 0.25f)
		{
			ushort width = Width;
			float num = spread * (float)(int)width;
			float num2 = num * 2f;
			int num3 = width * width;
			byte[] array = new byte[num3];
			if (scale != 1f)
			{
				for (int i = 0; i < fillBasicShape.Length; i++)
				{
					fillBasicShape[i] *= scale;
				}
			}
			for (int j = 0; j < num3; j++)
			{
				int num4 = j % width;
				int num5 = j / width;
				Vector2 s = new Vector2(num4, num5);
				float num6 = float.MaxValue;
				int num7 = 0;
				for (int k = 0; k < fillBasicShape.Length; k++)
				{
					Vector2 p = fillBasicShape[(k == 0) ? (fillBasicShape.Length - 1) : (k - 1)];
					Vector2 p2 = fillBasicShape[k];
					float val = LineMath.DistanceFieldTest(in s, in p, in p2, out var winding);
					num6 = Math.Min(num6, val);
					num7 += winding;
				}
				num6 = ((num7 != 0) ? num6 : (0f - num6));
				float num8 = FloatUtil.Saturate((num6 + num) / num2);
				array[j] = (byte)(num8 * 255f);
			}
			Data = array;
		}

		public void Init((Vector2, Vector2)[] lines, float scale = 1f, float thickness = 0.08f, float spread = 0.25f)
		{
			ushort width = Width;
			float num = thickness * (float)(int)width;
			float num2 = spread * (float)(int)width;
			float num3 = num2 * 2f;
			int num4 = width * width;
			byte[] array = new byte[num4];
			if (scale != 1f)
			{
				for (int i = 0; i < lines.Length; i++)
				{
					(Vector2, Vector2) tuple = lines[i];
					lines[i] = (tuple.Item1 * scale, tuple.Item2 * scale);
				}
			}
			for (int j = 0; j < num4; j++)
			{
				int num5 = j % width;
				int num6 = j / width;
				Vector2 v = new Vector2(num5, num6);
				float num7 = float.MaxValue;
				for (int k = 0; k < lines.Length; k++)
				{
					(Vector2, Vector2) tuple2 = lines[k];
					float val = LineMath.PointSegmentDistance(in v, in tuple2.Item1, in tuple2.Item2);
					num7 = Math.Min(num7, val);
				}
				float num8 = FloatUtil.Saturate((num - num7 + num2) / num3);
				array[j] = (byte)(num8 * 255f);
			}
			Data = array;
		}

		public void ConvertDistanceFieldToRGBA(float shadowAmount, Vector2 shadowOffset)
		{
			float min = 0.4f;
			float max = 0.6f;
			float min2 = 0.3f;
			float max2 = 0.6f;
			ushort width = Width;
			_ = 0.25f * (float)(int)width;
			int num = width * width;
			byte[] data = Data;
			byte[] array = new byte[num * 4];
			for (int i = 0; i < num; i++)
			{
				int num2 = i * 4;
				int num3 = i % width;
				int num4 = i / width;
				float x = (float)(int)data[i] / 255f;
				float x2 = 0f;
				if (shadowAmount > 0f)
				{
					x2 = SampleA8((new Vector2(num3, num4) - shadowOffset) / (int)width);
				}
				float num5 = FloatUtil.SmoothStep(min, max, x);
				float num6 = FloatUtil.SmoothStep(min2, max2, x2) * shadowAmount;
				Vector4 vector = new Vector4(num5, num5, num5, FloatUtil.Saturate(num5 + num6));
				array[num2] = Colour.ToByte(vector.X);
				array[num2 + 1] = Colour.ToByte(vector.Y);
				array[num2 + 2] = Colour.ToByte(vector.Z);
				array[num2 + 3] = Colour.ToByte(vector.W);
			}
			Data = array;
			Format = TextureFormat.A8B8G8R8;
			Stride = (ushort)(Width * 4);
		}

		protected void DrawArc((Vector2, Vector2)[] lines, int segcount, float radius, Vector2 center, float g0, float g1, int offset)
		{
			float num = g1 - g0;
			for (int i = 0; i < segcount; i++)
			{
				int num2 = i + 1;
				float num3 = (float)i / (float)segcount;
				float num4 = (float)num2 / (float)segcount;
				Vector2 item = FloatUtil.Circle(g0 + num * num3, radius) + center;
				Vector2 item2 = FloatUtil.Circle(g0 + num * num4, radius) + center;
				lines[i + offset] = (item, item2);
			}
		}

		protected void FillArc(Vector2[] verts, int vcount, float radius, Vector2 center, float g0, float g1, int offset, bool addFinalVert = false)
		{
			float num = g1 - g0;
			int num2 = vcount + (addFinalVert ? 1 : 0);
			for (int i = 0; i < num2; i++)
			{
				float num3 = (float)i / (float)vcount;
				Vector2 vector = FloatUtil.Circle(g0 + num * num3, radius) + center;
				verts[i + offset] = vector;
			}
		}
	}

	public class DropdownArrow : UIIcon
	{
		public enum Direction
		{
			Up,
			Down,
			Left,
			Right
		}

		public static Texture Up = new DropdownArrow(Direction.Up, 14);

		public static Texture Down = new DropdownArrow(Direction.Down, 14);

		public static Texture Left = new DropdownArrow(Direction.Left, 14);

		public static Texture Right = new DropdownArrow(Direction.Right, 14);

		public DropdownArrow(Direction dir = Direction.Down, ushort size = 14)
			: base("DropdownArrow", size)
		{
			Vector2 vector = new Vector2(3f, 6.5f);
			Vector2 vector2 = new Vector2(6.5f, 10.5f);
			Vector2 vector3 = new Vector2(10f, 6.5f);
			switch (dir)
			{
			case Direction.Up:
				vector = new Vector2(10f, 9.5f);
				vector2 = new Vector2(6.5f, 5.5f);
				vector3 = new Vector2(3f, 9.5f);
				break;
			case Direction.Left:
				vector = new Vector2(9.5f, 4f);
				vector2 = new Vector2(5.5f, 7.5f);
				vector3 = new Vector2(9.5f, 11f);
				break;
			case Direction.Right:
				vector = new Vector2(6.5f, 11f);
				vector2 = new Vector2(10.5f, 7.5f);
				vector3 = new Vector2(6.5f, 4f);
				break;
			}
			Vector2[] fillBasicShape = new Vector2[3] { vector, vector2, vector3 };
			Init(fillBasicShape, (float)(int)size / 14f);
		}
	}

	public class CheckMark : UIIcon
	{
		public static Texture Default = new CheckMark(14);

		public CheckMark(ushort size = 14)
			: base("CheckMark", size)
		{
			Vector2 item = new Vector2(2f, 7f);
			Vector2 vector = new Vector2(5f, 10f);
			Vector2 item2 = new Vector2(11f, 3f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[2]
			{
				(item, vector),
				(vector, item2)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class CloseButton : UIIcon
	{
		public static Texture Default = new CloseButton(14);

		public CloseButton(ushort size = 14)
			: base("CloseButton", size)
		{
			Vector2 item = new Vector2(3f, 3f);
			Vector2 item2 = new Vector2(11f, 11f);
			Vector2 item3 = new Vector2(11f, 3f);
			Vector2 item4 = new Vector2(3f, 11f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[2]
			{
				(item, item2),
				(item3, item4)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class MinimiseButton : UIIcon
	{
		public static Texture Default = new MinimiseButton(14);

		public MinimiseButton(ushort size = 14)
			: base("MinimiseButton", size)
		{
			Vector2 item = new Vector2(3f, 9f);
			Vector2 item2 = new Vector2(7f, 5f);
			Vector2 item3 = new Vector2(7f, 5f);
			Vector2 item4 = new Vector2(11f, 9f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[2]
			{
				(item, item2),
				(item3, item4)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class RefreshButton : UIIcon
	{
		public static Texture Default = new RefreshButton(14);

		public RefreshButton(ushort size = 14)
			: base("RefreshButton", size)
		{
			Vector2 center = new Vector2((float)(int)size / 2f) + new Vector2(0f, 0.5f);
			float radius = (float)(int)size * 0.35f;
			int num = 6;
			(Vector2, Vector2)[] array = new (Vector2, Vector2)[num * 2 + 4];
			DrawArc(array, num, radius, center, -0.45f, -0.1f, 0);
			DrawArc(array, num, radius, center, 0.05f, 0.4f, num);
			int num2 = num * 2;
			Vector2 item = array[0].Item1;
			Vector2 item2 = array[num].Item1;
			float num3 = 2f;
			array[num2] = (item, item - new Vector2(0f, num3));
			array[num2 + 1] = (item, item + new Vector2(num3, 0f));
			array[num2 + 2] = (item2, item2 + new Vector2(0f, num3));
			array[num2 + 3] = (item2, item2 - new Vector2(num3, 0f));
			Init(array, (float)(int)size / 14f, 0.07f);
		}
	}

	public class ClearButton : UIIcon
	{
		public static Texture Default = new ClearButton(14);

		public ClearButton(ushort size = 14)
			: base("ClearButton", size)
		{
		}
	}

	public class GoButton : UIIcon
	{
		public static Texture Default = new GoButton(14);

		public GoButton(ushort size = 14)
			: base("GoButton", size)
		{
			Vector2 item = new Vector2(10f, 6f);
			Vector2 item2 = new Vector2(2f, 6f);
			Vector2 item3 = new Vector2(7f, 3f);
			Vector2 item4 = new Vector2(7f, 9f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[3]
			{
				(item, item2),
				(item, item3),
				(item, item4)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class EyeButton : UIIcon
	{
		public static Texture Default = new EyeButton(14);

		public EyeButton(ushort size = 14)
			: base("EyeButton", size)
		{
			Vector2 center = new Vector2((float)(int)size / 2f) + new Vector2(-0f, -1f);
			float num = (float)(int)size * 0.25f;
			float radius = (float)(int)size * 0.12f;
			float num2 = MathF.Sqrt(num * num * 2f);
			Vector2 vector = new Vector2(center.X - num2, center.Y);
			Vector2 vector2 = new Vector2(center.X + num2, center.Y);
			int num3 = 6;
			int num4 = 12;
			int num5 = num3 * 2 + 4;
			(Vector2, Vector2)[] array = new (Vector2, Vector2)[num5 + num4];
			DrawArc(array, num3, num, center, -0.375f, -0.125f, 1);
			DrawArc(array, num3, num, center, 0.125f, 0.375f, num3 + 3);
			array[0] = (vector, array[1].Item1);
			array[num3 + 1] = (array[num3].Item2, vector2);
			array[num3 + 2] = (vector2, array[num3 + 3].Item1);
			array[num3 * 2 + 3] = (array[num3 * 2 + 2].Item2, vector);
			DrawArc(array, num4, radius, center, 0f, 1f, num5);
			Init(array, (float)(int)size / 14f, 0.07f);
		}
	}

	public class CutButton : UIIcon
	{
		public static Texture Default = new CutButton(14);

		public CutButton(ushort size = 14)
			: base("CutButton", size)
		{
			Vector2 vector = new Vector2(4f, 8f);
			Vector2 vector2 = new Vector2(5f, 8f);
			Vector2 vector3 = new Vector2(6f, 9f);
			Vector2 vector4 = new Vector2(6f, 10f);
			Vector2 vector5 = new Vector2(5f, 11f);
			Vector2 vector6 = new Vector2(4f, 11f);
			Vector2 vector7 = new Vector2(3f, 10f);
			Vector2 vector8 = new Vector2(3f, 9f);
			Vector2 vector9 = new Vector2(9f, 8f);
			Vector2 vector10 = new Vector2(10f, 8f);
			Vector2 vector11 = new Vector2(11f, 9f);
			Vector2 vector12 = new Vector2(11f, 10f);
			Vector2 vector13 = new Vector2(10f, 11f);
			Vector2 vector14 = new Vector2(9f, 11f);
			Vector2 vector15 = new Vector2(8f, 10f);
			Vector2 vector16 = new Vector2(8f, 9f);
			Vector2 vector17 = new Vector2(6f, 6f);
			Vector2 vector18 = new Vector2(8f, 6f);
			Vector2 vector19 = new Vector2(8f, 8f);
			Vector2 vector20 = new Vector2(6f, 8f);
			Vector2 item = new Vector2(6f, 6f);
			Vector2 vector21 = new Vector2(4f, 2.5f);
			Vector2 vector22 = new Vector2(4.25f, 1f);
			Vector2 item2 = new Vector2(6.5f, 6f);
			Vector2 item3 = new Vector2(8f, 6f);
			Vector2 vector23 = new Vector2(10f, 2.5f);
			Vector2 vector24 = new Vector2(9.75f, 1f);
			Vector2 item4 = new Vector2(7.5f, 6f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[26]
			{
				(vector, vector2),
				(vector2, vector3),
				(vector3, vector4),
				(vector4, vector5),
				(vector5, vector6),
				(vector6, vector7),
				(vector7, vector8),
				(vector8, vector),
				(vector9, vector10),
				(vector10, vector11),
				(vector11, vector12),
				(vector12, vector13),
				(vector13, vector14),
				(vector14, vector15),
				(vector15, vector16),
				(vector16, vector9),
				(vector17, vector18),
				(vector18, vector19),
				(vector19, vector20),
				(vector20, vector17),
				(item, vector21),
				(vector21, vector22),
				(vector22, item2),
				(item3, vector23),
				(vector23, vector24),
				(vector24, item4)
			};
			Init(lines, (float)(int)size / 14f, 0.05f, 0.15f);
		}
	}

	public class CopyButton : UIIcon
	{
		public static Texture Default = new CopyButton(14);

		public CopyButton(ushort size = 14)
			: base("CopyButton", size)
		{
			Vector2 vector = new Vector2(2f, 11f);
			Vector2 vector2 = new Vector2(2f, 5f);
			Vector2 vector3 = new Vector2(5f, 5f);
			Vector2 vector4 = new Vector2(7f, 7f);
			Vector2 vector5 = new Vector2(7f, 11f);
			Vector2 item = new Vector2(6f, 6f);
			Vector2 vector6 = new Vector2(6f, 2f);
			Vector2 vector7 = new Vector2(9f, 2f);
			Vector2 vector8 = new Vector2(11f, 4f);
			Vector2 vector9 = new Vector2(11f, 8f);
			Vector2 item2 = new Vector2(7f, 8f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[10]
			{
				(vector, vector2),
				(vector2, vector3),
				(vector3, vector4),
				(vector4, vector5),
				(vector5, vector),
				(item, vector6),
				(vector6, vector7),
				(vector7, vector8),
				(vector8, vector9),
				(vector9, item2)
			};
			Init(lines, (float)(int)size / 14f, 0.05f, 0.15f);
		}
	}

	public class PasteButton : UIIcon
	{
		public static Texture Default = new PasteButton(14);

		public PasteButton(ushort size = 14)
			: base("PasteButton", size)
		{
			Vector2 vector = new Vector2(2f, 11f);
			Vector2 vector2 = new Vector2(2f, 5f);
			Vector2 vector3 = new Vector2(7f, 5f);
			Vector2 vector4 = new Vector2(7f, 11f);
			Vector2 item = new Vector2(4f, 5f);
			Vector2 vector5 = new Vector2(4f, 3f);
			Vector2 vector6 = new Vector2(11f, 3f);
			Vector2 vector7 = new Vector2(11f, 11f);
			Vector2 item2 = new Vector2(7f, 11f);
			Vector2 item3 = new Vector2(6f, 3f);
			Vector2 vector8 = new Vector2(6f, 2f);
			Vector2 vector9 = new Vector2(7f, 1f);
			Vector2 vector10 = new Vector2(8f, 1f);
			Vector2 vector11 = new Vector2(9f, 2f);
			Vector2 item4 = new Vector2(9f, 3f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[13]
			{
				(vector, vector2),
				(vector2, vector3),
				(vector3, vector4),
				(vector4, vector),
				(item, vector5),
				(vector5, vector6),
				(vector6, vector7),
				(vector7, item2),
				(item3, vector8),
				(vector8, vector9),
				(vector9, vector10),
				(vector10, vector11),
				(vector11, item4)
			};
			Init(lines, (float)(int)size / 14f, 0.05f, 0.15f);
		}
	}

	public class DeleteButton : UIIcon
	{
		public static Texture Default = new DeleteButton(14);

		public DeleteButton(ushort size = 14)
			: base("DeleteButton", size)
		{
			Vector2 item = new Vector2(2f, 2f);
			Vector2 item2 = new Vector2(10f, 10f);
			Vector2 item3 = new Vector2(10f, 2f);
			Vector2 item4 = new Vector2(2f, 10f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[2]
			{
				(item, item2),
				(item3, item4)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class AddButton : UIIcon
	{
		public static Texture Default = new AddButton(14);

		public AddButton(ushort size = 14)
			: base("AddButton", size)
		{
			Vector2 item = new Vector2(6f, 2f);
			Vector2 item2 = new Vector2(6f, 10f);
			Vector2 item3 = new Vector2(10f, 6f);
			Vector2 item4 = new Vector2(2f, 6f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[2]
			{
				(item, item2),
				(item3, item4)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class GripButton : UIIcon
	{
		public static Texture Default = new GripButton(14);

		public GripButton(ushort size = 14)
			: base("GripButton", size)
		{
			Vector2 vector = new Vector2(2f, 4f);
			Vector2 vector2 = new Vector2(6f, 4f);
			Vector2 vector3 = new Vector2(10f, 4f);
			Vector2 vector4 = new Vector2(2f, 8f);
			Vector2 vector5 = new Vector2(6f, 8f);
			Vector2 vector6 = new Vector2(10f, 8f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[6]
			{
				(vector, vector),
				(vector2, vector2),
				(vector3, vector3),
				(vector4, vector4),
				(vector5, vector5),
				(vector6, vector6)
			};
			Init(lines, (float)(int)size / 14f);
		}
	}

	public class NodeSocket : UIIcon
	{
		public static Texture Unconnected = new NodeSocket(connected: false, 14);

		public static Texture Connected = new NodeSocket(connected: true, 14);

		public NodeSocket(bool connected, ushort size = 14)
			: base("NodeSocket", size)
		{
			int num = 16;
			float radius = (float)(int)size * 0.5f - 2.5f;
			Vector2 center = new Vector2((float)(int)size / 2f) - new Vector2(0.5f);
			if (connected)
			{
				Vector2[] array = new Vector2[num];
				FillArc(array, num, radius, center, 0f, 1f, 0);
				Init(array, (float)(int)size / 14f, 0.15f);
			}
			else
			{
				(Vector2, Vector2)[] lines = new (Vector2, Vector2)[num];
				DrawArc(lines, num, radius, center, 0f, 1f, 0);
				Init(lines, (float)(int)size / 14f, 0.05f, 0.15f);
			}
		}
	}

	public class MarkerPin : UIIcon
	{
		public MarkerPin(bool fill = true, bool pincenter = false, ushort size = 32)
			: base("MarkerPin", size)
		{
			int num = 16;
			float radius = ((float)(int)size - 5f) * 0.35f;
			float radius2 = (float)(int)size * 0.1f;
			Vector2 center = new Vector2((float)(int)size / 2f) + new Vector2(-0.5f, -5f);
			Vector2 vector = new Vector2((float)(int)size / 2f - 0.5f, (float)(int)size - 2.5f);
			float num2 = 0.35f;
			float g = -0.25f - num2;
			float g2 = -0.25f + num2;
			if (fill)
			{
				Vector2[] array = new Vector2[num + 2];
				FillArc(array, num, radius, center, g, g2, 0, addFinalVert: true);
				array[num + 1] = vector;
				Init(array, 1f, 0.15f);
			}
			else if (pincenter)
			{
				Vector2[] array2 = new Vector2[num + 1];
				FillArc(array2, num, radius2, center, 0f, 1f, 0, addFinalVert: true);
				Init(array2, 1f, 0.15f);
			}
			else
			{
				int num3 = 8;
				(Vector2, Vector2)[] array3 = new (Vector2, Vector2)[num + 2 + num3];
				DrawArc(array3, num, radius, center, g, g2, 0);
				array3[num] = (array3[num - 1].Item2, vector);
				array3[num + 1] = (vector, array3[0].Item1);
				DrawArc(array3, num3, radius2, center, 0f, 1f, num + 2);
				Init(array3, 1f, 0.6f / (float)(int)size, 5f / (float)(int)size);
			}
		}
	}

	public class Crosshair : UIIcon
	{
		public Crosshair(ushort size = 32, float innerPad = 2f, float outerPad = 2f, float thickness = 1f, float shadowAmount = 0f, float shadowOffsetX = 1f, float shadowOffsetY = 1f)
			: base("Crosshair", size)
		{
			float thickness2 = thickness / (float)(int)size;
			float num = (float)(int)size * 0.5f;
			float num2 = num - outerPad;
			Vector2 vector = new Vector2(num - 0.5f);
			Vector2 item = vector + new Vector2(0f, num2);
			Vector2 item2 = vector + new Vector2(0f, innerPad);
			Vector2 item3 = vector + new Vector2(num2, 0f);
			Vector2 item4 = vector + new Vector2(innerPad, 0f);
			Vector2 item5 = vector - new Vector2(0f, num2);
			Vector2 item6 = vector - new Vector2(0f, innerPad);
			Vector2 item7 = vector - new Vector2(num2, 0f);
			Vector2 item8 = vector - new Vector2(innerPad, 0f);
			(Vector2, Vector2)[] lines = new (Vector2, Vector2)[4]
			{
				(item, item2),
				(item3, item4),
				(item5, item6),
				(item7, item8)
			};
			Init(lines, 1f, thickness2);
			ConvertDistanceFieldToRGBA(shadowAmount, new Vector2(shadowOffsetX, shadowOffsetY));
		}
	}
}
