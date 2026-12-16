using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class MeshEditorItem
{
	public struct EdgeKey(int a, int b)
	{
		public int Index1 = Math.Min(a, b);

		public int Index2 = Math.Max(a, b);

		public override bool Equals([NotNullWhen(true)] object obj)
		{
			if (obj == null)
			{
				return false;
			}
			if (!(obj is EdgeKey edgeKey))
			{
				return false;
			}
			return edgeKey == this;
		}

		public override int GetHashCode()
		{
			return (Index1, Index2).GetHashCode();
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool operator ==(EdgeKey left, EdgeKey right)
		{
			if (left.Index1 == right.Index1)
			{
				return left.Index2 == right.Index2;
			}
			return false;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool operator !=(EdgeKey left, EdgeKey right)
		{
			if (left.Index1 == right.Index1)
			{
				return left.Index2 != right.Index2;
			}
			return true;
		}
	}

	public Mesh Source;

	public Entity BaseEntity;

	public Entity OverEntity;

	public MeshEditorDisplayMesh BaseMesh;

	public MeshEditorDisplayMesh EdgesMesh;

	public MeshEditorDisplayMesh VertsMesh;

	public MeshEditorDisplayMesh SelFacesMesh;

	public MeshEditorDisplayMesh SelEdgesMesh;

	public MeshEditorDisplayMesh SelVertsMesh;

	public ShapeVertex[] BaseVerts;

	public List<Vector3> VertexList = new List<Vector3>();

	public Dictionary<Vector3, int> VertexDict = new Dictionary<Vector3, int>();

	public Dictionary<EdgeKey, int> EdgeDict = new Dictionary<EdgeKey, int>();

	public List<ShapeVertex> EdgeVerts = new List<ShapeVertex>();

	public int[] EdgeIndexMap;

	public int[] VertexIndexMap;

	public Transform EditorTransform = Transform.Identity;

	public Colour BaseMeshColour = new Colour(EditorScene.MeshEditorBaseColourSetting.GetVector4());

	public Colour EdgeMeshColour = new Colour(EditorScene.MeshEditorEdgeColourSetting.GetVector4());

	public Colour HoveredFaceColour = new Colour(EditorScene.HoverOutlineColourSetting.GetVector4());

	public Colour HoveredEdgeColour = new Colour(EditorScene.HoverOutlineColourSetting.GetVector4().XYZ(), 0.75f);

	public Colour HoveredVertColour = new Colour(EditorScene.HoverOutlineColourSetting.GetVector4().XYZ(), 0.75f);

	public Colour SelectedFaceColour = new Colour(EditorScene.SelectionOutlineColourSetting.GetVector4());

	public Colour SelectedEdgeColour = new Colour(EditorScene.SelectionOutlineColourSetting.GetVector4().XYZ(), 1f);

	public Colour SelectedVertColour = new Colour(EditorScene.SelectionOutlineColourSetting.GetVector4().XYZ(), 1f);

	private ChangeDetector<int> HoveredFaces;

	private ChangeDetector<int> HoveredEdges;

	private ChangeDetector<int> HoveredVerts;

	private ChangeDetector<int> SelectedFaces;

	private ChangeDetector<int> SelectedEdges;

	private ChangeDetector<int> SelectedVerts;

	private HashSet<int> TransformVerts;

	private HashSet<int> DeleteFaces;

	private HashSet<int> DeletePolys;

	private HashSet<int> DeleteVerts;

	public MeshEditorItem(Mesh source)
	{
		Source = source;
		if (source.Indices != null && source.Topology == MeshTopology.TriangleList)
		{
			UpdateBaseVerts();
			if (BaseVerts != null && BaseVerts.Length >= 3)
			{
				BaseMesh = new MeshEditorDisplayMesh(BaseVerts, MeshTopology.TriangleList, selection: false);
				EdgesMesh = new MeshEditorDisplayMesh(EdgeVerts.ToArray(), MeshTopology.LineList, selection: false);
				SelFacesMesh = new MeshEditorDisplayMesh(new ShapeVertex[3], MeshTopology.TriangleList, selection: true);
				SelFacesMesh.Enabled = false;
				SelEdgesMesh = new MeshEditorDisplayMesh(new ShapeVertex[2], MeshTopology.LineList, selection: true);
				SelEdgesMesh.Enabled = false;
				SelVertsMesh = new MeshEditorDisplayMesh(new ShapeVertex[1], MeshTopology.PointList, selection: true);
				SelVertsMesh.Enabled = false;
				BaseEntity = new Entity(new Piece("BaseMesh", 10000f, BaseMesh));
				OverEntity = new Entity(new Piece("OverMesh", 10000f, EdgesMesh, SelFacesMesh, SelEdgesMesh, SelVertsMesh));
			}
		}
	}

	private void UpdateBaseVerts()
	{
		VertexDict.Clear();
		VertexList.Clear();
		EdgeDict.Clear();
		EdgeVerts.Clear();
		ushort[] indices = Source.Indices;
		if (indices == null)
		{
			return;
		}
		int num = indices.Length / 3;
		int num2 = num * 3;
		int num3 = 0;
		if (BaseVerts == null || BaseVerts.Length != num2)
		{
			BaseVerts = new ShapeVertex[num2];
			VertexIndexMap = new int[num2];
			EdgeIndexMap = new int[num2];
		}
		for (int i = 0; i < num2; i++)
		{
			ushort i2 = indices[i];
			Vector3 vertexPosition = Source.GetVertexPosition(i2);
			BaseVerts[i] = new ShapeVertex
			{
				Position = new Vector4(vertexPosition, 0f),
				Colour = BaseMeshColour
			};
			if (!VertexDict.TryGetValue(vertexPosition, out var value))
			{
				value = VertexList.Count;
				VertexDict[vertexPosition] = value;
				VertexList.Add(vertexPosition);
			}
			VertexIndexMap[i] = value;
		}
		for (int j = 0; j < num; j++)
		{
			int num4 = j * 3;
			int num5 = num4 + 1;
			int num6 = num4 + 2;
			Vector4 position = BaseVerts[num4].Position;
			Vector4 position2 = BaseVerts[num5].Position;
			Vector4 position3 = BaseVerts[num6].Position;
			int num7 = VertexDict[position.XYZ()];
			int num8 = VertexDict[position2.XYZ()];
			int num9 = VertexDict[position3.XYZ()];
			EdgeKey key = new EdgeKey(num7, num8);
			EdgeKey key2 = new EdgeKey(num8, num9);
			EdgeKey key3 = new EdgeKey(num9, num7);
			if (!EdgeDict.TryGetValue(key, out var value2))
			{
				EdgeDict[key] = num3;
				value2 = num3;
				num3++;
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position,
					Colour = EdgeMeshColour
				});
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position2,
					Colour = EdgeMeshColour
				});
			}
			if (!EdgeDict.TryGetValue(key2, out var value3))
			{
				EdgeDict[key2] = num3;
				value3 = num3;
				num3++;
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position2,
					Colour = EdgeMeshColour
				});
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position3,
					Colour = EdgeMeshColour
				});
			}
			if (!EdgeDict.TryGetValue(key3, out var value4))
			{
				EdgeDict[key3] = num3;
				value4 = num3;
				num3++;
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position3,
					Colour = EdgeMeshColour
				});
				EdgeVerts.Add(new ShapeVertex
				{
					Position = position,
					Colour = EdgeMeshColour
				});
			}
			EdgeIndexMap[num4] = value2;
			EdgeIndexMap[num5] = value3;
			EdgeIndexMap[num6] = value4;
		}
		if (BaseMesh != null)
		{
			BaseMesh.UpdateVertices(BaseVerts);
		}
		if (EdgesMesh != null)
		{
			ShapeVertex[] array = EdgesMesh.Vertices;
			if (array.Length != EdgeVerts.Count)
			{
				array = EdgeVerts.ToArray();
			}
			else
			{
				for (int k = 0; k < array.Length; k++)
				{
					array[k] = EdgeVerts[k];
				}
			}
			EdgesMesh.UpdateVertices(array);
		}
		HoveredFaces?.Clear();
		HoveredEdges?.Clear();
		HoveredVerts?.Clear();
		SelectedFaces?.Clear();
		SelectedEdges?.Clear();
		SelectedVerts?.Clear();
	}

	private void SourceMeshUpdate()
	{
		UpdateBaseVerts();
		Source.UpdateBounds();
		Source.BuildBVH();
		Source.UpdateType = MeshUpdateType.Full;
		Source.UpdateThisFrame = true;
	}

	public void UpdateFrom(in EditorSelectionItem item, bool selected, bool hovered)
	{
		if (BaseEntity == null || OverEntity == null)
		{
			return;
		}
		Entity entity = item.Entity;
		Transform xform = item.GetMeshEditorTransform();
		UpdateEntity(BaseEntity, entity, in xform);
		UpdateEntity(OverEntity, entity, in xform);
		if (!(selected | hovered))
		{
			return;
		}
		switch (item.Type)
		{
		case EditorSelectionType.MeshFace:
			if (item.MeshPolygonID >= 0 && Source.Polygons != null && item.MeshPolygonID < Source.Polygons.Length)
			{
				MeshPolygon meshPolygon = Source.Polygons[item.MeshPolygonID];
				for (int i = 0; i < meshPolygon.TriangleCount; i++)
				{
					AddSelectedFace((int)meshPolygon.TriangleIndex + i, hovered);
				}
			}
			else
			{
				AddSelectedFace(item.MeshFaceID, hovered);
			}
			break;
		case EditorSelectionType.MeshEdge:
			AddSelectedEdge(item.MeshEdgeID, hovered);
			break;
		case EditorSelectionType.MeshVertex:
			AddSelectedVert(item.MeshVertexID, hovered);
			break;
		}
	}

	private void UpdateEntity(Entity target, Entity src, in Transform xform)
	{
		target.Position = xform.Position;
		target.Position64 = src.Position64;
		target.Orientation = xform.Orientation;
		target.Scale = xform.Scale;
		target.BoundingBox = src.BoundingBox;
		target.BoundingSphere = src.BoundingSphere;
		target.Skeleton = src.Skeleton ?? src.Piece?.Skeleton;
		target.UpdateWorldTransform();
	}

	private void AddSelectedFace(int i, bool hovered)
	{
		if (i < 0)
		{
			return;
		}
		if (hovered)
		{
			if (HoveredFaces == null)
			{
				HoveredFaces = new ChangeDetector<int>();
			}
			HoveredFaces.Add(i);
		}
		else
		{
			if (SelectedFaces == null)
			{
				SelectedFaces = new ChangeDetector<int>();
			}
			SelectedFaces.Add(i);
		}
	}

	private void AddSelectedEdge(int i, bool hovered)
	{
		if (i < 0)
		{
			return;
		}
		if (hovered)
		{
			if (HoveredEdges == null)
			{
				HoveredEdges = new ChangeDetector<int>();
			}
			HoveredEdges.Add(i);
		}
		else
		{
			if (SelectedEdges == null)
			{
				SelectedEdges = new ChangeDetector<int>();
			}
			SelectedEdges.Add(i);
		}
	}

	private void AddSelectedVert(int i, bool hovered)
	{
		if (i < 0)
		{
			return;
		}
		if (hovered)
		{
			if (HoveredVerts == null)
			{
				HoveredVerts = new ChangeDetector<int>();
			}
			HoveredVerts.Add(i);
		}
		else
		{
			if (SelectedVerts == null)
			{
				SelectedVerts = new ChangeDetector<int>();
			}
			SelectedVerts.Add(i);
		}
	}

	public void ProcessUpdates()
	{
		bool flag = HoveredFaces?.CheckForChangesAndReset() ?? false;
		bool flag2 = HoveredEdges?.CheckForChangesAndReset() ?? false;
		bool flag3 = HoveredVerts?.CheckForChangesAndReset() ?? false;
		bool flag4 = SelectedFaces?.CheckForChangesAndReset() ?? false;
		bool flag5 = SelectedEdges?.CheckForChangesAndReset() ?? false;
		bool flag6 = SelectedVerts?.CheckForChangesAndReset() ?? false;
		if (!(flag | flag2 | flag3 | flag4 | flag5 | flag6))
		{
			return;
		}
		if (flag4 | flag)
		{
			List<ShapeVertex> list = new List<ShapeVertex>();
			if (SelectedFaces != null)
			{
				foreach (int previou in SelectedFaces.Previous)
				{
					int num = previou * 3;
					list.Add(GetSelectedFaceVert(num, hovered: false));
					list.Add(GetSelectedFaceVert(num + 1, hovered: false));
					list.Add(GetSelectedFaceVert(num + 2, hovered: false));
				}
			}
			if (HoveredFaces != null)
			{
				foreach (int previou2 in HoveredFaces.Previous)
				{
					int num2 = previou2 * 3;
					list.Add(GetSelectedFaceVert(num2, hovered: true));
					list.Add(GetSelectedFaceVert(num2 + 1, hovered: true));
					list.Add(GetSelectedFaceVert(num2 + 2, hovered: true));
				}
			}
			if (list.Count == 0)
			{
				SelFacesMesh.Enabled = false;
			}
			else
			{
				SelFacesMesh.UpdateVertices(list.ToArray());
				SelFacesMesh.Enabled = true;
			}
		}
		if (flag5 | flag2)
		{
			List<ShapeVertex> list2 = new List<ShapeVertex>();
			if (SelectedEdges != null)
			{
				foreach (int previou3 in SelectedEdges.Previous)
				{
					Mesh.GetEdgeIndicesIB(previou3, out var ind, out var ind2);
					list2.Add(GetSelectedEdgeVert(ind, hovered: false));
					list2.Add(GetSelectedEdgeVert(ind2, hovered: false));
				}
			}
			if (HoveredEdges != null)
			{
				foreach (int previou4 in HoveredEdges.Previous)
				{
					Mesh.GetEdgeIndicesIB(previou4, out var ind3, out var ind4);
					list2.Add(GetSelectedEdgeVert(ind3, hovered: true));
					list2.Add(GetSelectedEdgeVert(ind4, hovered: true));
				}
			}
			if (list2.Count == 0)
			{
				SelEdgesMesh.Enabled = false;
			}
			else
			{
				SelEdgesMesh.UpdateVertices(list2.ToArray());
				SelEdgesMesh.Enabled = true;
			}
		}
		if (flag6 | flag3)
		{
			List<ShapeVertex> list3 = new List<ShapeVertex>();
			if (SelectedVerts != null)
			{
				foreach (int previou5 in SelectedVerts.Previous)
				{
					list3.Add(GetSelectedVertVert(previou5, hovered: false));
				}
			}
			if (HoveredVerts != null)
			{
				foreach (int previou6 in HoveredVerts.Previous)
				{
					list3.Add(GetSelectedVertVert(previou6, hovered: true));
				}
			}
			if (list3.Count == 0)
			{
				SelVertsMesh.Enabled = false;
			}
			else
			{
				SelVertsMesh.UpdateVertices(list3.ToArray());
				SelVertsMesh.Enabled = true;
			}
		}
		int num3 = SelectedFaces?.Previous.Count ?? 0;
		int num4 = SelectedEdges?.Previous.Count ?? 0;
		int num5 = SelectedVerts?.Previous.Count ?? 0;
		bool enabled = num3 > 0 || num4 > 0 || num5 > 0;
		BaseMesh.Enabled = enabled;
		EdgesMesh.Enabled = enabled;
	}

	private ShapeVertex GetSelectedFaceVert(int i, bool hovered)
	{
		return new ShapeVertex
		{
			Position = GetBaseVertexPosition(i),
			Colour = (hovered ? HoveredFaceColour : SelectedFaceColour)
		};
	}

	private ShapeVertex GetSelectedEdgeVert(int i, bool hovered)
	{
		return new ShapeVertex
		{
			Position = GetBaseVertexPosition(i),
			Colour = (hovered ? HoveredEdgeColour : SelectedEdgeColour)
		};
	}

	private ShapeVertex GetSelectedVertVert(int i, bool hovered)
	{
		return new ShapeVertex
		{
			Position = new Vector4(Source.GetVertexPosition(i), 1f),
			Colour = (hovered ? HoveredVertColour : SelectedVertColour)
		};
	}

	private Vector4 GetBaseVertexPosition(int i)
	{
		if (i < 0 || i >= BaseMesh.Vertices.Length)
		{
			return Vector4.Zero;
		}
		return BaseMesh.Vertices[i].Position;
	}

	public void AddTransformVert(int id)
	{
		if (id >= 0)
		{
			if (TransformVerts == null)
			{
				TransformVerts = new HashSet<int>();
			}
			TransformVerts.Add(id);
		}
	}

	public void ApplyTransform(in Matrix4x4 x, bool local = false)
	{
		if (TransformVerts == null || TransformVerts.Count == 0)
		{
			return;
		}
		Quaternion a = (local ? Quaternion.Identity : Quaternion.Inverse(EditorTransform.Orientation));
		foreach (int transformVert in TransformVerts)
		{
			Vector3 pos = Source.GetVertexPosition(transformVert);
			Vector3 v = (local ? pos : EditorTransform.TransformOut(in pos));
			Vector3 vector = x.MultiplyW(in v);
			Vector3 p = (local ? vector : a.Multiply(vector - EditorTransform.Position).SafeDivide(in EditorTransform.Scale, default(Vector3)));
			Source.SetVertexPosition(transformVert, p);
		}
		TransformVerts.Clear();
		SourceMeshUpdate();
	}

	public void CreateTransformSnapshot(MeshEditorUndoStateSet set)
	{
		if (TransformVerts == null || TransformVerts.Count == 0)
		{
			return;
		}
		MeshEditorTransformUndoState[] array = new MeshEditorTransformUndoState[TransformVerts.Count];
		int num = 0;
		foreach (int transformVert in TransformVerts)
		{
			Vector3 vertexPosition = Source.GetVertexPosition(transformVert);
			array[num] = new MeshEditorTransformUndoState
			{
				VertexID = transformVert,
				Position = vertexPosition
			};
			num++;
		}
		if (set.Transforms == null)
		{
			set.Transforms = new Dictionary<Mesh, MeshEditorTransformUndoState[]>();
		}
		if (set.Transforms.TryGetValue(Source, out var value))
		{
			List<MeshEditorTransformUndoState> list = new List<MeshEditorTransformUndoState>();
			list.AddRange(value);
			list.AddRange(array);
			array = list.ToArray();
		}
		set.Transforms[Source] = array;
		TransformVerts.Clear();
	}

	public void ApplyTransformSnapshot(MeshEditorUndoStateSet set)
	{
		TransformVerts?.Clear();
		if (set.Transforms == null)
		{
			return;
		}
		set.Transforms.TryGetValue(Source, out var value);
		if (value != null)
		{
			for (int i = 0; i < value.Length; i++)
			{
				MeshEditorTransformUndoState meshEditorTransformUndoState = value[i];
				Source.SetVertexPosition(meshEditorTransformUndoState.VertexID, meshEditorTransformUndoState.Position);
			}
			SourceMeshUpdate();
		}
	}

	public void AddDeleteFace(int id)
	{
		if (id >= 0)
		{
			if (DeleteFaces == null)
			{
				DeleteFaces = new HashSet<int>();
			}
			DeleteFaces.Add(id);
		}
	}

	public void AddDeletePoly(int id)
	{
		if (id >= 0)
		{
			if (DeletePolys == null)
			{
				DeletePolys = new HashSet<int>();
			}
			DeletePolys.Add(id);
		}
	}

	public void AddDeleteEdge(int id)
	{
		if (id >= 0)
		{
			AddDeleteFace(id / 3);
		}
	}

	public void AddDeleteVert(int id)
	{
		if (id >= 0)
		{
			if (DeleteVerts == null)
			{
				DeleteVerts = new HashSet<int>();
			}
			DeleteVerts.Add(id);
		}
	}

	public void ApplyDelete(MeshEditorUndoStateSet undoSet)
	{
		MeshGeometrySubset meshGeometrySubset = new MeshGeometrySubset();
		Source.DeleteGeometry(DeleteVerts, DeleteFaces, DeletePolys, meshGeometrySubset);
		if (undoSet != null)
		{
			if (undoSet.Deletions == null)
			{
				undoSet.Deletions = new Dictionary<Mesh, MeshGeometrySubset>();
				undoSet.Deletions[Source] = meshGeometrySubset;
			}
			else if (!undoSet.Deletions.ContainsKey(Source))
			{
				undoSet.Deletions[Source] = meshGeometrySubset;
			}
		}
		DeleteFaces?.Clear();
		DeletePolys?.Clear();
		DeleteVerts?.Clear();
		SourceMeshUpdate();
	}

	public void ApplyUnDelete(MeshEditorUndoStateSet undoSet)
	{
		if (undoSet != null && undoSet.Deletions != null)
		{
			undoSet.Deletions.TryGetValue(Source, out var value);
			if (value != null)
			{
				Source.InsertGeometry(value);
				SourceMeshUpdate();
			}
		}
	}

	public override string ToString()
	{
		return Source?.ToString() ?? base.ToString();
	}
}
