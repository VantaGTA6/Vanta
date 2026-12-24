using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Engine;

public class Water
{
	public WaterOcean Ocean;

	public WaterPatch[] Patches;

	public bool PatchesChanged;

	public bool PatchesMinMaxChanged;

	public Vector2 PatchesMin;

	public Vector2 PatchesMax;

	public Vector3 StreamPos;

	public float PatchLodDist;

	public List<int> LodPatchIndices = new List<int>();

	public List<int> HDPatchIndices = new List<int>();

	public HashSet<int> HDPatches = new HashSet<int>();

	public Entity LodEntity;

	public Piece LodPiece;

	public Shape LodMesh;

	public Vector2 TexcoordMin = new Vector2(-1000f);

	public Vector2 TexcoordMax = new Vector2(1000f);

	public Texture ColourTexture;

	public Colour BaseColour = new Colour(0f, 0.1f, 0.2f, 0.3f);

	public ColourF AbsorbColour = new ColourF(0.2f, 0.04f, 0.02f, 0f);

	public Vector3 RippleSize = new Vector3(0.75f, 0.75f, 0.5f);

	public float RippleSpeed = 1.5f;

	public float PlanetRadius = 6000000f;

	public float SeaLevelZ;

	public Entity OceanEntity;

	public Piece OceanPiece;

	public Shape OceanMesh;

	/// <summary>
	/// Distance along a ray to the water surface seen from above, or null. The direction must be normalised. Water is not part
	/// of the scene's models, so the rays of the editor go through it to the sea bed.
	/// </summary>
	public float? SurfaceDistance(Ray ray)
	{
		if (Patches == null || !(ray.Direction.Z < 0f))
			return null;
		float nearest = float.MaxValue;
		foreach (WaterPatch patch in Patches)
		{
			float distance = (patch.Height - ray.Position.Z) / ray.Direction.Z;
			if (!(distance >= 0f) || distance >= nearest)
				continue;
			float x = ray.Position.X + ray.Direction.X * distance, y = ray.Position.Y + ray.Direction.Y * distance;
			if (x >= patch.Min.X && x <= patch.Max.X && y >= patch.Min.Y && y <= patch.Max.Y)
				nearest = distance;
		}
		return nearest < float.MaxValue ? nearest : null;
	}

	public void Update(float elapsed)
	{
		Ocean?.Update(elapsed);
	}

	public void StreamUpdate(Vector3 pos)
	{
		StreamPos = pos;
		LodPatchIndices.Clear();
		HDPatchIndices.Clear();
		if (Patches != null)
		{
			BoundingBox box = new BoundingBox(new Vector3(0f - PatchLodDist), new Vector3(PatchLodDist));
			for (int i = 0; i < Patches.Length; i++)
			{
				BoundingBox box2 = Patches[i].Box;
				((PatchLodDist > 0f && box2.Intersects(ref box)) ? HDPatchIndices : LodPatchIndices).Add(i);
			}
		}
		bool flag = PatchesChanged || HDPatchIndices.Count != HDPatches.Count;
		if (!flag)
		{
			foreach (int hDPatchIndex in HDPatchIndices)
			{
				if (!HDPatches.Contains(hDPatchIndex))
				{
					flag = true;
					break;
				}
			}
		}
		if (!flag)
		{
			return;
		}
		PatchesChanged = false;
		HDPatches.Clear();
		foreach (int hDPatchIndex2 in HDPatchIndices)
		{
			HDPatches.Add(hDPatchIndex2);
		}
		BuildLodMesh();
		if (PatchesMinMaxChanged)
		{
			PatchesMinMaxChanged = false;
			BuildOceanMesh();
		}
	}

