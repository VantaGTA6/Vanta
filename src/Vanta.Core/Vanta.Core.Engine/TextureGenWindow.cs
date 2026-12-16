using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class TextureGenWindow : UIWindow
{
	public TextureGenUI TextureGen;

	public TextureGenWindow()
		: base("Texture Generator", 1024f, 700f, canClose: true, minimiseOnClose: false)
	{
		TextureGen = new TextureGenUI(ContentArea);
		AddContent(TextureGen);
		WindowAnim.FocusOffAlpha = 1f;
		TextureGen.UpdateWindowTitle();
	}
}
