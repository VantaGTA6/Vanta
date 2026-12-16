using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class HierarchyUIPiecePage : HierarchyUIPage
{
	public Piece CurrentPiece;

	public Entity CurrentEntity;

	public int CurrentInstID = -1;

	public HierarchyUIPiecePage(HierarchyUI ui)
		: base(ui, "Piece", 200)
	{
		CreateTree();
		Tree.OnSelectedNodeChanged += Tree_OnSelectedNodeChanged;
		CreateRefreshButton().OnClick += RefreshButton_OnClick;
		NeedsUpdate = true;
	}

	public void LoadTree(EditorSelectionItem[] editorSel, ProjectItem[] projectSel)
	{
		Piece piece = null;
		Entity entity = null;
		int currentInstID = -1;
		if (editorSel != null && editorSel.Length != 0)
		{
			ref EditorSelectionItem reference = ref editorSel[^1];
			piece = reference.ActualPiece;
			entity = reference.ActualEntity;
			currentInstID = reference.InstanceID;
		}
		else if (projectSel != null && projectSel.Length != 0)
		{
			if (projectSel[^1]?.EditorObject is Piece piece2)
			{
				piece = piece2;
			}
			if (piece == null)
			{
				return;
			}
		}
		if (entity != CurrentEntity)
		{
			CurrentEntity = entity;
			CurrentInstID = currentInstID;
		}
		if (piece != CurrentPiece)
		{
			CurrentPiece = piece;
			Tree.ClearNodes();
			ObjectNodes.Clear();
			if (piece != null)
			{
				UITreeNode uITreeNode = Tree.AddNode(null, piece.Name ?? "(No name)");
				uITreeNode.Tag = piece;
				uITreeNode.SetExpanded(expanded: true);
				AddGoToButton(uITreeNode, piece);
				AddVisButton(uITreeNode, piece.Enabled);
				ObjectNodes[piece] = uITreeNode;
				PieceLod[] lods = piece.Lods;
				if (lods != null)
				{
					for (int i = 0; i < lods.Length; i++)
					{
						PieceLod pieceLod = lods[i];
						if (pieceLod == null)
						{
							continue;
						}
						UITreeNode uITreeNode2 = Tree.AddNode(uITreeNode, $"LOD {i}");
						uITreeNode2.Tag = pieceLod;
						if (i == 0)
						{
							uITreeNode2.SetExpanded(expanded: true);
						}
						ObjectNodes[pieceLod] = uITreeNode2;
						Model[] models = pieceLod.Models;
						if (models == null)
						{
							continue;
						}
						for (int j = 0; j < models.Length; j++)
						{
							Model model = models[j];
							if (model == null)
							{
								continue;
							}
							UITreeNode uITreeNode3 = Tree.AddNode(uITreeNode2, model.Name ?? $"Model {j}");
							uITreeNode3.Tag = model;
							uITreeNode3.SetExpanded(expanded: true);
							AddGoToButton(uITreeNode3, model);
							AddVisButton(uITreeNode3, model.Enabled);
							ObjectNodes[model] = uITreeNode3;
							Mesh[] meshes = model.Meshes;
							if (meshes == null)
							{
								continue;
							}
							for (int k = 0; k < meshes.Length; k++)
							{
								Mesh mesh = meshes[k];
								if (mesh != null)
								{
									UITreeNode uITreeNode4 = Tree.AddNode(uITreeNode3, mesh.Name ?? $"Mesh {k}");
									uITreeNode4.Tag = mesh;
									AddGoToButton(uITreeNode4, mesh);
									AddVisButton(uITreeNode4, mesh.Enabled);
									ObjectNodes[mesh] = uITreeNode4;
								}
							}
						}
					}
				}
				Skeleton skeleton = piece.Skeleton;
				if (skeleton != null)
				{
					UITreeNode uITreeNode5 = Tree.AddNode(uITreeNode, skeleton.Name ?? "Skeleton");
					uITreeNode5.Tag = skeleton;
					ObjectNodes[skeleton] = uITreeNode5;
					Bone[] bones = skeleton.Bones;
					if (bones != null)
					{
						for (int l = 0; l < bones.Length; l++)
						{
							Bone bone = bones[l];
							if (bone != null)
							{
								UITreeNode parentNode = uITreeNode5;
								if (bone.Parent != null && ObjectNodes.TryGetValue(bone.Parent, out var value))
								{
									parentNode = value;
								}
								UITreeNode uITreeNode6 = Tree.AddNode(parentNode, bone.Name ?? $"Bone {l}");
								uITreeNode6.Tag = bone;
								uITreeNode6.SetExpanded(expanded: true);
								AddGoToButton(uITreeNode6, bone);
								AddVisButton(uITreeNode6, bone.Enabled);
								ObjectNodes[bone] = uITreeNode6;
							}
						}
					}
				}
				Light[] lights = piece.Lights;
				if (lights != null)
				{
					UITreeNode uITreeNode7 = Tree.AddNode(uITreeNode, "Lights");
					uITreeNode7.Text.ForeColour.Alpha = 0.75f;
					uITreeNode7.ExpandOnClick = true;
					uITreeNode7.Tag = lights;
					for (int m = 0; m < lights.Length; m++)
					{
						Light light = lights[m];
						if (light != null)
						{
							UITreeNode uITreeNode8 = Tree.AddNode(uITreeNode7, light.Name ?? $"Light {m}");
							uITreeNode8.Tag = light;
							AddGoToButton(uITreeNode8, light);
							AddVisButton(uITreeNode8, light.Enabled);
							ObjectNodes[light] = uITreeNode8;
						}
					}
				}
				EditablePart[] parts = piece.Parts;
				if (parts != null)
				{
					UITreeNode uITreeNode9 = Tree.AddNode(uITreeNode, "Parts");
					uITreeNode9.Text.ForeColour.Alpha = 0.75f;
					uITreeNode9.ExpandOnClick = true;
					uITreeNode9.Tag = parts;
					for (int n = 0; n < parts.Length; n++)
					{
						AddPartNode(uITreeNode9, parts[n]);
					}
				}
				Collider collider = piece.Collider;
				if (collider != null)
				{
					AddColliderNode(uITreeNode, collider, expand: false);
				}
				Navmesh navmesh = piece.Navmesh;
				if (navmesh != null)
				{
					AddNavmeshNode(uITreeNode, navmesh, expand: false);
				}
				TexturePack texturePack = piece.TexturePack;
				if (texturePack != null)
				{
					AddTexturesNode(uITreeNode, texturePack, expand: false);
				}
			}
		}
		if (projectSel == null)
		{
			SyncSelection(editorSel, projectSel);
		}
	}

	public void SyncSelection(EditorSelectionItem[] editorSel, ProjectItem[] projectSel)
	{
		SelectNodes.Clear();
		if (editorSel != null)
		{
			for (int i = 0; i < editorSel.Length; i++)
			{
				EditorSelectionItem editorSelectionItem = editorSel[i];
				BaseObject baseObject = editorSelectionItem.Object;
				switch (editorSelectionItem.Type)
				{
				case EditorSelectionType.Light:
					baseObject = editorSelectionItem.Light?.PieceLight ?? editorSelectionItem.Light;
					break;
				case EditorSelectionType.Bone:
					baseObject = editorSelectionItem.Bone?.PieceBone ?? editorSelectionItem.Bone;
					break;
				case EditorSelectionType.Part:
					baseObject = editorSelectionItem.Part;
					break;
				case EditorSelectionType.MeshFace:
				case EditorSelectionType.MeshEdge:
				case EditorSelectionType.MeshVertex:
				case EditorSelectionType.Mesh:
					baseObject = editorSelectionItem.Mesh;
					if (editorSelectionItem.Mesh.Tag is BaseObject baseObject2)
					{
						baseObject = baseObject2;
					}
					break;
				case EditorSelectionType.Model:
					baseObject = editorSelectionItem.Model;
					break;
				case EditorSelectionType.Piece:
					baseObject = editorSelectionItem.Piece;
					break;
				}
				if (baseObject != null)
				{
					ObjectNodes.TryGetValue(baseObject, out var value);
					if (value != null)
					{
						SelectNodes.Add(value);
					}
				}
			}
		}
		if (SelectNodes.Count == 0)
		{
			bool flag = true;
			foreach (UITreeNode selectedNode in Tree.SelectedNodes)
			{
				if (selectedNode.Tag != null && selectedNode.Tag != CurrentPiece)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				SelectNodes.Clear();
				return;
			}
		}
		Tree.SelectNodes(SelectNodes, raiseevent: false);
		Tree.EnsureSelectionVisible();
		SelectNodes.Clear();
	}

	public void Refresh()
	{
		CurrentPiece = null;
		CurrentEntity = null;
		CurrentInstID = -1;
		LoadTree(Hierarchy.EditorSelectionItems, null);
	}

	private void AddPartNode(UITreeNode parent, EditablePart part, bool expand = true)
	{
		if (parent == null || part == null)
		{
			return;
		}
		string obj = part.Name ?? $"{part.PartShape} {part.Index}";
		if (!string.IsNullOrEmpty(part.PartTypeName))
		{
			obj = $"{part.PartTypeName} {part.Index} : {part.Name ?? part.PartShape.ToString()}";
		}
		UITreeNode uITreeNode = Tree.AddNode(parent, obj);
		uITreeNode.Tag = part;
		if (expand)
		{
			uITreeNode.SetExpanded(expanded: true);
		}
		AddGoToButton(uITreeNode, part);
		AddVisButton(uITreeNode, part.Enabled);
		ObjectNodes[part] = uITreeNode;
		EditablePart[] partChildren = part.PartChildren;
		if (partChildren == null)
		{
			return;
		}
		foreach (EditablePart editablePart in partChildren)
		{
			if (editablePart != null)
			{
				AddPartNode(uITreeNode, editablePart);
			}
		}
	}

	private void AddColliderNode(UITreeNode parent, Collider collider, bool expand = true)
	{
		if (parent == null || collider == null)
		{
			return;
		}
		UITreeNode uITreeNode = Tree.AddNode(parent, (collider.ColliderType != ColliderType.None) ? $"{collider.ColliderType} Collider" : "Collider");
		uITreeNode.Tag = collider;
		if (expand)
		{
			uITreeNode.SetExpanded(expanded: true);
		}
		AddGoToButton(uITreeNode, collider);
		AddVisButton(uITreeNode, collider.Enabled);
		ObjectNodes[collider] = uITreeNode;
		Collider[] compoundParts = collider.CompoundParts;
		if (compoundParts != null)
		{
			UITreeNode uITreeNode2 = Tree.AddNode(uITreeNode, "Compound");
			uITreeNode2.Text.ForeColour.Alpha = 0.75f;
			uITreeNode2.ExpandOnClick = true;
			uITreeNode2.Tag = compoundParts;
			foreach (Collider collider2 in compoundParts)
			{
				if (collider2 != null)
				{
					AddColliderNode(uITreeNode2, collider2);
				}
			}
		}
		EditablePart[] partChildren = collider.PartChildren;
		if (partChildren == null)
		{
			return;
		}
		foreach (EditablePart editablePart in partChildren)
		{
			if (editablePart != null)
			{
				if (editablePart is Collider collider3)
				{
					AddColliderNode(uITreeNode, collider3);
				}
				else
				{
					AddPartNode(uITreeNode, editablePart);
				}
			}
		}
	}

	private void AddNavmeshNode(UITreeNode parent, Navmesh navmesh, bool expand = true)
	{
		if (parent == null || navmesh == null)
		{
			return;
		}
		UITreeNode uITreeNode = Tree.AddNode(parent, navmesh.Name ?? "Navmesh");
		uITreeNode.Tag = navmesh;
		if (expand)
		{
			uITreeNode.SetExpanded(expanded: true);
		}
		AddVisButton(uITreeNode, navmesh.Enabled);
		ObjectNodes[navmesh] = uITreeNode;
		EditablePart[] partChildren = navmesh.PartChildren;
		if (partChildren == null)
		{
			return;
		}
		foreach (EditablePart editablePart in partChildren)
		{
			if (editablePart != null)
			{
				AddPartNode(uITreeNode, editablePart);
			}
		}
	}

	private void AddTexturesNode(UITreeNode parent, TexturePack texpack, bool expand = true)
	{
		if (parent != null && texpack != null)
		{
			UITreeNode uITreeNode = Tree.AddNode(parent, "Texture Pack");
			uITreeNode.Tag = texpack;
			if (expand)
			{
				uITreeNode.SetExpanded(expanded: true);
			}
			ObjectNodes[texpack] = uITreeNode;
		}
	}

	public override UIButton AddGoToButton(UITreeNode node, object tag)
	{
		UIButton uIButton = base.AddGoToButton(node, tag);
		uIButton.OnClick += GoToButton_OnClick;
		return uIButton;
	}

	public override UIButton AddVisButton(UITreeNode node, bool enabled)
	{
		UIButton uIButton = base.AddVisButton(node, enabled);
		uIButton.OnClick += VisButton_OnClick;
		return uIButton;
	}

	private void VisButton_OnClick(UIControl control, int button)
	{
		if (!(control?.Tag is BaseObject baseObject))
		{
			return;
		}
		baseObject.SetEnabled(!baseObject.Enabled);
		bool enabled = baseObject.Enabled;
		SetVisButtonEnabled(control as UIButton, enabled);
		EditorScene editor = Hierarchy.Editor;
		if (editor == null)
		{
			return;
		}
		Entity currentEntity = CurrentEntity;
		if (currentEntity == null)
		{
			return;
		}
		if (baseObject is Bone bone)
		{
			if (!(editor.GetHelperEntity(3888315107u, currentEntity).Piece is EditorHelperPiece editorHelperPiece))
			{
				return;
			}
			editorHelperPiece.GetBoneHelperMesh(bone, out var _, out var mesh);
			if (mesh == null)
			{
				return;
			}
			mesh.SetEnabled(enabled);
		}
		if (baseObject is EditablePart part)
		{
			UITreeNode node = control.Parent as UITreeNode;
			JenkHash partSelectionMode = GetPartSelectionMode(part, node, currentEntity);
			if ((uint)partSelectionMode == 0 || !(editor.GetHelperEntity(partSelectionMode, currentEntity).Piece is EditorHelperPiece editorHelperPiece2))
			{
				return;
			}
			editorHelperPiece2.GetPartHelperMesh(part, out var model2, out var _);
			if (model2 == null)
			{
				return;
			}
			model2.SetEnabled(enabled);
		}
		if (baseObject is Light light)
		{
			light.Params.Disabled = !enabled;
			Light light2 = currentEntity.FindPieceLightInstance(light);
			if (light2 != null)
			{
				light2.SetEnabled(enabled);
				light2.Params.Disabled = !enabled;
			}
		}
	}

	private void GoToButton_OnClick(UIControl control, int button)
	{
		if (!(control?.Parent is UITreeNode node))
		{
			return;
		}
		Player player = Hierarchy?.Player;
		if (player == null)
		{
			return;
		}
		Camera camera = player.Camera;
		if (camera != null)
		{
			Vector3 viewDirection = camera.ViewDirection;
			if (TryGetSelectionItem(node, out var item))
			{
				float num = 1f;
				BoundingBox boundingBox = item.GetBoundingBox();
				Vector3 center = boundingBox.Center;
				float num2 = boundingBox.Size.Length();
				Vector3 position = center - viewDirection * (num2 * num);
				player.TeleportTo(position);
			}
		}
	}

	private void RefreshButton_OnClick(UIControl control, int button)
	{
		Refresh();
	}

	private void Tree_OnSelectedNodeChanged(UIControl control)
	{
		EditorScene editor = Hierarchy.Editor;
		if (editor == null)
		{
			return;
		}
		List<EditorSelectionItem> list = new List<EditorSelectionItem>();
		foreach (UITreeNode selectedNode in Tree.SelectedNodes)
		{
			if (TryGetSelectionItem(selectedNode, out var item))
			{
				list.Add(item);
			}
		}
		if (list.Count > 0)
		{
			editor.Select(list);
			ShowSidebarIfNotVisible();
		}
	}

	public override void Update()
	{
		base.Update();
		UITreeNode hoveredNode = Tree.HoveredNode;
		if (hoveredNode != null && TryGetSelectionItem(hoveredNode, out var item))
		{
			Hierarchy.Editor?.RenderSelectionItem(in item);
		}
	}

	public bool TryGetSelectionItem(UITreeNode node, out EditorSelectionItem item)
	{
		item = default;
		object obj = node?.Tag;
		if (obj == null)
		{
			return false;
		}
		EditorScene editor = Hierarchy.Editor;
		if (editor == null)
		{
			return false;
		}
		Level currentLevel = editor.CurrentLevel;
		if (currentLevel == null)
		{
			return false;
		}
		Entity currentEntity = CurrentEntity;
		if (currentEntity == null)
		{
			return false;
		}
		int currentInstID = CurrentInstID;
		Piece currentPiece = CurrentPiece;
		Skeleton skeleton = currentEntity.Skeleton ?? CurrentPiece?.Skeleton;
		if (obj is Bone bone)
		{
			Bone bone2 = currentEntity.FindPieceBoneInstance(bone) ?? bone;
			EditorHelper helperEntity = editor.GetHelperEntity(3888315107u, currentEntity);
			item = new EditorSelectionItem(currentLevel, helperEntity, currentInstID, bone2, bone);
			return true;
		}
		if (obj is Light light)
		{
			Light light2 = currentEntity.FindPieceLightInstance(light) ?? light;
			Bone bone3 = ((!light2.Params.UseBone) ? null : skeleton?.GetBone(light2.Params.BoneIndex));
			item = new EditorSelectionItem(currentLevel, currentEntity, currentInstID, currentPiece, light2, bone3);
			return true;
		}
		if (obj is EditablePart editablePart)
		{
			JenkHash partSelectionMode = GetPartSelectionMode(editablePart, node, currentEntity);
			if ((uint)partSelectionMode == 0)
			{
				return false;
			}
			EditorHelper helperEntity2 = editor.GetHelperEntity(partSelectionMode, currentEntity);
			Bone bone4 = skeleton?.GetBone(editablePart.BoneIndex);
			item = new EditorSelectionItem(currentLevel, helperEntity2, currentInstID, editablePart, bone4);
			return true;
		}
		if (obj is Mesh mesh)
		{
			Model model = node.ParentNode?.Tag as Model;
			item = new EditorSelectionItem(currentLevel, currentEntity, currentInstID, currentPiece, model, mesh);
			return true;
		}
		if (obj is Model model2)
		{
			item = new EditorSelectionItem(currentLevel, currentEntity, currentInstID, currentPiece, model2);
			return true;
		}
		if (obj is Piece piece)
		{
			item = new EditorSelectionItem(currentLevel, currentEntity, currentInstID, piece);
			return true;
		}
		if (obj is PieceLod)
		{
			return false;
		}
		if (obj is BaseObject)
		{
			return false;
		}
		_ = obj is TexturePack;
		return false;
	}

	private JenkHash GetPartSelectionMode(EditablePart part, UITreeNode node, Entity ent)
	{
		JenkHash jenkHash = part?.SelectionMode ?? ((JenkHash)0u);
		if ((uint)jenkHash == 0)
		{
			UITreeNode uITreeNode = node?.ParentNode;
			while (uITreeNode != null && uITreeNode.Tag is EditablePart editablePart)
			{
				if ((uint)editablePart.SelectionMode != 0)
				{
					jenkHash = editablePart.SelectionMode;
					break;
				}
				uITreeNode = uITreeNode.ParentNode;
			}
		}
		if ((uint)jenkHash == 0)
		{
			jenkHash = ent?.HelperType ?? ((JenkHash)0u);
		}
		return jenkHash;
	}
}