	private void BuildLodMesh()
	{
		List<Vector3> list = new List<Vector3>();
		List<MeshPolygon> list2 = new List<MeshPolygon>();
		List<ushort> list3 = new List<ushort>();
		Vector2 vector = new Vector2(float.MaxValue);
		Vector2 vector2 = new Vector2(float.MinValue);
		WaterPatch[] patches = Patches;
		if (patches != null)
		{
			for (int i = 0; i < patches.Length; i++)
			{
				if (HDPatches == null || !HDPatches.Contains(i))
				{
					ref WaterPatch reference = ref patches[i];
					vector = Vector2.Min(vector, reference.Min);
					vector2 = Vector2.Max(vector2, reference.Max);
					Vector3 item = new Vector3(reference.Min.X, reference.Min.Y, reference.Height);
					Vector3 item2 = new Vector3(reference.Max.X, reference.Min.Y, reference.Height);
					Vector3 item3 = new Vector3(reference.Min.X, reference.Max.Y, reference.Height);
					Vector3 item4 = new Vector3(reference.Max.X, reference.Max.Y, reference.Height);
					uint triangleIndex = (uint)(list3.Count / 3);
					int count = list.Count;
					ushort item5 = (ushort)count;
					ushort item6 = (ushort)(count + 1);
					ushort item7 = (ushort)(count + 2);
					ushort item8 = (ushort)(count + 3);
					switch (reference.Shape)
					{
					case WaterPatchShape.Quad:
						list.Add(item);
						list.Add(item2);
						list.Add(item3);
						list.Add(item4);
						list3.Add(item5);
						list3.Add(item6);
						list3.Add(item7);
						list3.Add(item7);
						list3.Add(item6);
						list3.Add(item8);
						break;
					case WaterPatchShape.TriSW:
						list.Add(item);
						list.Add(item2);
						list.Add(item3);
						list3.Add(item5);
						list3.Add(item6);
						list3.Add(item7);
						break;
					case WaterPatchShape.TriNW:
						list.Add(item);
						list.Add(item4);
						list.Add(item3);
						list3.Add(item5);
						list3.Add(item6);
						list3.Add(item7);
						break;
					case WaterPatchShape.TriNE:
						list.Add(item2);
						list.Add(item4);
						list.Add(item3);
						list3.Add(item5);
						list3.Add(item6);
						list3.Add(item7);
						break;
					case WaterPatchShape.TriSE:
						list.Add(item);
						list.Add(item2);
						list.Add(item4);
						list3.Add(item5);
						list3.Add(item6);
						list3.Add(item7);
						break;
					}
					if (reference.Shape == WaterPatchShape.Quad)
					{
						list2.Add(new MeshPolygon
						{
							TriangleIndex = triangleIndex,
							TriangleCount = 2u
						});
					}
					else
					{
						list2.Add(new MeshPolygon
						{
							TriangleIndex = triangleIndex,
							TriangleCount = 1u
						});
					}
				}
			}
		}
		// Compare the actual stored bounds, not the temporary empty-mesh sentinels.
		Vector2 min = vector.X != float.MaxValue ? vector : Vector2.Zero;
		Vector2 max = vector2.X != float.MinValue ? vector2 : Vector2.Zero;
		PatchesMinMaxChanged |= min != PatchesMin || max != PatchesMax;
		PatchesMin = min;
		PatchesMax = max;
		if (list.Count == 0 || list3.Count == 0)
		{
			LodEntity?.SetPiece(null);
			return;
		}
		ShapeVertex[] array = new ShapeVertex[list.Count];
		for (int j = 0; j < list.Count; j++)
		{
			Vector3 vector3 = list[j];
			ref ShapeVertex reference2 = ref array[j];
			reference2.Position = new Vector4(vector3, 1f);
			reference2.Normal = Vector3.UnitZ;
			reference2.Colour = Colour.White;
			reference2.Texcoord = (vector3.XY() - TexcoordMin) / (TexcoordMax - TexcoordMin);
			reference2.Tangent = Vector4.UnitX;
		}
		ushort[] array2 = list3.ToArray();
		MeshPolygon[] polygons = list2.ToArray();
		if (LodMesh == null)
		{
			LodMesh = Shape.Create("WaterLod", array, array2);
			LodMesh.SetPolygons(polygons);
			LodMesh.SetCoreShader<RefractShader>(ShaderBucket.Translucency);
			LodMesh.ShaderInputs = LodMesh.Shader.CreateShaderInputs();
			LodMesh.ShaderInputs.SetUInt32(75492210u, 2u);
			LodMesh.ShaderInputs.SetUInt32(1436067059u, 2u);
			LodMesh.ShaderInputs.SetFloat(995489330u, 0.95f);
			LodMesh.ShaderInputs.SetFloat4(2592033103u, AbsorbColour);
			LodMesh.ShaderInputs.SetFloat(3432466890u, 5f);
			LodMesh.ShaderInputs.SetFloat3(580270837u, RippleSize);
			LodMesh.ShaderInputs.SetFloat(2770561258u, RippleSpeed);
			LodMesh.Textures = new Texture[3];
			LodMesh.Textures[0] = ColourTexture;
			LodPiece = new Piece(LodMesh, 1E+09f);
			LodPiece.ImmediateLoad = true;
			LodPiece.AllModels[0].RenderInShadowView = false;
			LodEntity?.SetPiece(LodPiece);
		}
		else
		{
			LodMesh.SetVertices(array);
			LodMesh.SetIndices(array2);
			LodMesh.SetPolygons(polygons);
			LodMesh.Textures[0] = ColourTexture;
			LodMesh.EditorVersion++;
			LodMesh.UpdateType = MeshUpdateType.Full;
			LodMesh.UpdateThisFrame = true;
			LodMesh.BuildBVH();
			LodMesh.UpdateBounds();
			LodPiece.UpdateBounds();
			LodEntity?.UpdateBounds();
		}
		if (LodEntity == null)
		{
			LodEntity = new Entity(LodPiece);
		}
		else if (LodEntity.Piece != LodPiece)
		{
			// An empty patch refresh detached the existing entity; reconnect its
			// rebuilt piece without replacing the world-registered entity.
			LodEntity.SetPiece(LodPiece);
		}
	}

