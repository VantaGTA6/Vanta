using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorCreateTool : EditorRayTool
{
	public class CreateToolUI : UIFlowbox
	{
		public EditorCreateTool Tool;

		public EditorScene Editor;

		public UIFieldDropdown ContDropdown;

		public UIFieldDropdown TypeDropdown;

		public UIFieldTextEdit AssetTextbox;

		public UIField ButtonField;

		public UIButton CreateButton;

		public BaseObject Container;

		public float SpawnDistance;

		public CreateToolUI(EditorCreateTool tool)
		{
			Tool = tool;
			Editor = tool.Editor;
			FlowSpacing = new Vector2(8f);
			ContDropdown = new UIFieldDropdown("Create in", "", false, "");
			TypeDropdown = new UIFieldDropdown("Type", "", false, "");
			AssetTextbox = new UIFieldTextEdit("Asset", "");
			ButtonField = new UIFieldButtons();
			CreateButton = ButtonField.AddButton("Create", 2f, 100f);
			CreateButton.OnClick += CreateButton_OnClick;
			Add(ContDropdown);
			Add(TypeDropdown);
			Add(AssetTextbox);
			Add(ButtonField);
			DoFlowLayout();
			Editor.ProjectMan.OnSelectionUIChanged += ProjectMan_OnSelectionUIChanged;
			Editor.ProjectMan.OnProjectUnloaded += ProjectMan_OnProjectUnloaded;
			Editor.ProjectMan.OnItemRemoved += ProjectMan_OnItemRemoved;
			Editor.Notify += Editor_Notify;
		}

		private void Editor_Notify(EditorNotifyType type, object arg)
		{
			switch (type)
			{
			case EditorNotifyType.LevelChanged:
				SetCurrentLevel(Editor.CurrentLevel);
				break;
			case EditorNotifyType.SelectionChanged:
				SetCurrentSelection(Editor.CurrentSelection);
				break;
			case EditorNotifyType.GameChanged:
				SetCurrentSelection(null);
				SetAsset(null);
				break;
			}
		}

		public void SetContainer(BaseObject container)
		{
			if (container is StreamingLevelBase)
			{
				container = null;
			}
			Container = container;
			ContDropdown.Dropdown.ClearItems();
			TypeDropdown.Dropdown.ClearItems();
			CreateButton.Visible = container != null;
			if (container == null)
			{
				ContDropdown.SetValue("");
				return;
			}
			ContDropdown.Dropdown.AddItems(container.Name);
			ContDropdown.SetValue(container.Name);
			BaseCreateType[] createTypes = container.GetCreateTypes();
			if (createTypes == null)
			{
				return;
			}
			string selectionMode = Editor.SelectionMode;
			List<string> list = new List<string>();
			BaseCreateType[] array = createTypes;
			for (int i = 0; i < array.Length; i++)
			{
				BaseCreateType baseCreateType = array[i];
				if (!(baseCreateType.Mode != selectionMode))
				{
					list.Add(baseCreateType.Name);
				}
			}
			if (list.Count > 0)
			{
				UIDropdown dropdown = TypeDropdown.Dropdown;
				object[] arr = list.ToArray();
				dropdown.AddItems(arr);
				TypeDropdown.SetValue(list[0]);
			}
		}

		public void SetAsset(Asset asset, string name = null)
		{
			SpawnDistance = (asset?.Piece?.BoundingSphere.Radius ?? 1.75f) * 2.5f;
			name = name ?? asset?.Name;
			if (name != null)
			{
				AssetTextbox.SetValue(name, raiseEvent: false);
			}
		}

		public void SetCurrentLevel(Level level)
		{
			SetAsset(null);
			SetContainer(Editor.CurrentLevel);
		}

		public void SetCurrentSelection(EditorSelection selection)
		{
			EditorSelectionItem[] array = selection?.Items;
			if (array == null)
			{
				SetContainer(null);
				SetAsset(null);
				return;
			}
			EditorSelectionItem[] array2 = array;
			foreach (EditorSelectionItem editorSelectionItem in array2)
			{
				BaseObject baseObject = editorSelectionItem.Object;
				if (baseObject != null)
				{
					BaseObject container = baseObject.GetContainer();
					if (container != null)
					{
						SetContainer(container);
						SetAsset(null, (baseObject as Entity)?.GetAssetName());
						break;
					}
				}
			}
		}

		private void ProjectMan_OnSelectionUIChanged(ProjectItem[] selection)
		{
			if (selection == null || selection.Length == 0)
			{
				return;
			}
			ProjectItem projectItem = selection[0];
			if (projectItem == null)
			{
				return;
			}
			BaseObject cont = projectItem.EditorObject;
			if (cont != null && cont.GetCreateTypes() != null)
			{
				Canvas?.Invoke(() =>
				{
					SetContainer(cont);
				});
			}
		}

		private void ProjectMan_OnProjectUnloaded(Project project)
		{
			Canvas?.Invoke(() =>
			{
				SetContainer(null);
			});
		}

		private void ProjectMan_OnItemRemoved(ProjectItem item)
		{
			if (item.EditorObject == Container)
			{
				Canvas?.Invoke(() =>
				{
					SetContainer(null);
				});
			}
		}

		private void CreateButton_OnClick(UIControl control, int button)
		{
			_ = ContDropdown.DropdownVal;
			string typestr = TypeDropdown.DropdownVal;
			string text = AssetTextbox.Text;
			if (Container != null)
			{
				BaseCreateType type = Container.GetCreateTypes().FirstOrDefault((BaseCreateType t) => t.Name == typestr);
				if (!(type.Name != typestr))
				{
					BaseCreateArgs args = new BaseCreateArgs
					{
						Type = type,
						AssetName = text,
						Transform = GetSpawnTransform()
					};
					Editor.CreateObject(Container, in args);
				}
			}
		}

		private Transform GetSpawnTransform()
		{
			Player currentPlayer = Editor.CurrentPlayer;
			if (currentPlayer == null)
			{
				return Vanta.Core.Numerics.Transform.Identity;
			}
			Vector3 position = currentPlayer.Position;
			Vector3 viewDirection = currentPlayer.Camera.ViewDirection;
			Transform result = new Transform();
			result.Position = position + viewDirection * SpawnDistance;
			result.Orientation = Quaternion.Identity;
			result.Scale = Vector3.One;
			return result;
		}
	}

	public CreateToolUI UI;

	public EditorCreateTool(EditorScene editor)
		: base(editor, "Create", "Create", "Create objects")
	{
		OptionsUI = (UI = new CreateToolUI(this));
		ForceOptionsUI = true;
		IconTexture = Player.GetHotbarIcon("HotbarCreate");
	}
}
