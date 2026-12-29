using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

/// <summary>Side bar of sections. Each one runs its Tools menu entry and shows the viewer inside this window.</summary>
public partial class ExploreForm
{
	public static Setting SideBarLabelsSetting = Settings.Register("Explorer.SideBarLabels", SettingType.Bool, true);

	private sealed record Section(string Name, string Glyph, string Menu, string Hint);

	private static readonly Section FilesSection = new("Files", "\uE8B7", null, "Archives and files");

	private static readonly Section[][] SectionGroups =
	{
		new[] { FilesSection },
		new Section[]
		{
			new("Peds", "\uE77B", "NativePedViewerMenu", "Characters, clothes and hair"),
			new("Vehicles", "\uE804", "VehicleViewerMenu", "Vehicles and their parts"),
			new("Weapons", "\uE81D", "WeaponViewerMenu", "Weapons and attachments"),
			new("Interiors", "\uE80F", "InteriorViewerMenu", "Rooms, portals and entity sets"),
			new("Collision", "\uE81E", "GroundViewerMenu", "Collision and navigation of the map"),
		},
		new Section[]
		{
			new("Animations", "\uE805", "AnimationViewerMenu", "Clip dictionaries on a model"),
			new("Cutscenes", "\uE8B2", "CutsceneViewerMenu", "Cutscenes"),
			new("Particles", "\uE706", "ParticleViewerMenu", "Particle effects: play, inspect and export"),
			new("Audio", "\uE8D6", "ToolsAudioExplorerMenu", "Audio banks"),
			new("Videos", "\uE714", "VideoMenu", "The game's videos: list and save"),
		},
		new Section[]
		{
			new("Textures", "\uEB9F", "TextureToolsMenu", "Texture dictionaries and GLB textures"),
			new("Text", "\uE8D2", "ToolsTextTablesMenu", "Text tables"),
			new("Scripts", "\uE756", "ToolsScriptsMenu", "Compiled scripts"),
			new("Metadata", "\uE943", "ToolsMetadataViewerMenu", "Metadata as a tree"),
		},
	};

	private readonly ToolStrip sideBar = new ToolStrip
	{
		Name = "SideBar", Dock = DockStyle.Left, GripStyle = ToolStripGripStyle.Hidden, LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow,
		Padding = new Padding(4, 4, 4, 4), ImageScalingSize = new Size(18, 18), AccessibleName = "Sections",
	};

	private readonly Panel sectionPanel = new Panel { Name = "SectionPanel", Dock = DockStyle.Fill, Visible = false };

	private readonly Panel sectionContent = new Panel { Dock = DockStyle.Fill };