	private void BuildOceanMesh()
	{
		int subdivisions = 20;
		Dictionary<Vector3, int> pdict = new Dictionary<Vector3, int>();
		List<Vector3> points = new List<Vector3>();
		List<MeshPolygon> polys = new List<MeshPolygon>();
		List<ushort> inds = new List<ushort>();
		Vector2 patchesMin = PatchesMin;
		Vector2 patchesMax = PatchesMax;
		if (!(patchesMax.X > patchesMin.X && patchesMax.Y > patchesMin.Y))
		{
			// Without an area of masked patches there is no justified horizon
			// boundary. Keep the previous entity detached rather than uploading
			// an empty mesh or retaining its old visible geometry.
			OceanEntity?.SetPiece(null);
			return;
		}
		float planetRadius = PlanetRadius;
		Vector2 vector = patchesMin + (patchesMax - patchesMin) * 0.5f;
		Vector3 offset = new Vector3(vector, SeaLevelZ);
		patchesMin -= vector;
		patchesMax -= vector;
		float waterrad = planetRadius + SeaLevelZ;
		if (patchesMin != patchesMax)
		{
			Vector2 vector2 = patchesMin;
			Vector2 vector3 = new Vector2(patchesMax.X, patchesMin.Y);
			Vector2 vector4 = new Vector2(patchesMin.X, patchesMax.Y);
			Vector2 vector5 = patchesMax;
			Vector2 vector6 = new Vector2(0f - planetRadius, 0f - planetRadius);
			Vector2 vector7 = new Vector2(planetRadius, 0f - planetRadius);
			Vector2 vector8 = new Vector2(0f - planetRadius, planetRadius);
			Vector2 vector9 = new Vector2(planetRadius, planetRadius);
			addTopQuad(vector2, vector3, vector6, vector7);
			addTopQuad(vector3, vector5, vector7, vector9);
			addTopQuad(vector5, vector4, vector9, vector8);
			addTopQuad(vector4, vector2, vector8, vector6);
		}
		ShapeVertex[] array = new ShapeVertex[points.Count];
		for (int i = 0; i < points.Count; i++)
		{
			Vector3 vector10 = points[i];
			ref ShapeVertex reference = ref array[i];
			reference.Position = new Vector4(vector10, 1f);
			reference.Normal = Vector3.UnitZ;
			reference.Colour = Colour.White;
			reference.Texcoord = (vector10.XY() - TexcoordMin) / (TexcoordMax - TexcoordMin);
			reference.Tangent = Vector4.UnitX;
		}
		ushort[] array2 = inds.ToArray();
		MeshPolygon[] polygons = polys.ToArray();
		if (OceanMesh == null)
		{
			OceanMesh = Shape.Create("Ocean", array, array2);
			OceanMesh.SetPolygons(polygons);
			OceanMesh.SetCoreShader<RefractShader>(ShaderBucket.Translucency);
			OceanMesh.ShaderInputs = OceanMesh.Shader.CreateShaderInputs();
			OceanMesh.ShaderInputs.SetUInt32(75492210u, 2u);
			OceanMesh.ShaderInputs.SetUInt32(1436067059u, 2u);
			OceanMesh.ShaderInputs.SetFloat(995489330u, 0.95f);
			OceanMesh.ShaderInputs.SetFloat4(2592033103u, AbsorbColour);
			OceanMesh.ShaderInputs.SetFloat(3432466890u, 5f);
			OceanMesh.ShaderInputs.SetFloat3(580270837u, RippleSize);
			OceanMesh.ShaderInputs.SetFloat(2770561258u, RippleSpeed);
			OceanMesh.Textures = new Texture[3];
			OceanMesh.Textures[0] = ColourTexture;
			OceanPiece = new Piece(OceanMesh, 1E+09f);
			OceanPiece.ImmediateLoad = true;
			OceanPiece.AllModels[0].RenderInShadowView = false;
			OceanEntity?.SetPiece(OceanPiece);
		}
		else
		{
			OceanMesh.SetVertices(array);
			OceanMesh.SetIndices(array2);
			OceanMesh.SetPolygons(polygons);
			OceanMesh.Textures[0] = ColourTexture;
			OceanMesh.EditorVersion++;
			OceanMesh.UpdateType = MeshUpdateType.Full;
			OceanMesh.UpdateThisFrame = true;
			OceanMesh.BuildBVH();
			OceanMesh.UpdateBounds();
			OceanPiece.UpdateBounds();
			OceanEntity?.UpdateBounds();
		}
		if (OceanEntity == null)
		{
			OceanEntity = new Entity(OceanPiece);
		}
		else if (OceanEntity.Piece != OceanPiece)
		{
			OceanEntity.SetPiece(OceanPiece);
		}
		int addPoint(Vector3 p)
		{
			if (pdict.TryGetValue(p, out var value))
			{
				return value;
			}
			value = points.Count;
			points.Add(p);
			pdict[p] = value;
			return value;
		}
		void addQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
		{
			uint triangleIndex = (uint)(inds.Count / 3);
			int num = addPoint(v0);
			int num2 = addPoint(v1);
			int num3 = addPoint(v2);
			int num4 = addPoint(v3);
			inds.Add((ushort)num);
			inds.Add((ushort)num3);
			inds.Add((ushort)num2);
			inds.Add((ushort)num2);
			inds.Add((ushort)num3);
			inds.Add((ushort)num4);
			polys.Add(new MeshPolygon
			{
				TriangleIndex = triangleIndex,
				TriangleCount = 2u
			});
		}
		void addTopQuad(Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3)
		{
			float num = 1f / (float)subdivisions;
			for (int j = 0; j < subdivisions; j++)
			{
				float amount = (float)j * num;
				float amount2 = (float)(j + 1) * num;
				Vector2 value = Vector2.Lerp(v0, v1, amount);
				Vector2 value2 = Vector2.Lerp(v0, v1, amount2);
				Vector2 value3 = Vector2.Lerp(v2, v3, amount);
				Vector2 value4 = Vector2.Lerp(v2, v3, amount2);
				for (int k = 0; k < subdivisions; k++)
				{
					float num2 = (float)k * num;
					num2 *= num2;
					float num3 = (float)(k + 1) * num;
					num3 *= num3;
					int num4 = ((k != 0) ? 1 : 0);
					Vector2 vector11 = Vector2.Lerp(value, value3, num2);
					Vector2 vector12 = Vector2.Lerp(value2, value4, num2);
					Vector2 vector13 = Vector2.Lerp(value, value3, num3);
					Vector2 vector14 = Vector2.Lerp(value2, value4, num3);
					Vector3 vector15 = spherifyOffset(vector11, waterrad) * num4;
					Vector3 vector16 = spherifyOffset(vector12, waterrad) * num4;
					Vector3 vector17 = spherifyOffset(vector13, waterrad);
					Vector3 vector18 = spherifyOffset(vector14, waterrad);
					Vector3 v4 = new Vector3(vector11, 0f) + offset + vector15;
					Vector3 v5 = new Vector3(vector12, 0f) + offset + vector16;
					Vector3 v6 = new Vector3(vector13, 0f) + offset + vector17;
					Vector3 v7 = new Vector3(vector14, 0f) + offset + vector18;
					addQuad(v4, v5, v6, v7);
				}
			}
		}
		static Vector3 spherifyOffset(Vector2 p, float rad)
		{
			Vector3D v = new Vector3D(p.X, p.Y, rad);
			return (Vector3D.Normalize(in v) * rad - v).ToVector3();
		}
	}
}
