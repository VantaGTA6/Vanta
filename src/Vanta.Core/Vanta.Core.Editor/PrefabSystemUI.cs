using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Menus;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class PrefabSystemUI : UIControl
{
	public enum PrefabSystemUIMode
	{
		SelectGame,
		SelectType,
		SelectName
	}

	public Game Game;

	public PrefabSystem PrefabSystem;

	public PrefabManager PrefabManager;

	public Prefab Prefab;

	public Entity PrefabInstance;

	public object InstanceSyncRoot = new object();

	public PrefabSystemUIMode Mode;

	public string SelectedType;

	public string SelectedName;

	public object SelectedSlotOption;

	public UIText StatusLabel;

	public SideMenuButtons TypeMenu;

	public UIControl ItemPanel;

	public SideMenuDropdown NameDropdown;

	public UICheckbox LockCheckbox;

	public UIButton SpawnButton;

	public UIScrollbox ItemScrollbox;

	public List<SideMenuDropdown> SlotDropdowns = new List<SideMenuDropdown>();

	public PrefabSystemUI(PrefabSystem system)
	{
		PrefabSystem = system;
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		StatusLabel = new UIText("[No game selected]");
		StatusLabel.SetDesignPosition(10f, 10f);
		StatusLabel.SetDesignSize(400f, 20f);
		StatusLabel.TextOverflow = true;
		StatusLabel.TextShadow = true;
		Add(StatusLabel);
		TypeMenu = new SideMenuButtons();
		TypeMenu.SetDesignPosition(10f, 40f);
		TypeMenu.SetDesignSize(220f, 500f);
		TypeMenu.Anchor = UIAnchor.Left | UIAnchor.Top;
		TypeMenu.OnSideMenuClick += TypeMenu_OnSideMenuClick;
		Add(TypeMenu);
		ItemPanel = new UIControl();
		ItemPanel.SetDesignPosition(10f, 78f);
		ItemPanel.SetDesignSize(220f, 1000f);
		ItemPanel.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		ItemPanel.Visible = false;
		Add(ItemPanel);
		NameDropdown = new SideMenuDropdown(0f);
		NameDropdown.Anchor = UIAnchor.Left | UIAnchor.Top;
		NameDropdown.SetDesignPosition(0f, 0f);
		NameDropdown.OnSelectedItemChanged += NameDropdown_OnSelectedItemChanged;
		ItemPanel.Add(NameDropdown);
		LockCheckbox = new UICheckbox("Lock to camera");
		LockCheckbox.SetDesignPosition(0f, 42f);
		LockCheckbox.Checked = true;
		LockCheckbox.OnClick += LockCheckbox_OnClick;
		ItemPanel.Add(LockCheckbox);
		SpawnButton = new UIButton("Spawn");
		SpawnButton.SetDesignPosition(120f, 39f);
		SpawnButton.Visible = false;
		SpawnButton.OnClick += SpawnButton_OnClick;
		ItemPanel.Add(SpawnButton);
		ItemScrollbox = new UIScrollbox();
		ItemScrollbox.SetDesignPosition(0f, 76f);
		ItemScrollbox.SetDesignSize(210f, 910f);
		ItemScrollbox.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		ItemScrollbox.CanFocus = false;
		ItemPanel.Add(ItemScrollbox);
		ItemScrollbox.ResizeForChildren(forceContentResize: true, dontAnimate: true);
	}

	private void ResetMenu()
	{
		TypeMenu.ShowMenu(null, submenu: false);
		ItemPanel.Visible = false;
		NameDropdown.ClearItems();
		StatusLabel.SetText(Game?.Name ?? "[No game selected]");
	}

	private void Invoke(Action a)
	{
		PrefabSystem.Editor.EditorUI.Canvas.Invoke(a);
	}

	public void SetGame(Game game)
	{
		if (Game == game)
		{
			return;
		}
		Game = game;
		if (Game == null)
		{
			PrefabManager = null;
			Prefab = null;
			PrefabInstance = null;
			SelectedSlotOption = null;
			ResetMenu();
			return;
		}
		StatusLabel.SetText("Loading " + Game.Name + " prefabs...");
		Task.Run(() =>
		{
			PrefabManager pfm = Game.GetPrefabManager();
			string[] ptl = pfm?.GetTypeList();
			Invoke(() =>
			{
				PrefabManager = pfm;
				Mode = PrefabSystemUIMode.SelectType;
				SideMenuButtons typeMenu = TypeMenu;
				object[] options = ptl;
				typeMenu.ShowMenu(options, submenu: false);
				StatusLabel.SetText(Game.Name);
				ItemPanel.Visible = false;
			});
		});
	}

	public void ShowTypeSelect()
	{
		Task.Run(() =>
		{
			string[] ptl = PrefabManager?.GetTypeList();
			Invoke(() =>
			{
				Mode = PrefabSystemUIMode.SelectType;
				SideMenuButtons typeMenu = TypeMenu;
				object[] options = ptl;
				typeMenu.ShowMenu(options, submenu: false);
				ItemPanel.Visible = false;
			});
		});
	}

	public void SelectType(string type)
	{
		if (string.IsNullOrEmpty(type) || type == "[Select type]" || PrefabManager == null || Game == null)
		{
			ResetMenu();
			return;
		}
		StatusLabel.SetText($"Loading {Game.Name} {type} list...");
		Mode = PrefabSystemUIMode.SelectName;
		SideMenuButtons typeMenu = TypeMenu;
		object[] options = new string[1] { type };
		typeMenu.ShowMenu(options, submenu: false);
		SelectedType = type;
		Task.Run(() =>
		{
			string[] pfl = PrefabManager.GetPrefabList(type);
			Invoke(() =>
			{
				List<string> list = ((pfl != null) ? new List<string>(pfl) : new List<string>());
				list.Sort();
				NameDropdown.SelectItem(null);
				NameDropdown.ClearItems();
				NameDropdown.AddItem("[Select...]", select: true);
				SideMenuDropdown nameDropdown = NameDropdown;
				object[] items = list.ToArray();
				nameDropdown.AddItems(items);
				ItemPanel.Visible = true;
				StatusLabel.SetText(Game.Name);
			});
		});
	}

	public void SelectName(string name)
	{
		if (string.IsNullOrEmpty(name) || name == "[Select...]" || PrefabManager == null || Game == null)
		{
			LoadPrefabInstance(null, null);
			return;
		}
		StatusLabel.SetText($"Loading {Game.Name} {name}...");
		SelectedName = name;
		Task.Run(() =>
		{
			Prefab p = PrefabManager.GetPrefab(SelectedType, name);
			Entity e = p?.CreateInstance(preview: false, null);
			Invoke(() =>
			{
				if (!(name != SelectedName))
				{
					LoadPrefabInstance(p, e);
				}
			});
		});
	}

	public void SelectSlotOption(PrefabSlot slot, object option)
	{
		if (slot == null)
		{
			return;
		}
		PrefabInstance i = PrefabInstance as PrefabInstance;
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
			Invoke(() =>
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

	private void LoadPrefabInstance(Prefab p, Entity e)
	{
		Prefab = p;
		PrefabInstance = e;
		PrefabSystem.SetPrefabInstance(e);
		StatusLabel.SetText(Game?.Name ?? "[No game selected]");
		if (SlotDropdowns.Count > 0)
		{
			ItemScrollbox.RemoveContent(SlotDropdowns);
		}
		SlotDropdowns.Clear();
		PrefabInstance prefabInstance = e as PrefabInstance;
		PrefabSlot[] array = p?.Slots;
		if (array != null)
		{
			PrefabSlot[] array2 = array;
			foreach (PrefabSlot prefabSlot in array2)
			{
				prefabInstance.GetSlotOptions(prefabSlot, out var options, out var defaultOption);
				bool num = options != null && options.Length != 0;
				SideMenuDropdown sideMenuDropdown = new SideMenuDropdown(0f);
				sideMenuDropdown.Tag = prefabSlot;
				sideMenuDropdown.FieldNameText = (prefabSlot.ShowFieldName ? prefabSlot.Name : null);
				sideMenuDropdown.OnSelectedItemChanged += SlotDropdown_OnSelectedItemChanged;
				if (num)
				{
					sideMenuDropdown.AddItems(options);
					sideMenuDropdown.SelectItem(defaultOption, raiseEvent: false);
				}
				SlotDropdowns.Add(sideMenuDropdown);
			}
		}
		SpawnButton.Visible = p?.CanSpawn ?? false;
		if (SlotDropdowns.Count > 0)
		{
			ItemScrollbox.AddContent(SlotDropdowns);
		}
		LayoutSlotDropdowns();
	}

	private void RefreshSlotDropdown(PrefabSlot slot)
	{
		if (!(PrefabInstance is PrefabInstance prefabInstance))
		{
			return;
		}
		SideMenuDropdown sideMenuDropdown = null;
		foreach (SideMenuDropdown slotDropdown in SlotDropdowns)
		{
			if (slotDropdown.Tag == slot)
			{
				sideMenuDropdown = slotDropdown;
				break;
			}
		}
		if (sideMenuDropdown == null)
		{
			return;
		}
		sideMenuDropdown.ClearItems(raiseEvent: false);
		prefabInstance.GetSlotOptions(slot, out var options, out var defaultOption);
		if (options != null && options.Length != 0)
		{
			sideMenuDropdown.AddItems(options);
			sideMenuDropdown.SelectItem(defaultOption, raiseEvent: false);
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
		float num = 0f;
		foreach (SideMenuDropdown slotDropdown in SlotDropdowns)
		{
			if (slotDropdown.Items.Count == 0)
			{
				slotDropdown.Visible = false;
				continue;
			}
			slotDropdown.SetDesignPosition(0f, num);
			slotDropdown.Visible = true;
			num += slotDropdown.DesignSize.Y + 2f;
		}
		ItemScrollbox.ResizeForChildren(forceContentResize: true);
	}

	private void TypeMenu_OnSideMenuClick(UIControl control, object option)
	{
		string type = option as string;
		switch (Mode)
		{
		case PrefabSystemUIMode.SelectType:
			SelectType(type);
			break;
		case PrefabSystemUIMode.SelectName:
			ShowTypeSelect();
			break;
		}
	}

	private void NameDropdown_OnSelectedItemChanged(UIControl control)
	{
		string name = NameDropdown.SelectedItem as string;
		SelectName(name);
	}

	private void SlotDropdown_OnSelectedItemChanged(UIControl control)
	{
		SideMenuDropdown sideMenuDropdown = control as SideMenuDropdown;
		if (sideMenuDropdown?.Tag is PrefabSlot slot)
		{
			object selectedItem = sideMenuDropdown.SelectedItem;
			SelectSlotOption(slot, selectedItem);
		}
	}

	private void LockCheckbox_OnClick(UIControl control, int button)
	{
		if (PrefabSystem != null)
		{
			PrefabSystem.LockInstanceToCamera = LockCheckbox.Checked;
		}
	}

	private void SpawnButton_OnClick(UIControl control, int button)
	{
		if (PrefabSystem != null)
		{
			PrefabSystem.SpawnNewInstance();
		}
	}
}
