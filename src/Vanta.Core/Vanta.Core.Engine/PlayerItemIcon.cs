using System.Numerics;
using System.Text;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerItemIcon : UIControl
{
	public PlayerItemIcon(PlayerItem item, float size = 32f)
	{
		SetDesignSize(size, size);
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.2f);
		if (item.IconTexture != null)
		{
			UIControl uIControl = new UIControl();
			uIControl.SetDesignSize(size, size);
			uIControl.SetDesignPosition(0f, 0f);
			uIControl.DrawBacking = true;
			uIControl.Texture = item.IconTexture;
			uIControl.TextureMode = UITextureMode.RGBA;
			Add(uIControl);
			return;
		}
		if (item.IconPiece != null)
		{
			int num = (int)size;
			UIViewTile uIViewTile = new UIViewTile(item.IconPiece, num, num, null, 2f, item.IconPieceRotation);
			UIViewTileSceneView view = uIViewTile.View;
			if (view != null)
			{
				if (item.IconPieceViewRotation != Vector3.Zero)
				{
					view.SetViewRotation(item.IconPieceViewRotation);
				}
				if (item.IconPieceLightDirection != Vector3.Zero)
				{
					view.SetLightDirection(item.IconPieceLightDirection);
				}
			}
			Add(uIViewTile);
			return;
		}
		string name = item.Name;
		if (string.IsNullOrEmpty(name))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in name)
		{
			if (char.IsUpper(c) || char.IsNumber(c))
			{
				stringBuilder.Append(c);
				if (stringBuilder.Length >= 2)
				{
					break;
				}
			}
		}
		if (stringBuilder.Length == 0)
		{
			stringBuilder.Append(name[0]);
		}
		UIText uIText = new UIText(stringBuilder.ToString());
		uIText.SetDesignSize(size, size);
		uIText.SetDesignPosition(0f, 0f);
		uIText.SetFont(UIFont.MediumFont);
		uIText.TextAlign = UITextAlign.Center;
		uIText.TextShadow = true;
		Add(uIText);
	}
}
