using System;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

/// <summary>The preview pane docked beside the file list.</summary>
public partial class ExploreForm
{
	public static Setting PreviewVisibleSetting = Settings.Register("Explorer.PreviewVisible", SettingType.Bool, true);

	public static Setting PreviewWidthSetting = Settings.Register("Explorer.PreviewWidth", SettingType.Int, 420);

	private readonly SplitContainer previewSplit = new SplitContainer { Name = "PreviewSplit", Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2, SplitterWidth = 5 };

	private PreviewPane previewPane;

	private void InitPreview()
	{
		previewPane = new PreviewPane(this) { Dock = DockStyle.Fill };
		previewPane.CloseRequested += (_, _) => ShowPreview(false);
		Panel list = MainSplitContainer.Panel2;
		previewSplit.Size = list.ClientSize;
		foreach (Control control in new Control[] { MainListView, EditModeBaseWarningPanel, EditModeModsWarningPanel })
		{
			// Anchors measure from the panel the control sits in, so both panels have the same size here.
			Rectangle bounds = control.Bounds;
			previewSplit.Panel1.Controls.Add(control);
			control.Bounds = bounds;
		}
		previewSplit.Panel2.Controls.Add(previewPane);
		previewSplit.Panel2Collapsed = true;
		MainListView.Size = new Size(previewSplit.Panel1.ClientSize.Width - MainListView.Left, previewSplit.Panel1.ClientSize.Height - MainListView.Top);
		list.Controls.Add(previewSplit);
		LocationTextBox.AccessibleName = "Location";
		SearchTextBox.AccessibleName = "Search";
		SelectionPreviewButton.ToolTipText = "Preview the selected file beside the list (F3)";
		Shown += (_, _) =>
		{
			ShowPreview(PreviewVisibleSetting.GetBool());
			previewSplit.SplitterMoved += (_, _) => { if (MouseButtons != MouseButtons.None) PreviewWidthSetting.Set(previewSplit.Panel2.Width); };
			previewSplit.SizeChanged += (_, _) => PlacePreview();
		};
		FormClosing += (_, e) => { if (!e.Cancel) previewPane.Shutdown(); };
	}

	private void ShowPreview(bool show)
	{
		previewSplit.Panel2Collapsed = !show;
		PlacePreview();
		PreviewVisibleSetting.Set(show);
		SelectionPreviewButton.Checked = show;
		UpdatePreview();
	}

	private void PlacePreview()
	{
		if (previewSplit.Panel2Collapsed || previewSplit.Width < 300) return;
		int width = Math.Clamp(PreviewWidthSetting.GetInt(), 220, Math.Max(220, previewSplit.Width - 260));
		previewSplit.SplitterDistance = Math.Max(previewSplit.Panel1MinSize, previewSplit.Width - width - previewSplit.SplitterWidth);
	}

	private void ToggleSelectionPreview() => ShowPreview(previewSplit.Panel2Collapsed);

	private void UpdatePreview() => previewPane?.ShowItem(previewSplit.Panel2Collapsed ? null : SelectedItem());

	/// <summary>The entry selected in the list, if exactly one.</summary>
	private MainListItem SelectedItem()
	{
		if (MainListView.SelectedIndices.Count != 1 || CurrentFiles == null) return null;
		int i = MainListView.SelectedIndices[0];
		return i >= 0 && i < CurrentFiles.Count ? CurrentFiles[i] : null;
	}

	public void ExtractSelection() => ExtractRaw();
}