	private readonly ToolStrip sectionStrip = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden };

	private readonly ToolStripLabel sectionTitle = new ToolStripLabel();

	private readonly Dictionary<Section, Form> sectionForms = new();

	private Section currentSection = FilesSection;

	private Section openingSection;

	/// <summary>Chosen while the game files are still being listed: it opens when they are, because a viewer looks things up in that list.</summary>
	private Section waitingSection;

	private volatile bool gameFilesListed;

	private readonly Label waitingLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "Reading the game files...", Visible = false };

	private void InitSections()
	{
		var labels = new ToolStripButton("Sections") { Name = "SideBarLabels", ToolTipText = "Show or hide the names", Tag = "\uE700" };
		labels.Click += (_, _) => { SideBarLabelsSetting.Set(!SideBarLabelsSetting.GetBool()); LayoutSideBar(); };
		sideBar.Items.Add(labels);
		foreach (var group in SectionGroups)
		{
			sideBar.Items.Add(new ToolStripSeparator());
			foreach (Section section in group)
			{
				var button = new ToolStripButton(section.Name) { Name = "Section" + section.Name, Tag = section, ToolTipText = section.Hint };
				button.Click += (_, _) => SelectSection(section);
				sideBar.Items.Add(button);
			}
		}

		var back = new ToolStripButton("Back to files") { Name = "SectionBack" };
		back.Click += (_, _) => SelectSection(FilesSection);
		var reload = new ToolStripButton("Reload with selection") { Name = "SectionReload", ToolTipText = "Open the section again with the file selected in the list" };
		reload.Click += (_, _) => { Section section = currentSection; CloseSection(section); SelectSection(section); };
		var window = new ToolStripButton("Open in own window") { Name = "SectionPopOut" };
		window.Click += (_, _) => PopOutSection();
		var close = new ToolStripButton("Close") { Name = "SectionClose", Alignment = ToolStripItemAlignment.Right };
		close.Click += (_, _) => CloseSection(currentSection);
		sectionTitle.Font = new Font(Font, FontStyle.Bold);
		sectionStrip.Items.AddRange(new ToolStripItem[] { sectionTitle, new ToolStripSeparator(), back, reload, window, close });
		sectionContent.Controls.Add(waitingLabel);
		sectionPanel.Controls.Add(sectionContent);
		sectionPanel.Controls.Add(sectionStrip);

		// Docking runs from the last control to the first: the bar goes right after the tool bars.
		Controls.Add(sideBar);
		Controls.SetChildIndex(sideBar, Controls.IndexOf(MainSplitContainer) + 1);
		Controls.Add(sectionPanel);
		Controls.SetChildIndex(sectionPanel, Controls.IndexOf(MainSplitContainer));
		Theme.Changed += SideBarThemeChanged;
		FormClosed += (_, _) => Theme.Changed -= SideBarThemeChanged;
		FormClosing += (_, e) => { if (!e.Cancel) foreach (Form form in sectionForms.Values.ToArray()) form.Close(); };
		LayoutSideBar();
	}

	private void SideBarThemeChanged(object sender, EventArgs e) => LayoutSideBar();

	private void LayoutSideBar()
	{
		bool names = SideBarLabelsSetting.GetBool();
		Color color = Theme.GetTheme().Fore;
		sideBar.SuspendLayout();
		foreach (ToolStripButton button in sideBar.Items.OfType<ToolStripButton>())
		{
			Image old = button.Image;
			button.Image = Glyph.Render((button.Tag as Section)?.Glyph ?? (string)button.Tag, color, 18);
			old?.Dispose();
			button.DisplayStyle = names ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image;
			button.ImageAlign = button.TextAlign = ContentAlignment.MiddleLeft;
			button.TextImageRelation = TextImageRelation.ImageBeforeText;
			button.AutoSize = false;
			button.Size = new Size(names ? 116 : 30, 30);
			button.Padding = new Padding(2, 0, 0, 0);
			button.Checked = button.Tag == currentSection;
		}
		sideBar.ResumeLayout();
	}

	/// <summary>The game files are listed (or cannot be): opens the section chosen meanwhile.</summary>
	private void GameFilesListed()
	{
		gameFilesListed = true;
		if (IsDisposed || !IsHandleCreated) return;
		BeginInvoke(() => { if (waitingSection is { } section) SelectSection(section); });
	}

	private void SelectSection(Section section)
	{
		waitingSection = section != FilesSection && !sectionForms.ContainsKey(section) && !gameFilesListed ? section : null;
		waitingLabel.Visible = waitingSection != null;
		if (waitingSection != null)
		{
			currentSection = section;
			sectionTitle.Text = section.Name;
			waitingLabel.BringToFront();
			sectionPanel.Visible = true;
			MainSplitContainer.Visible = false;
			LayoutSideBar();
			return;
		}
		if (section != FilesSection && !sectionForms.ContainsKey(section))
		{
			openingSection = section;
			try { ToolsMenu.DropDownItems.OfType<ToolStripMenuItem>().FirstOrDefault(m => m.Name == section.Menu)?.PerformClick(); }
			finally { openingSection = null; }
			if (!sectionForms.ContainsKey(section))
			{
				// The entry explained why it cannot open, or it has its own window.
				if (currentSection == section) SelectSection(FilesSection);
				LayoutSideBar();
				return;
			}
		}
		currentSection = section;
		bool files = section == FilesSection;
		if (!files)
		{
			sectionTitle.Text = section.Name;
			foreach (var (key, form) in sectionForms) if (SectionSplit(form) is { } split) split.Visible = key == section;
			SectionSplit(sectionForms[section])?.BringToFront();
		}
		sectionPanel.Visible = !files;
		MainSplitContainer.Visible = files;
		LayoutSideBar();
	}

	/// <summary>Shows a viewer: inside this window when a section asked for it, in its own window otherwise.</summary>
	private void ShowTool(Form form)
	{
		if (openingSection == null)
		{
			form.Show(this);
			BalanceSplitters(form);
			return;
		}
		Section section = openingSection;
		sectionPanel.Visible = true;
		MainSplitContainer.Visible = false;
		PerformLayout();
		sectionForms[section] = form;
		form.Tag = form.FormBorderStyle;
		form.TopLevel = false;
		form.FormBorderStyle = FormBorderStyle.None;
		form.Dock = DockStyle.Fill;
		var host = new SplitContainer { Dock = DockStyle.Fill, Tag = SectionSplitTag, Size = sectionContent.ClientSize, Panel2Collapsed = true };
		sectionContent.Controls.Add(host);
		form.FormClosed += (_, _) =>
		{
			if (sectionForms.TryGetValue(section, out Form open) && open == form) ForgetSection(section);
			CloseSectionSplit(host);
		};
		host.Panel1.Controls.Add(form);
		form.Show();
		BalanceSplitters(form);
	}

	private static readonly object SectionSplitTag = new();

	/// <summary>The split that holds a viewer shown as a section: the viewer on the left, its 3D view on the right.</summary>
	private static SplitContainer SectionSplit(Form form) =>
		form.Parent?.Parent is SplitContainer split && split.Tag == SectionSplitTag ? split : null;

	private static void CloseSectionSplit(SplitContainer host)
	{
		if (host == null || host.IsDisposed) return;
		foreach (Form view in host.Panel2.Controls.OfType<Form>().ToArray()) view.Close();
		host.Parent?.Controls.Remove(host);
	}

	/// <summary>
	/// A preview only starts on a visible section. Work that ends after the user went to another section waits here until
	/// they come back; false when the viewer was closed meanwhile.
	/// </summary>
	internal static async Task<bool> WhenShown(Form viewer)
	{
		while (!viewer.IsDisposed && !viewer.Visible) await Task.Delay(100);
		return !viewer.IsDisposed;
	}

	/// <summary>Shows the 3D view of a viewer: beside it when the viewer is a section, in its own window otherwise.</summary>
	internal static void ShowModelPreview(PreviewForm preview, Form viewer)
	{
		if (SectionSplit(viewer) is not { } split)
		{
			preview.Show(viewer);
			return;
		}
		split.Panel2Collapsed = false;
		split.SplitterDistance = split.Width / 2;
		preview.Embed(split.Panel2);
	}

	/// <summary>
	/// Most viewers place their splitters before they have a size; Windows Forms then scales the clamped position,
	/// which leaves the second panel only a narrow strip.
	/// </summary>
	private static void BalanceSplitters(Control parent)
	{
		foreach (Control child in parent.Controls)
		{
			if (child is SplitContainer { FixedPanel: FixedPanel.None, Panel1Collapsed: false, Panel2Collapsed: false } split)
			{
				int size = split.Orientation == Orientation.Vertical ? split.Width : split.Height;
				int wanted = size * 2 / 5;
				if (split.SplitterDistance > size * 7 / 10 && wanted > split.Panel1MinSize && size - wanted - split.SplitterWidth > split.Panel2MinSize)
					split.SplitterDistance = wanted;
			}
			BalanceSplitters(child);
		}
	}

	/// <summary>Brings an open viewer to the front, wherever it is.</summary>
	private void ActivateTool(Form form)
	{
		foreach (var (section, open) in sectionForms)
		{
			if (open != form) continue;
			if (openingSection == null) SelectSection(section);
			return;
		}
		form.Activate();
	}

	private void ForgetSection(Section section)
	{
		sectionForms.Remove(section);
		if (currentSection == section) SelectSection(FilesSection);
	}

	private void CloseSection(Section section)
	{
		if (sectionForms.TryGetValue(section, out Form form)) form.Close();
		else if (waitingSection == section) SelectSection(FilesSection);
	}

	private void PopOutSection()
	{
		if (!sectionForms.TryGetValue(currentSection, out Form form)) return;
		Size size = sectionContent.Size;
		ForgetSection(currentSection);
		form.Hide();
		SplitContainer host = SectionSplit(form);
		form.Parent?.Controls.Remove(form);
		CloseSectionSplit(host);
		form.Dock = DockStyle.None;
		form.TopLevel = true;
		form.FormBorderStyle = form.Tag is FormBorderStyle border ? border : FormBorderStyle.Sizable;
		form.ClientSize = size;
		form.StartPosition = FormStartPosition.CenterParent;
		form.Show(this);
		Theme.Apply(form);
	}
}
