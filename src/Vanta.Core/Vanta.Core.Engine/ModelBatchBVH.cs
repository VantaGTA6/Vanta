using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class ModelBatchBVH
{
	public struct ModelBatchBVHNode
	{
		public int InstIndex;

		public int InstCount;

		public int ChildIndex1;

		public int ChildIndex2;

		public int Depth;

		public BoundingBox Box;
	}

	public struct ModelBatchBVHInst
	{
		public BoundingBox Box;

		public Matrix4x4 TransformInv;

		public uint Type;

		public Vector3 Params;
	}

	public ModelBatch Batch;

	public ModelBatchBVHInst[] Insts;

	public ModelBatchBVHNode[] Nodes;

	public int[] NodeInstInds;

	public ModelBatchBVH(ModelBatch batch)
	{
		Batch = batch;
		BoundingBox defaultBox = batch.GetDefaultBox();
		if (batch.Data == null)
		{
			return;
		}
		int instanceCount = batch.InstanceCount;
		if (instanceCount <= 0)
		{
			return;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		Insts = new ModelBatchBVHInst[instanceCount];
		for (int i = 0; i < instanceCount; i++)
		{
			ModelBatchInstance instance = batch.GetInstance(i);
			BoundingBox bounds = instance.GetBounds(defaultBox);
			Matrix4x4 m = instance.GetTransform();
			Insts[i].Box = bounds;
			Insts[i].TransformInv = Matrix4x4Ext.Invert(in m);
			Insts[i].Type = instance.ParamW & 0xFF;
			Insts[i].Params = new Vector3(instance.ParamX, instance.ParamY, instance.ParamZ);
			vector = Vector3.Min(vector, Insts[i].Box.Minimum);
			vector2 = Vector3.Max(vector2, Insts[i].Box.Maximum);
		}
		int depth = 8;
		int num = 10;
		List<ModelBatchBVHNode> list = new List<ModelBatchBVHNode>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		ModelBatchBVHNode item = new ModelBatchBVHNode
		{
			InstIndex = 0,
			InstCount = instanceCount,
			Depth = depth,
			Box = new BoundingBox(vector, vector2),
			ChildIndex1 = -1,
			ChildIndex2 = -1
		};
		list.Add(item);
		for (int j = 0; j < instanceCount; j++)
		{
			list2.Add(j);
		}
		for (int k = 0; k < list.Count; k++)
		{
			ModelBatchBVHNode value = list[k];
			if (value.InstCount <= num || value.Depth <= 0)
			{
				value.ChildIndex1 = -1;
				value.ChildIndex2 = -1;
				list[k] = value;
				continue;
			}
			list3.Clear();
			list4.Clear();
			Vector3 minimum = value.Box.Minimum;
			Vector3 maximum = value.Box.Maximum;
			Vector3 center = value.Box.Center;
			Vector3 size = value.Box.Size;
			BoundingBox box;
			BoundingBox box2;
			if (size.X >= size.Y && size.X >= size.Z)
			{
				box = new BoundingBox(minimum, new Vector3(center.X, maximum.Y, maximum.Z));
				box2 = new BoundingBox(new Vector3(center.X, minimum.Y, minimum.Z), maximum);
			}
			else if (size.Y >= size.Z)
			{
				box = new BoundingBox(minimum, new Vector3(maximum.X, center.Y, maximum.Z));
				box2 = new BoundingBox(new Vector3(minimum.X, center.Y, minimum.Z), maximum);
			}
			else
			{
				box = new BoundingBox(minimum, new Vector3(maximum.X, maximum.Y, center.Z));
				box2 = new BoundingBox(new Vector3(minimum.X, minimum.Y, center.Z), maximum);
			}
			int instIndex = value.InstIndex;
			for (int l = 0; l < value.InstCount; l++)
			{
				int num2 = list2[l + instIndex];
				ModelBatchBVHInst modelBatchBVHInst = Insts[num2];
				if (modelBatchBVHInst.Box.Contains(box) != ContainmentType.Disjoint)
				{
					list3.Add(num2);
				}
				if (modelBatchBVHInst.Box.Contains(box2) != ContainmentType.Disjoint)
				{
					list4.Add(num2);
				}
			}
			int depth2 = value.Depth - 1;
			if (list3.Count > 0)
			{
				ModelBatchBVHNode item2 = new ModelBatchBVHNode
				{
					Box = box,
					Depth = depth2,
					InstIndex = list2.Count,
					InstCount = list3.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex1 = list.Count;
				list2.AddRange(list3);
				list.Add(item2);
			}
			if (list4.Count > 0)
			{
				ModelBatchBVHNode item3 = new ModelBatchBVHNode
				{
					Box = box2,
					Depth = depth2,
					InstIndex = list2.Count,
					InstCount = list4.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex2 = list.Count;
				list2.AddRange(list4);
				list.Add(item3);
			}
			list[k] = value;
		}
		for (int n = 0; n < list.Count; n++)
		{
			ModelBatchBVHNode value2 = list[n];
			if (value2.ChildIndex1 >= 0 || value2.ChildIndex2 >= 0)
			{
				value2.InstCount = 0;
				value2.InstIndex = -1;
				list[n] = value2;
				continue;
			}
			int instIndex2 = value2.InstIndex;
			value2.InstIndex = list5.Count;
			list[n] = value2;
			for (int num3 = 0; num3 < value2.InstCount; num3++)
			{
				list5.Add(list2[instIndex2 + num3]);
			}
		}
		Nodes = list.ToArray();
		NodeInstInds = list5.ToArray();
	}

	public bool RayIntersect(SceneRayIntersection ri, int nodei = 0)
	{
		ModelBatchBVHNode modelBatchBVHNode = Nodes[nodei];
		if (!ri.Ray.Intersects(ref modelBatchBVHNode.Box))
		{
			return false;
		}
		Mesh[] array = Batch.Model?.Meshes;
		bool result = false;
		int instIndex = modelBatchBVHNode.InstIndex;
		int instCount = modelBatchBVHNode.InstCount;
		if (instCount > 0)
		{
			for (int i = 0; i < instCount; i++)
			{
				int num = NodeInstInds[instIndex + i];
				ModelBatchBVHInst modelBatchBVHInst = Insts[num];
				if (!ri.Ray.Intersects(ref modelBatchBVHInst.Box, out float distance) || !(distance < ri.CurrentHitDist) || !(distance <= ri.MaxHitDist))
				{
					continue;
				}
				Ray ray = ri.Ray;
				ri.Ray = new Ray
				{
					Position = modelBatchBVHInst.TransformInv.MultiplyW(in ri.Ray.Position),
					Direction = modelBatchBVHInst.TransformInv.MultiplyRot(in ri.Ray.Direction)
				};
				switch (modelBatchBVHInst.Type)
				{
				default:
					if (array == null)
					{
						break;
					}
					foreach (Mesh mesh in array)
					{
						if (mesh != null && mesh.Enabled && mesh.RayIntersect(ri))
						{
							ri.CurrentHitModel = Batch.Model;
							ri.CurrentHitModelInst = num;
							result = true;
						}
					}
					break;
				case 1u:
				{
					BoundingBox box = new BoundingBox(modelBatchBVHInst.Params * -0.5f, modelBatchBVHInst.Params * 0.5f);
					if (ri.Ray.Intersects(ref box, out float distance4) && distance4 < ri.CurrentHitDist && distance4 > ri.MinHitDist && distance4 <= ri.MaxHitDist)
					{
						ri.CurrentHitDist = distance4;
						ri.CurrentHitModel = Batch.Model;
						Model model3 = Batch.Model;
						object currentHitMesh3;
						if (model3 == null)
						{
							currentHitMesh3 = null;
						}
						else
						{
							Mesh[] meshes3 = model3.Meshes;
							currentHitMesh3 = ((meshes3 != null) ? meshes3[0] : null);
						}
						ri.CurrentHitMesh = (Mesh)currentHitMesh3;
						ri.CurrentHitModelInst = num;
						ri.CurrentHitRay = ri.Ray;
						ri.ResetMeshIDs();
						result = true;
					}
					break;
				}
				case 2u:
				{
					BoundingSphere sphere = new BoundingSphere(Vector3.Zero, modelBatchBVHInst.Params.X);
					if (ri.Ray.Intersects(ref sphere, out float distance5) && distance5 < ri.CurrentHitDist && distance5 > ri.MinHitDist && distance5 <= ri.MaxHitDist)
					{
						ri.CurrentHitDist = distance5;
						ri.CurrentHitModel = Batch.Model;
						Model model4 = Batch.Model;
						object currentHitMesh4;
						if (model4 == null)
						{
							currentHitMesh4 = null;
						}
						else
						{
							Mesh[] meshes4 = model4.Meshes;
							currentHitMesh4 = ((meshes4 != null) ? meshes4[0] : null);
						}
						ri.CurrentHitMesh = (Mesh)currentHitMesh4;
						ri.CurrentHitModelInst = num;
						ri.CurrentHitRay = ri.Ray;
						ri.ResetMeshIDs();
						result = true;
					}
					break;
				}
				case 3u:
				{
					BoundingCapsule capsule = new BoundingCapsule(modelBatchBVHInst.Params.X, modelBatchBVHInst.Params.Y);
					if (ri.Ray.Intersects(ref capsule, out var distance3) && distance3 < ri.CurrentHitDist && distance3 > ri.MinHitDist && distance3 <= ri.MaxHitDist)
					{
						ri.CurrentHitDist = distance3;
						ri.CurrentHitModel = Batch.Model;
						Model model2 = Batch.Model;
						object currentHitMesh2;
						if (model2 == null)
						{
							currentHitMesh2 = null;
						}
						else
						{
							Mesh[] meshes2 = model2.Meshes;
							currentHitMesh2 = ((meshes2 != null) ? meshes2[0] : null);
						}
						ri.CurrentHitMesh = (Mesh)currentHitMesh2;
						ri.CurrentHitModelInst = num;
						ri.CurrentHitRay = ri.Ray;
						ri.ResetMeshIDs();
						result = true;
					}
					break;
				}
				case 4u:
				{
					BoundingCylinder cylinder = new BoundingCylinder(modelBatchBVHInst.Params.X, modelBatchBVHInst.Params.Y);
					if (ri.Ray.Intersects(ref cylinder, out var distance2, out var _) && distance2 < ri.CurrentHitDist && distance2 > ri.MinHitDist && distance2 <= ri.MaxHitDist)
					{
						ri.CurrentHitDist = distance2;
						ri.CurrentHitModel = Batch.Model;
						Model model = Batch.Model;
						object currentHitMesh;
						if (model == null)
						{
							currentHitMesh = null;
						}
						else
						{
							Mesh[] meshes = model.Meshes;
							currentHitMesh = ((meshes != null) ? meshes[0] : null);
						}
						ri.CurrentHitMesh = (Mesh)currentHitMesh;
						ri.CurrentHitModelInst = num;
						ri.CurrentHitRay = ri.Ray;
						ri.ResetMeshIDs();
						result = true;
					}
					break;
				}
				}
				ri.Ray = ray;
			}
		}
		if (modelBatchBVHNode.ChildIndex1 >= 0 && RayIntersect(ri, modelBatchBVHNode.ChildIndex1))
		{
			result = true;
		}
		if (modelBatchBVHNode.ChildIndex2 >= 0 && RayIntersect(ri, modelBatchBVHNode.ChildIndex2))
		{
			result = true;
		}
		return result;
	}
}
