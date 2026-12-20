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
