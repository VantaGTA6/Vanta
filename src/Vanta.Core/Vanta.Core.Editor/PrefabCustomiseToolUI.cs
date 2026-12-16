using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class PrefabCustomiseToolUI : UIFlowbox
{
	public EditorScene Editor;

	public BuildPrefabPlacerTool Placer;

	public Entity Instance;

	public Prefab Prefab;

	public UIText InfoName;

	public UICheckbox LockPosCheckbox;

	public List<UIChoicebox> SlotDropdowns = new List<UIChoicebox>();

	private object SelectedSlotOption;

	private object InstanceSyncRoot = new object();

	public PrefabCustomiseToolUI(EditorScene editor, BuildPrefabPlacerTool placer = null, float designWidth = 300f)
	{
		Editor = editor;
		Placer = placer;
		SetDesignSize(designWidth, 100f);
		FlowSpacing = new Vector2(8f);
		if (placer != null)
		{
			LockPosCheckbox = new UICheckbox("Lock Position");
			LockPosCheckbox.SetDesignPosition(designWidth - LockPosCheckbox.Size.X, 0f);
			LockPosCheckbox.Anchor = UIAnchor.Right | UIAnchor.Top;
			LockPosCheckbox.Checked = placer.LockPreviewInPlace;
			LockPosCheckbox.OnClick += LockPosCheckbox_OnClick;
		}
		InfoName = new UIText();
		InfoName.SetDesignSize(designWidth - (LockPosCheckbox?.Size.X ?? 0f), 20f);
		InfoName.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		InfoName.TextAutoEllipsis = true;
		InfoName.TextShadow = true;
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(designWidth, 20f);
		uIControl.Add(InfoName);
		if (LockPosCheckbox != null)
		{
			uIControl.Add(LockPosCheckbox);
		}
		AddFlow(uIControl);
	}

	public void SetPrefabInstance(Entity entity)
	{
		if (Instance == entity)
		{
			return;
		}
		PrefabInstance prefabInstance = entity as PrefabInstance;
		Instance = entity;
		Prefab = prefabInstance?.GetPrefab();
		if (SlotDropdowns.Count > 0)
		{
			Remove(SlotDropdowns);
		}
		SlotDropdowns.Clear();
		SelectedSlotOption = null;
		if (Prefab == null)
		{
			InfoName.SetText("No prefab selected");
			LayoutSlotDropdowns();
			return;
		}
		InfoName.SetText(Prefab.Name);
		PrefabSlot[] array = Prefab?.Slots;
		if (array != null)
		{
			PrefabSlot[] array2 = array;
			foreach (PrefabSlot prefabSlot in array2)
			{
				prefabInstance.GetSlotOptions(prefabSlot, out var options, out var defaultOption);
				bool num = options != null && options.Length != 0;
				UIChoicebox uIChoicebox = new UIChoicebox();
				uIChoicebox.SetAllowScrollChange(allow: true);
				uIChoicebox.Tag = prefabSlot;
				uIChoicebox.FieldNameText = (prefabSlot.ShowFieldName ? prefabSlot.Name : null);
				uIChoicebox.OnSelectedItemChanged += SlotDropdown_OnSelectedItemChanged;
				if (num)
				{
					uIChoicebox.AddItems(options);
					uIChoicebox.SelectItem(defaultOption, raiseEvent: false);
				}
				SlotDropdowns.Add(uIChoicebox);
			}
		}
		if (SlotDropdowns.Count > 0)
		{
			Add(SlotDropdowns);
		}
		LayoutSlotDropdowns();
	}

	public void SelectSlotOption(PrefabSlot slot, object option)
	{
		if (slot == null)
		{
			return;
		}
		PrefabInstance i = Instance as PrefabInstance;
		if (i == null)
		{
			return;
		}
		SelectedSlotOption = option;
		Task.Run(() =>
		{
			lock (InstanceSyncRoot)
			{
				i.SetSlotOption(slot, option);
			}
			Editor.EditorUI.Canvas.Invoke(() =>
			{
				if (option == SelectedSlotOption)
				{
					PrefabSlot[] array = Prefab?.Slots;
					foreach (PrefabSlot prefabSlot in array)
					{
						if (prefabSlot.DependentOnSlot == slot)
						{
							RefreshSlotDropdown(prefabSlot);
						}
					}
				}
			});
		});
	}

	private void RefreshSlotDropdown(PrefabSlot slot)
	{
		if (!(Instance is PrefabInstance prefabInstance))
		{
			return;
		}
		UIChoicebox uIChoicebox = null;
		foreach (UIChoicebox slotDropdown in SlotDropdowns)
		{
			if (slotDropdown.Tag == slot)
			{
				uIChoicebox = slotDropdown;
				break;
			}
		}
		if (uIChoicebox == null)
		{
			return;
		}
		uIChoicebox.ClearItems(raiseEvent: false);
		prefabInstance.GetSlotOptions(slot, out var options, out var defaultOption);
		if (options != null && options.Length != 0)
		{
			uIChoicebox.AddItems(options);
			uIChoicebox.SelectItem(defaultOption, raiseEvent: false);
		}
		LayoutSlotDropdowns();
		PrefabSlot[] array = Prefab?.Slots;
		foreach (PrefabSlot prefabSlot in array)
		{
			if (prefabSlot.DependentOnSlot == slot)
			{
				RefreshSlotDropdown(prefabSlot);
			}
		}
	}

	private void LayoutSlotDropdowns()
	{
		foreach (UIChoicebox slotDropdown in SlotDropdowns)
		{
			slotDropdown.Visible = slotDropdown.Items.Count > 0;
		}
		DoFlowLayout();
	}

	private void SlotDropdown_OnSelectedItemChanged(UIControl control)
	{
		UIChoicebox uIChoicebox = control as UIChoicebox;
		if (uIChoicebox?.Tag is PrefabSlot slot)
		{
			object selectedItem = uIChoicebox.SelectedItem;
			SelectSlotOption(slot, selectedItem);
		}
	}

	private void LockPosCheckbox_OnClick(UIControl control, int button)
	{
		if (Placer != null)
		{
			Placer.LockPreviewInPlace = LockPosCheckbox.Checked;
		}
	}
}
