using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class VoxelMesh : Mesh
{
	public VoxelWorldChunk Chunk;

	public static VertexLayout VoxelVertexLayout = new VertexLayout("PPNNCCIIWWX");

	private static readonly Vector3I[] Corners = new Vector3I[8]
	{
		new Vector3I(0, 0, 0),
		new Vector3I(1, 0, 0),
		new Vector3I(0, 1, 0),
		new Vector3I(1, 1, 0),
		new Vector3I(0, 0, 1),
		new Vector3I(1, 0, 1),
		new Vector3I(0, 1, 1),
		new Vector3I(1, 1, 1)
	};

	private static readonly Vector3[] CornerOffsets = new Vector3[8]
	{
		new Vector3(0f, 0f, 0f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 1f, 0f),
		new Vector3(1f, 1f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(1f, 0f, 1f),
		new Vector3(0f, 1f, 1f),
		new Vector3(1f, 1f, 1f)
	};

	private static readonly int[] EdgeCornerInds0 = new int[12]
	{
		0, 2, 4, 6, 0, 1, 4, 5, 0, 1,
		2, 3
	};

	private static readonly int[] EdgeCornerInds1 = new int[12]
	{
		1, 3, 5, 7, 2, 3, 6, 7, 4, 5,
		6, 7
	};

	private static readonly Vector3[] EdgeCornerOffsets0 = new Vector3[12]
	{
		new Vector3(0f, 0f, 0f),
		new Vector3(0f, 1f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(0f, 1f, 1f),
		new Vector3(0f, 0f, 0f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(1f, 0f, 1f),
		new Vector3(0f, 0f, 0f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 1f, 0f),
		new Vector3(1f, 1f, 0f)
	};

	private static readonly Vector3[] EdgeCornerOffsets1 = new Vector3[12]
	{
		new Vector3(1f, 0f, 0f),
		new Vector3(1f, 1f, 0f),
		new Vector3(1f, 0f, 1f),
		new Vector3(1f, 1f, 1f),
		new Vector3(0f, 1f, 0f),
		new Vector3(1f, 1f, 0f),
		new Vector3(0f, 1f, 1f),
		new Vector3(1f, 1f, 1f),
		new Vector3(0f, 0f, 1f),
		new Vector3(1f, 0f, 1f),
		new Vector3(0f, 1f, 1f),
		new Vector3(1f, 1f, 1f)
	};

	private static readonly int[] SNQuadCounts = new int[16]
	{
		0, 1, 1, 2, 1, 2, 2, 3, 3, 2,
		2, 1, 2, 1, 1, 0
	};

	private static readonly Vector3I[] SNQuadInds = new Vector3I[16]
	{
		new Vector3I(0, 0, 0),
		new Vector3I(0, 0, 0),
		new Vector3I(1, 0, 0),
		new Vector3I(0, 1, 0),
		new Vector3I(2, 0, 0),
		new Vector3I(0, 2, 0),
		new Vector3I(1, 2, 0),
		new Vector3I(0, 1, 2),
		new Vector3I(3, 4, 5),
		new Vector3I(4, 5, 0),
		new Vector3I(3, 5, 0),
		new Vector3I(5, 0, 0),
		new Vector3I(3, 4, 0),
		new Vector3I(4, 0, 0),
		new Vector3I(3, 0, 0),
		new Vector3I(0, 0, 0)
	};

	private static readonly Vector3I[] SNQuadCorners = new Vector3I[6]
	{
		new Vector3I(2, 1, 3),
		new Vector3I(1, 4, 5),
		new Vector3I(4, 2, 6),
		new Vector3I(1, 2, 3),
		new Vector3I(4, 1, 5),
		new Vector3I(2, 4, 6)
	};

	private static readonly Vector3[] SNQuadPlanesX = new Vector3[6]
	{
		new Vector3(0f, 1f, 0f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(0f, 1f, 0f)
	};

	private static readonly Vector3[] SNQuadPlanesY = new Vector3[6]
	{
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 0f, 1f),
		new Vector3(0f, 1f, 0f),
		new Vector3(0f, 1f, 0f),
		new Vector3(1f, 0f, 0f),
		new Vector3(0f, 0f, 1f)
	};

	public VoxelMesh()
	{
		VertexLayout = VoxelVertexLayout;
		VertexStride = VertexLayout.Stride;
	}

	public void SetVertices(VoxelVertex[] v)
	{
		if (v != null)
		{
			VertexData = BufferUtil.GetByteArray(v);
			VertexCount = v.Length;
		}
	}

	public void SetIndices(ushort[] i)
	{
		Indices = i;
	}

	public static VoxelMesh CreateSurfaceNet(VoxelWorld world, VoxelWorldChunk chunk)
	{
		if (world == null)
		{
			return null;
		}
		float[] array = chunk?.Values;
		if (array == null)
		{
			return null;
		}
		VoxelGenerator generator = world.Generator;
		Vector3I res = new Vector3I(VoxelWorld.ChunkSize);
		float scale = world.VoxelSize * (float)(1 << chunk.ID.W);
		float uvscale = 1f;
		bool recenter = false;
		int bezierDetail = 0;
		return CreateSurfaceNet(array, chunk, generator, in res, scale, uvscale, recenter, bezierDetail);
	}

	public unsafe static VoxelMesh CreateSurfaceNet(float[] voxels, VoxelWorldChunk chunk, VoxelGenerator generator, in Vector3I res, float scale = 1f, float uvscale = 1f, bool recenter = true, int bezierDetail = 0)
	{
		if (voxels == null)
		{
			return null;
		}
		Vector3I vector3I = res + 1;
		Vector3I vector3I2 = res + 3;
		if (voxels.Length < vector3I2.X * vector3I2.Y * vector3I2.Z)
		{
			return null;
		}
		int y = vector3I.Y;
		int x = vector3I.X;
		int num = vector3I.X * vector3I.Y;
		int x2 = vector3I2.X;
		int srcstridez = vector3I2.X * vector3I2.Y;
		int num2 = vector3I.X * vector3I.Y * vector3I.Z;
		int num3 = num2 * 18;
		bool flag = bezierDetail > 0;
		VoxelVertex[] array = new VoxelVertex[num2];
		int[] array2 = new int[num2];
		int[] array3 = (flag ? null : new int[num3]);
		List<(int, Vector4I)> list = (flag ? new List<(int, Vector4I)>() : null);
		int num4 = 0;
		int num5 = 0;
		Vector3 vector = Vector3.Zero;
		if (recenter)
		{
			vector = res.ToVector3() * (-0.5f * scale);
		}
		int* ptr = stackalloc int[8];
		float* ptr2 = stackalloc float[8];
		Vector3I vector3I3 = res / 2 + 1;
		int num6 = vector3I3.X * vector3I3.Y * vector3I3.Z;
		int y2 = vector3I3.Y;
		int x3 = vector3I3.X;
		int num7 = vector3I3.X * vector3I3.Y;
		Vector3[] array4 = new Vector3[num6];
		Vector3[] array5 = new Vector3[num6];
		Colour[] array6 = new Colour[num6];
		for (int i = 0; i < num6; i++)
		{
			Vector3I p = new Vector3I(i % x3, i / x3 % y2, i / num7) * 2;
			int num8 = FillCellValues(in p, 2, ptr, ptr2, voxels, x2, srcstridez, x, num);
			if (num8 != 0 && num8 != 255)
			{
				InterpolateCell(ptr2, out var vpc, out var vn);
				GetCellMaterial(in p, 2, in vpc, chunk, generator, out var m);
				array4[i] = vpc;
				array5[i] = vn;
				array6[i] = m.Colour;
			}
		}
		Vector4 edgeFlags = default;
		for (int j = 0; j < num2; j++)
		{
			Vector3I p2 = new Vector3I(j % x, j / x % y, j / num);
			int num9 = FillCellValues(in p2, 1, ptr, ptr2, voxels, x2, srcstridez, x, num);
			if (num9 == 0 || num9 == 255)
			{
				array2[j] = -1;
				continue;
			}
			InterpolateCell(ptr2, out var vpc2, out var vn2);
			GetCellMaterial(in p2, 1, in vpc2, chunk, generator, out var m2);
			Vector3 vector2 = p2.ToVector3();
			Vector3I vector3I4 = p2 / 2;
			Vector3 vector3 = vector3I4.ToVector3();
			float num10 = scale * 2f;
			int num11 = vector3I4.X + vector3I4.Y * x3 + vector3I4.Z * num7;
			Vector3 vector4 = array4[num11];
			Vector3 normal = array5[num11];
			Colour colour = array6[num11];
			edgeFlags.X = ((p2.X == 0) ? (-1) : ((p2.X == res.X) ? 1 : 0));
			edgeFlags.Y = ((p2.Y == 0) ? (-1) : ((p2.Y == res.Y) ? 1 : 0));
			edgeFlags.Z = ((p2.Z == 0) ? (-1) : ((p2.Z == res.Z) ? 1 : 0));
			edgeFlags.W = 0f;
			ref VoxelVertex reference = ref array[num5];
			reference.Position0 = new Vector4((vector2 + vpc2) * scale + vector, uvscale);
			reference.Normal0 = vn2;
			reference.Colour0 = m2.Colour;
			reference.Position1 = new Vector4((vector3 + vector4) * num10 + vector, uvscale);
			reference.Normal1 = normal;
			reference.Colour1 = colour;
			reference.EdgeFlags = edgeFlags;
			array2[j] = num5;
			num5++;
			Vector3I vector3I5 = p2 + 1;
			if (vector3I5.X >= vector3I.X || vector3I5.Y >= vector3I.Y || vector3I5.Z >= vector3I.Z)
			{
				continue;
			}
			int num12 = 0;
			num12 += ((ptr2[3] > 0f) ? 1 : 0);
			num12 += ((ptr2[5] > 0f) ? 2 : 0);
			num12 += ((ptr2[6] > 0f) ? 4 : 0);
			num12 += ((ptr2[7] > 0f) ? 8 : 0);
			int num13 = SNQuadCounts[num12];
			Vector3I vector3I6 = SNQuadInds[num12];
			for (int k = 0; k < num13; k++)
			{
				int num14 = k switch
				{
					1 => vector3I6.Y, 
					0 => vector3I6.X, 
					_ => vector3I6.Z, 
				};
				Vector3I vector3I7 = SNQuadCorners[num14];
				int num15 = *ptr;
				int num16 = ptr[vector3I7.X];
				int num17 = ptr[vector3I7.Y];
				int num18 = ptr[vector3I7.Z];
				if (flag)
				{
					list.Add((num14, new Vector4I(num15, num16, num17, num18)));
					num4++;
					continue;
				}
				array3[num4] = num15;
				array3[num4 + 1] = num17;
				array3[num4 + 2] = num18;
				array3[num4 + 3] = num18;
				array3[num4 + 4] = num16;
				array3[num4 + 5] = num15;
				num4 += 6;
			}
		}
		if (num5 == 0 || num4 == 0)
		{
			return null;
		}
		VoxelVertex[] array7;
		ushort[] array8;
		if (flag)
		{
			int num19 = bezierDetail + 2;
			int num20 = num19 * num19;
			float num21 = num19 - 1;
			Dictionary<(Vector3, Vector3), int> dictionary = new Dictionary<(Vector3, Vector3), int>();
			List<VoxelVertex> list2 = new List<VoxelVertex>();
			List<ushort> list3 = new List<ushort>();
			List<ushort> list4 = new List<ushort>();
			foreach (var item3 in list)
			{
				Vector4I item = item3.Item2;
				ref VoxelVertex reference2 = ref array[array2[item.X]];
				ref VoxelVertex reference3 = ref array[array2[item.Y]];
				ref VoxelVertex reference4 = ref array[array2[item.Z]];
				ref VoxelVertex reference5 = ref array[array2[item.W]];
				FloatUtil.BicubicBezierPatch(reference2.Position0.XYZ(), reference3.Position0.XYZ(), reference4.Position0.XYZ(), reference5.Position0.XYZ(), in reference2.Normal0, in reference3.Normal0, in reference4.Normal0, in reference5.Normal0, out var p3, out var p4, out var p5, out var p6, out var p7, out var p8, out var p9, out var p10, out var p11, out var p12, out var p13, out var p14, out var p15, out var p16, out var p17, out var p18);
				for (int l = 0; l < num20; l++)
				{
					int num22 = l % num19;
					int num23 = l / num19;
					Vector2 t = new Vector2(num22, num23) / num21;
					Vector3 vector5 = FloatUtil.BicubicBezier(in t, in p3, in p4, in p5, in p6, in p7, in p8, in p9, in p10, in p11, in p12, in p13, in p14, in p15, in p16, in p17, in p18, out var norm, out var _);
					(Vector3, Vector3) key = (vector5, norm);
					if (!dictionary.TryGetValue(key, out var value))
					{
						value = (dictionary[key] = list2.Count);
						ColourF start = ColourF.Lerp(reference2.Colour0, reference3.Colour0, t.X);
						ColourF end = ColourF.Lerp(reference5.Colour0, reference4.Colour0, t.X);
						ColourF colourF = ColourF.Lerp(start, end, t.Y);
						VoxelVertex item2 = new VoxelVertex
						{
							Position0 = new Vector4(vector5, 1f),
							Position1 = new Vector4(vector5, 1f),
							Normal0 = norm,
							Normal1 = norm,
							Colour0 = new Colour(colourF),
							Colour1 = new Colour(colourF)
						};
						list2.Add(item2);
					}
					list4.Add((ushort)value);
				}
				for (int n = 1; n < num19; n++)
				{
					int num24 = n - 1;
					for (int num25 = 1; num25 < num19; num25++)
					{
						int num26 = (num25 - 1) * num19 + num24;
						int num27 = num25 * num19 + num24;
						ushort num28 = list4[num26];
						ushort num29 = list4[num26 + 1];
						ushort num30 = list4[num27];
						ushort num31 = list4[num27 + 1];
						if (num28 != num29 && num28 != num30 && num29 != num30)
						{
							list3.Add(num28);
							list3.Add(num29);
							list3.Add(num30);
						}
						if (num29 != num30 && num29 != num31 && num30 != num31)
						{
							list3.Add(num30);
							list3.Add(num29);
							list3.Add(num31);
						}
					}
				}
				list4.Clear();
				if (list2.Count + num20 > 65536)
				{
					break;
				}
			}
			array7 = list2.ToArray();
			array8 = list3.ToArray();
		}
		else
		{
			array8 = new ushort[num4];
			for (int num32 = 0; num32 < num4; num32++)
			{
				int num33 = array3[num32];
				int num34 = ((num33 >= 0 && num33 < num2) ? array2[num33] : 0);
				ushort num35 = (ushort)((num34 >= 0 && num34 <= 65535) ? ((ushort)num34) : 0);
				array8[num32] = num35;
			}
			array7 = new VoxelVertex[num5];
			Array.Copy(array, array7, num5);
		}
		VoxelMesh voxelMesh = new VoxelMesh();
		voxelMesh.Chunk = chunk;
		voxelMesh.Name = "Voxel";
		voxelMesh.SetCoreShader<VoxelShader>(ShaderBucket.Solid);
		voxelMesh.SetVertices(array7);
		voxelMesh.SetIndices(array8);
		voxelMesh.UpdateBounds();
		voxelMesh.BuildBVH();
		return voxelMesh;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe static int FillCellValues(in Vector3I p, int stride, int* vinds, float* cv, float[] voxelVals, int srcstridey, int srcstridez, int vtxstridey, int vtxstridez)
	{
		int num = 0;
		for (int i = 0; i < 8; i++)
		{
			Vector3I vector3I = p + Corners[i] * stride;
			int num2 = vector3I.X + vector3I.Y * srcstridey + vector3I.Z * srcstridez;
			vinds[i] = vector3I.X + vector3I.Y * vtxstridey + vector3I.Z * vtxstridez;
			cv[i] = voxelVals[num2];
			num += ((cv[i] > 0f) ? (1 << i) : 0);
		}
		return num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe static void InterpolateCell(float* cv, out Vector3 vpc, out Vector3 vn)
	{
		Vector3 zero = Vector3.Zero;
		int num = 0;
		for (int i = 0; i < 12; i++)
		{
			int num2 = EdgeCornerInds0[i];
			int num3 = EdgeCornerInds1[i];
			float num4 = cv[num2];
			float num5 = cv[num3];
			if (num4 > 0f != num5 > 0f)
			{
				float amount = num4 / (num4 - num5);
				Vector3 value = EdgeCornerOffsets0[i];
				Vector3 value2 = EdgeCornerOffsets1[i];
				zero += Vector3.Lerp(value, value2, amount);
				num++;
			}
		}
		float x = 0.25f * (*cv - cv[1] + (cv[2] - cv[3]) + (cv[4] - cv[5]) + (cv[6] - cv[7]));
		float y = 0.25f * (*cv - cv[2] + (cv[1] - cv[3]) + (cv[4] - cv[6]) + (cv[5] - cv[7]));
		float z = 0.25f * (*cv - cv[4] + (cv[1] - cv[5]) + (cv[2] - cv[6]) + (cv[3] - cv[7]));
		vn = new Vector3(x, y, z).GetSafeNormal(default(Vector3));
		vpc = ((num > 0) ? (zero / num) : Vector3.Zero);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static void GetCellMaterial(in Vector3I p, int stride, in Vector3 vpc, VoxelWorldChunk chunk, VoxelGenerator vg, out VoxelMaterial m)
	{
		if (vg == null)
		{
			m = new VoxelMaterial
			{
				Colour = Colour.Gray,
				MaterialIndices = default,
				MaterialWeights = default
			};
		}
		else
		{
			vg.GetMaterial(chunk, p.ToVector3() + vpc * stride, out m);
		}
	}
}
