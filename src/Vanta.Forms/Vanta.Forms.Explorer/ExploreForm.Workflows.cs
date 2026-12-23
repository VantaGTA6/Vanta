using System.Linq;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

/// <summary>Tools menu entries for the weapon viewer, the texture tools and the interior viewer.</summary>
public partial class ExploreForm
{
	void AddWorkflowTools()
	{
		var weaponMenu = new ToolStripMenuItem("Weapons...") { Name = "WeaponViewerMenu" };
		weaponMenu.Click += (_, _) => OpenWeapons();
		ToolsMenu.DropDownItems.Add(weaponMenu);
		var textureMenu = new ToolStripMenuItem("Textures...") { Name = "TextureToolsMenu" };
		textureMenu.Click += (_, _) => OpenTextureTools();
		ToolsMenu.DropDownItems.Add(textureMenu);
		var interiorMenu = new ToolStripMenuItem("Interiors...") { Name = "InteriorViewerMenu" };
		interiorMenu.Click += (_, _) => OpenInteriors();
		ToolsMenu.DropDownItems.Add(interiorMenu);
	}

	/// <summary>Interior viewer on the selected map meta file (or empty, to type a location).</summary>
	void OpenInteriors()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IInteriorProvider);
		if (manager == null)
		{
			MessageBox.Show(this, "No loaded game can read interiors. Set the game folder first.", "Interiors", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		new InteriorViewerForm((IInteriorProvider)manager, manager, SelectedListFile()).Show(this);
	}

	/// <summary>The file selected in the Explorer list, if exactly one.</summary>
	GameArchiveFileInfo SelectedListFile()
	{
		if (MainListView.SelectedIndices.Count != 1 || CurrentFiles == null) return null;
		int i = MainListView.SelectedIndices[0];
		return i >= 0 && i < CurrentFiles.Count ? CurrentFiles[i].File : null;
	}

	/// <summary>Texture dictionaries and the GLB texture editor; opens on the selected texture archive, texture or model.</summary>
	void OpenTextureTools()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is ITextureLibrary);
		new TextureToolsForm(manager as ITextureLibrary, SelectedListFile()).Show(this);
	}

	/// <summary>Open the weapon panel for the first game file manager that can list weapons.</summary>
	void OpenWeapons()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IWeaponProvider);
		if (manager == null)
		{
			MessageBox.Show(this, "No loaded game can list weapons. Set the game folder first.", "Weapons", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		new WeaponViewerForm((IWeaponProvider)manager, manager).Show(this);
	}
}
