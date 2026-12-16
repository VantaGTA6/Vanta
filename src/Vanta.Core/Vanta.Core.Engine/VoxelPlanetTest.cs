using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class VoxelPlanetTest : VoxelGenerator
{
	public struct TectonicPlate
	{
		public Vector3 Coord;

		public Vector3 Motion;

		public Vector3 PerpAxis;

		public double Thickness;

		public double StrataOffset;

		public double SurfaceHeight;

		public double SedimentDepth;

		public double BasementDepth;

		public double MantleDepth;

		public float ChaosAmount;

		public TectonicBoundary[] Boundaries;
	}

	public struct TectonicBoundary
	{
		public Vector3D MidPoint;

		public Vector3D PlateDir;

		public Vector3D FaultDir;

		public double Gradient;

		public double Compression;

		public double StrikeSlip;
	}

	public struct TectonicSample
	{
		public double StrataDepth;

		public double BasementDepth;

		public double MantleDepth;
	}

	public class FaultSystem
	{
	}

	public class StrataBlock
	{
		public double Thickness;

		public int ThicknessI;

		public int LayerCount;

		public StrataLayer[] Layers;

		public StrataLens[] Lenses;

		public int[] LayerLookup;

		public int[] LensesLookup;

		public StrataBlock(double thickness, ref Rand rand, float colourLightness)
		{
			Thickness = thickness;
			ThicknessI = (int)thickness;
			double num = 25.0;
			double num2 = 0.0;
			double num3 = 0.0;
			List<StrataLayer> list = new List<StrataLayer>();
			List<int> list2 = new List<int>();
			while (num2 < thickness)
			{
				float num4 = rand.NextFloat();
				double num5 = (double)(num4 * num4) * num;
				double num6 = num2 + num5;
				double num7 = num3 + (double)rand.NextFloat() * 1000.0;
				float hue = FloatUtil.WrapAngleDegU(rand.NextFloat(0f, 60f) + (float)(360.0 * num6 / thickness));
				float saturation = rand.NextFloat(0.1f, 0.7f);
				float lightness = rand.NextFloat(colourLightness - 0.25f, colourLightness + 0.25f);
				Colour colour = Colour.FromHSL(hue, saturation, lightness);
				int materialID = rand.NextInt(256);
				float brittle = rand.NextFloat();
				float eroding = rand.NextFloat();
				float cracking = rand.NextFloat();
				float layering = rand.NextFloat();
				float crossBedding = rand.NextFloat();
				int num8 = (int)Math.Floor(num6);
				int count = list.Count;
				while (list2.Count <= num8)
				{
					list2.Add(count);
				}
				list.Add(new StrataLayer
				{
					MinDepth = num2,
					MaxDepth = num6,
					Thickness = num5,
					Colour = colour,
					MaterialID = materialID,
					Age = num7,
					Brittle = brittle,
					Eroding = eroding,
					Cracking = cracking,
					Layering = layering,
					CrossBedding = crossBedding
				});
				num2 = num6;
				num3 = num7;
			}
			while (list2.Count <= ThicknessI)
			{
				list2.Add(list.Count - 1);
			}
			LayerCount = list.Count;
			List<StrataLens> list3 = new List<StrataLens>();
			List<int> list4 = new List<int>();
			float num9 = 0.5f;
			double num10 = 5.0;
			double num11 = 2.0;
			StrataLayer[] array = list.ToArray();
			for (int i = 0; i < array.Length; i++)
			{
				StrataLayer strataLayer = array[i];
				if (!(rand.NextFloat() >= num9))
				{
					double age = strataLayer.Age;
					double num12 = (double)rand.NextFloat() * (strataLayer.MaxDepth - strataLayer.MinDepth);
					double num13 = num12 * 0.5;
					double maxDepth = strataLayer.MaxDepth;
					double minDepth = maxDepth - num13;
					double num14 = maxDepth + num13;
					double offset = (double)rand.NextSignedUnitFloat() * num10;
					double num15 = (double)rand.NextFloat(0.5f, 1.5f) * num11;
					int upperShape = rand.NextInt(3);
					int lowerShape = rand.NextInt(3);
					float hue2 = FloatUtil.WrapAngleDegU(rand.NextFloat(0f, 60f) + (float)(360.0 * maxDepth / thickness));
					float saturation2 = rand.NextFloat(0.1f, 0.7f);
					float lightness2 = rand.NextFloat(colourLightness - 0.5f, colourLightness);
					Colour colour2 = Colour.FromHSL(hue2, saturation2, lightness2);
					int materialID2 = rand.NextInt(256);
					float brittle2 = rand.NextFloat();
					float eroding2 = rand.NextFloat();
					float cracking2 = rand.NextFloat();
					float layering2 = rand.NextFloat();
					float crossBedding2 = rand.NextFloat();
					int num16 = (int)Math.Floor(num14);
					int count2 = list3.Count;
					while (list4.Count <= num16)
					{
						list4.Add(count2);
					}
					list3.Add(new StrataLens
					{
						Depth = maxDepth,
						Offset = offset,
						Thickness = num12,
						ThicknessHalf = num13,
						ThicknessHalfInv = 1.0 / num13,
						Radius = num15,
						RadiusInv = 1.0 / num15,
						LensLayerID = list.Count,
						UpperShape = upperShape,
						LowerShape = lowerShape
					});
					list.Add(new StrataLayer
					{
						MinDepth = minDepth,
						MaxDepth = num14,
						Thickness = num12,
						Colour = colour2,
						MaterialID = materialID2,
						Age = age,
						Brittle = brittle2,
						Eroding = eroding2,
						Cracking = cracking2,
						Layering = layering2,
						CrossBedding = crossBedding2
					});
				}
			}
			while (list4.Count <= ThicknessI)
			{
				list4.Add(list3.Count - 1);
			}
			Lenses = list3.ToArray();
			LensesLookup = list4.ToArray();
			Layers = list.ToArray();
			LayerLookup = list2.ToArray();
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public StrataSample Sample(double depth, double lensOffset)
		{
			StrataSample result = new StrataSample
			{
				Block = this
			};
			double num = Math.Floor(depth);
			double num2 = depth - num;
			int num3 = (int)num % ThicknessI;
			if (num3 < 0)
			{
				num3 += ThicknessI;
			}
			double num4 = (double)num3 + num2;
			double val = 1000.0;
			double val2 = 1000.0;
			int num5 = LensesLookup[num3] - 1;
			int num6 = LensesLookup[num3 + 1];
			for (int i = ((num5 >= 0) ? num5 : 0); i <= num6; i++)
			{
				ref StrataLens reference = ref Lenses[i];
				double num7 = Math.Abs(lensOffset - reference.Offset);
				if (!(num7 > reference.Radius))
				{
					double num8 = num4 - reference.Depth;
					double blend = num7 * reference.RadiusInv;
					double num9 = num8 * reference.ThicknessHalfInv;
					bool flag = num9 < 0.0;
					double num10 = 1.0 - reference.ApplyBlendShape(flag, blend);
					double num11 = 1.0 - reference.ApplyBlendShape(!flag, blend);
					result.DistToNext = ((flag ? num11 : num10) - num9) * reference.ThicknessHalf;
					result.DistToPrev = ((flag ? num10 : num11) + num9) * reference.ThicknessHalf;
					if (!(Math.Abs(num9) > num10))
					{
						result.LayerID = reference.LensLayerID;
						return result;
					}
					if (flag)
					{
						val = Math.Min(val, 0.0 - result.DistToPrev);
					}
					else
					{
						val2 = Math.Min(val2, 0.0 - result.DistToNext);
					}
				}
			}
			int num12 = LayerLookup[num3];
			ref StrataLayer reference2 = ref Layers[num12];
			if (num4 < reference2.MinDepth)
			{
				return default;
			}
			if (num4 > reference2.MaxDepth)
			{
				int num13 = LayerLookup[num3 + 1];
				for (int j = num12 + 1; j <= num13; j++)
				{
					reference2 = ref Layers[j];
					if (num4 <= reference2.MaxDepth)
					{
						num12 = j;
						break;
					}
				}
				if (num4 < reference2.MinDepth || num4 > reference2.MaxDepth)
				{
					return default;
				}
			}
			result.DistToNext = Math.Min(val, reference2.MaxDepth - num4);
			result.DistToPrev = Math.Min(val2, num4 - reference2.MinDepth);
			result.LayerID = num12;
			return result;
		}
	}

	public struct StrataLayer
	{
		public double MinDepth;

		public double MaxDepth;

		public double Thickness;

		public Colour Colour;

		public int MaterialID;

		public double Age;

		public float Brittle;

		public float Eroding;

		public float Cracking;

		public float Layering;

		public float CrossBedding;
	}

	public struct StrataLens
	{
		public double Depth;

		public double Offset;

		public double Thickness;

		public double ThicknessHalf;

		public double ThicknessHalfInv;

		public double Radius;

		public double RadiusInv;

		public int LensLayerID;

		public int UpperShape;

		public int LowerShape;

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public double ApplyBlendShape(bool upper, double blend)
		{
			return (upper ? UpperShape : LowerShape) switch
			{
				1 => blend * blend, 
				2 => FloatUtil.SmoothStep(blend), 
				_ => blend, 
			};
		}
	}

	public struct StrataSample
	{
		public StrataBlock Block;

		public double DistToNext;

		public double DistToPrev;

		public int LayerID;
	}

	public struct FaceCoord
	{
		public double X;

		public double Y;

		public int Face;
	}

	public double PlanetRadius;

	public double VoxelSize = 1.0;

	public TectonicPlate[] TectonicPlates;

	public StrataBlock CoverStrata;

	public StrataBlock SedimentStrata;

	public StrataBlock BasementStrata;

	public static Vector3D[] FaceXAxes = new Vector3D[6]
	{
		Vector3D.UnitY,
		Vector3D.UnitY,
		-Vector3D.UnitZ,
		-Vector3D.UnitZ,
		Vector3D.UnitX,
		Vector3D.UnitX
	};

	public static Vector3D[] FaceYAxes = new Vector3D[6]
	{
		Vector3D.UnitZ,
		-Vector3D.UnitZ,
		-Vector3D.UnitX,
		Vector3D.UnitX,
		Vector3D.UnitY,
		-Vector3D.UnitY
	};

	public static Vector3D[] FaceZAxes = new Vector3D[6]
	{
		Vector3D.UnitX,
		-Vector3D.UnitX,
		Vector3D.UnitY,
		-Vector3D.UnitY,
		Vector3D.UnitZ,
		-Vector3D.UnitZ
	};

	public VoxelPlanetTest(double planetRadius)
	{
		PlanetRadius = planetRadius;
		GenerateTectonics();
		GenerateFaults();
		GenerateStrata();
	}

	private void GenerateTectonics()
	{
		List<TectonicPlate> list = new List<TectonicPlate>();
		int num = 32;
		float num2 = 0.95f;
		long seed = 1311885451492376798L;
		Rand rand = new Rand(seed);
		float num3 = 500f;
		float num4 = 500f;
		float num5 = 100f;
		float num6 = 5000f;
		float num7 = 130000f;
		float num8 = 13000f;
		Vector3[] array = new Vector3[2]
		{
			new Vector3(0f, 0.2f, 1f),
			new Vector3(0.01f, -0.2f, 1f)
		};
		bool flag = true;
		for (int i = 0; i < num; i++)
		{
			Vector3 vector = rand.NextNormalVec3();
			float num9 = 0f;
			if (flag && i < array.Length)
			{
				vector = Vector3.Normalize(array[i]);
				num9 = (float)(i & 1) * -0.5f + 0.25f;
			}
			else
			{
				bool flag2 = false;
				for (int j = 0; j < list.Count; j++)
				{
					Vector3 coord = list[j].Coord;
					if (Vector3.Dot(vector, coord) > num2)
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
			TectonicPlate item = default;
			item.Coord = vector;
			item.Motion = rand.NextNormalVec3() * rand.NextFloat();
			item.PerpAxis = vector.GetPerpVecNorm();
			item.StrataOffset = rand.NextFloat() * num3;
			item.SurfaceHeight = ((num9 != 0f) ? num9 : rand.NextSignedUnitFloat()) * num4;
			item.SedimentDepth = rand.NextFloat(0.3f, 1f) * num5;
			item.BasementDepth = rand.NextFloat(0.3f, 1f) * num6;
			item.MantleDepth = rand.NextFloat((float)item.BasementDepth, (item.SurfaceHeight < 0.0) ? num8 : num7);
			item.ChaosAmount = rand.NextFloat();
			item.Thickness = item.MantleDepth;
			list.Add(item);
		}
		TectonicPlate[] tectonicPlates = list.ToArray();
		TectonicPlates = tectonicPlates;
	}

	private void GenerateFaults()
	{
	}

	private void GenerateStrata()
	{
		double thickness = 1000.0;
		double thickness2 = 5000.0;
		double thickness3 = 50000.0;
		long seed = 1311885451492376798L;
		Rand rand = new Rand(seed);
		CoverStrata = new StrataBlock(thickness, ref rand, 0.9f);
		SedimentStrata = new StrataBlock(thickness2, ref rand, 0.75f);
		BasementStrata = new StrataBlock(thickness3, ref rand, 0.4f);
	}

	public override void GetSize(out Vector3D min, out Vector3D max, out float voxelSize)
	{
		min = new Vector3D(0.0 - PlanetRadius);
		max = new Vector3D(PlanetRadius);
		voxelSize = (float)VoxelSize;
	}

	public override void GetValues(VoxelWorldChunk chunk, float[] values, bool forceCreate, out bool isEmpty)
	{
		Vector4I id = chunk.ID;
		VoxelBox box = chunk.Box;
		float chunkSize = VoxelWorld.GetChunkSize(in id);
		double num = VoxelWorld.GetChunkCenter(in id).Length();
		int chunkVoxelDim = VoxelWorld.ChunkVoxelDim;
		int chunkVoxelDim2 = VoxelWorld.ChunkVoxelDim2;
		double voxelSize = VoxelSize;
		double num2 = (double)box.Stride * voxelSize;
		double num3 = num2 * 3.0;
		double num4 = (double)chunkSize * 1.732051 + num3;
		double num5 = PlanetRadius - 10000.0;
		double num6 = PlanetRadius + 1000.0;
		isEmpty = num + num4 < num5 || num - num4 > num6;
		if (isEmpty && !forceCreate)
		{
			return;
		}
		float num7 = (float)num2 * 16f;
		float min = 0f - num7;
		Vector3I min2 = box.Min;
		Vector3D b = new Vector3D(min2.X, min2.Y, min2.Z) * voxelSize;
		if (!forceCreate)
		{
			int num8 = chunkVoxelDim * box.Stride;
			float num9 = (float)((double)num8 * voxelSize * 1.0);
			float num10 = num9 * 10f;
			float num11 = num10;
			float num12 = 0f - num10;
			for (int i = 0; i < 2; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					for (int k = 0; k < 2; k++)
					{
						Vector3D pos = new Vector3D(i * num8, j * num8, k * num8) + b;
						float terrainValue = GetTerrainValue(pos);
						float num13 = MathF.Abs(terrainValue);
						num10 = ((num13 < num10) ? num13 : num10);
						num11 = ((terrainValue < num11) ? terrainValue : num11);
						num12 = ((terrainValue > num12) ? terrainValue : num12);
					}
				}
			}
			if (num10 > num9 && num11 > 0f == num12 > 0f)
			{
				isEmpty = true;
				return;
			}
		}
		for (int l = 0; l < chunkVoxelDim; l++)
		{
			for (int m = 0; m < chunkVoxelDim; m++)
			{
				for (int n = 0; n < chunkVoxelDim; n++)
				{
					int num14 = l + m * chunkVoxelDim + n * chunkVoxelDim2;
					Vector3D pos2 = new Vector3D((double)l * num2, (double)m * num2, (double)n * num2) + b;
					float terrainValue2 = GetTerrainValue(pos2);
					values[num14] = FloatUtil.Clamp(terrainValue2, min, num7);
				}
			}
		}
	}

	public override void GetMaterial(VoxelWorldChunk chunk, in Vector3 vp, out VoxelMaterial m)
	{
		VoxelBox box = chunk.Box;
		Vector3I min = box.Min;
		int stride = box.Stride;
		Vector3D pos = (new Vector3D(min.X, min.Y, min.Z) + new Vector3D(in vp) * stride) * VoxelSize;
		Colour black = Colour.Black;
		StrataSample strataSample = SampleStrata(in pos, SampleTectonics(in pos));
		black = ((strataSample.LayerID < 0) ? Colour.OrangeRed : strataSample.Block.Layers[strataSample.LayerID].Colour);
		m = new VoxelMaterial
		{
			Colour = black,
			MaterialIndices = default,
			MaterialWeights = default
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetTerrainValue(Vector3D pos)
	{
		if (pos.X < 0.0)
		{
			return (float)pos.X;
		}
		double num = pos.Length();
		double num2 = PlanetRadius - 1.0;
		float num3 = (float)(num2 - num);
		Vector3D a = pos * (1.0 / num);
		float num4 = MathF.Abs(num3);
		float num5 = 10f;
		float num6 = 50f;
		float num7 = 0f;
		if (num4 < num6)
		{
			double num8 = 0.01;
			float num9 = Noise.IQNoise3DALUFBM((pos * num8).ToVector3(), 2u, 4.73f, 0.35f) * num5;
			float num10 = FloatUtil.Saturate(1f - (num4 - num5) / (num6 - num5));
			num7 = num9 * num10;
			num3 += num7;
		}
		float num11 = 30f;
		float num12 = -10f;
		float num13 = num11 + 10f;
		if (num3 > num12 && num3 < num13)
		{
			Vector3D pos2 = pos + (a * (num2 + (double)num7) - pos) * 0.5;
			StrataSample strataSample = SampleStrata(in pos2, SampleTectonics(in pos2));
			float num14 = 0f;
			float num15 = 0f;
			if (strataSample.LayerID >= 0)
			{
				ref StrataLayer reference = ref strataSample.Block.Layers[strataSample.LayerID];
				num14 = reference.Brittle;
				num15 = reference.Eroding;
			}
			double num16 = strataSample.DistToPrev + strataSample.DistToNext;
			double num17 = Math.Pow(Math.Abs(strataSample.DistToNext / num16 * 2.0 - 1.0), 0.9f + num14);
			float num18 = (float)((1.0 - num17) * num16) * (num15 + 0.1f) * 0.01f * num11;
			num3 -= num18;
		}
		return num3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public TectonicSample SampleTectonics(in Vector3D pos)
	{
		TectonicSample result = default;
		float num = 0.1f;
		double num2 = 5E-05 + 5E-06 * (double)num;
		Vector4 vector = Noise.IQNoise3DALUDerivFBM((pos * num2).ToVector3(), 3u, 2.73f + num * 1.5f, 0.5f);
		double num3 = 10000.0 * (double)num;
		Vector3D v = pos + new Vector3D(vector.X, vector.Y, vector.Z) * num3;
		result.StrataDepth = PlanetRadius - v.Length();
		int num4 = 0;
		Vector3D.Normalize(in v).ToVector3();
		ref TectonicPlate reference = ref TectonicPlates[num4];
		result.BasementDepth = reference.BasementDepth;
		result.MantleDepth = reference.MantleDepth;
		return result;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public StrataSample SampleStrata(in Vector3D pos, in TectonicSample tectonics)
	{
		StrataBlock basementStrata = BasementStrata;
		double num = tectonics.StrataDepth;
		if (num < 0.0)
		{
			basementStrata = CoverStrata;
		}
		else if (num < tectonics.BasementDepth)
		{
			basementStrata = SedimentStrata;
		}
		else
		{
			if (!(num < tectonics.MantleDepth))
			{
				return new StrataSample
				{
					Block = BasementStrata,
					DistToNext = 0.5,
					DistToPrev = num - tectonics.MantleDepth,
					LayerID = -1
				};
			}
			basementStrata = BasementStrata;
			num -= tectonics.BasementDepth;
		}
		double num2 = 0.02;
		double lensOffset = (double)Noise.IQNoise3DALUFBM((pos * num2).ToVector3(), 2u, 3.73f, 0.5f) * 5.0;
		return basementStrata.Sample(num, lensOffset);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void GetFaceCoord(in Vector3D sc, out FaceCoord pfc)
	{
		Vector3D vector3D = Vector3D.Abs(in sc);
		double num = Math.Max(Math.Max(vector3D.X, vector3D.Y), vector3D.Z);
		Vector3D b = sc * (1.0 / num);
		int num2 = ((!(vector3D.Z > vector3D.X)) ? ((vector3D.Y > vector3D.X) ? 1 : 0) : ((!(vector3D.Z > vector3D.Y)) ? 1 : 2));
		pfc.Face = num2 * 2 + ((!((float)Math.Sign(sc.Component(num2)) > 0f)) ? 1 : 0);
		pfc.X = FloatUtil.Saturate(Vector3D.Dot(in FaceXAxes[pfc.Face], in b) * 0.5 + 0.5);
		pfc.Y = FloatUtil.Saturate(Vector3D.Dot(in FaceYAxes[pfc.Face], in b) * 0.5 + 0.5);
	}
}
