using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class AssetBrowserWindow : UIWindow
{
	public EditorScene Editor;

	public AssetBrowser AssetBrowser;

	public AssetBrowserWindow(EditorScene editor, float w = 430f, float h = 450f)
		: base("Asset Browser", w, h, canClose: true, minimiseOnClose: false)
	{
		Editor = editor;
		NeedsUpdate = true;
		FillVertical = true;
		WindowAnim.FocusOffAlpha = 0.9f;
		WindowAnim.HoverOnAlphaAdd = 0f;
		AssetBrowser = new AssetBrowser(w - 6f, h - 26f);
		AssetBrowser.Anchor = UIAnchor.All;
		AddContent(AssetBrowser);
	}

	public override void Update()
	{
		AssetBrowser.SetLevel(Editor.CurrentLevel);
		base.Update();
	}

	public override void RenderThreadSync()
	{
		AssetBrowser.ResultsBox.IsHidden = Minimised;
		base.RenderThreadSync();
	}
}
