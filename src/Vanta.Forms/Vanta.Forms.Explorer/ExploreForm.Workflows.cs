using Vanta.Forms.Themes;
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
		var videoMenu = new ToolStripMenuItem("Videos...") { Name = "VideoMenu" };
		videoMenu.Click += (_, _) => OpenVideos();
		ToolsMenu.DropDownItems.Add(videoMenu);
		var groundMenu = new ToolStripMenuItem("Collision and navigation...") { Name = "GroundViewerMenu" };
		groundMenu.Click += (_, _) => OpenGround();
		ToolsMenu.DropDownItems.Add(groundMenu);
	}

	/// <summary>Interior viewer on the selected map meta file (or empty, to type a location).</summary>
	void OpenInteriors()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IInteriorProvider);
		if (manager == null)
		{
			MessageBox.Show(this, Lang.T("No loaded game can read interiors. Set the game folder first."), Lang.T("Interiors"), MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		ShowTool(new InteriorViewerForm((IInteriorProvider)manager, manager, SelectedListFile()));
	}

	void OpenVideos()
	{
		if (FileManagers?.FirstOrDefault(m => m is IVideoProvider) is not IVideoProvider provider)
		{
			MessageBox.Show(this, Lang.T("No loaded game can list videos. Set the game folder first."), Lang.T("Videos"), MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		ShowTool(new VideoForm(provider));
	}

	void OpenGround()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IGroundProvider);
		if (manager == null)
		{
			MessageBox.Show(this, Lang.T("No loaded game can read collision. Set the game folder first."), Lang.T("Collision and navigation"), MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		ShowTool(new GroundViewerForm((IGroundProvider)manager, manager));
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
		ShowTool(new TextureToolsForm(manager as ITextureLibrary, SelectedListFile()));
	}

	/// <summary>Open the weapon panel for the first game file manager that can list weapons.</summary>
	void OpenWeapons()
	{
		var manager = FileManagers?.FirstOrDefault(m => m is IWeaponProvider);
		if (manager == null)
		{
			MessageBox.Show(this, Lang.T("No loaded game can list weapons. Set the game folder first."), Lang.T("Weapons"), MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}
		ShowTool(new WeaponViewerForm((IWeaponProvider)manager, manager));
	}
}
