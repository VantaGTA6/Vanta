using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIMarquee : UIControl
{
	public UIControl MarqueeT;

	public UIControl MarqueeB;

	public UIControl MarqueeL;

	public UIControl MarqueeR;

	public Vector2 MarqueeP1;

	public Vector2 MarqueeP2;

	public static Texture MarqueeTexture = CreateMarqueeTexture();

	public UIMarquee()
	{
		Visible = false;
		MarqueeT = new UIControl
		{
			DrawBacking = true,
			TextureMode = UITextureMode.RGBA,
			Texture = MarqueeTexture
		};
		MarqueeB = new UIControl
		{
			DrawBacking = true,
			TextureMode = UITextureMode.RGBA,
			Texture = MarqueeTexture
		};
		MarqueeL = new UIControl
		{
			DrawBacking = true,
			TextureMode = UITextureMode.RGBA,
			Texture = MarqueeTexture
		};
		MarqueeR = new UIControl
		{
			DrawBacking = true,
			TextureMode = UITextureMode.RGBA,
			Texture = MarqueeTexture
		};
		Add(MarqueeT);
		Add(MarqueeB);
		Add(MarqueeL);
		Add(MarqueeR);
	}

	public void UpdateMarquee(in Vector2 p1, in Vector2 p2)
	{
		MarqueeP1 = p1;
		MarqueeP2 = p2;
		Vector2 vector = Vector2.Min(p1, p2);
		Vector2 vector2 = Vector2.Max(p1, p2) - vector + Vector2.One;
		SetDesignPosition(vector.X, vector.Y);
		SetDesignSize(vector2.X, vector2.Y);
	}

	public override void AnchorChildren()
	{
		Vector2 marqueeP = MarqueeP1;
		Vector2 marqueeP2 = MarqueeP2;
		Vector3 size = Size;
		float num = 1f;
		float y = size.Y - num * 2f;
		Vector2 vector = new Vector2(size.X, y) * 0.125f;
		bool flag = marqueeP.X > marqueeP2.X;
		bool flag2 = marqueeP.Y > marqueeP2.Y;
		MarqueeT.SetDesignSize(size.X, num);
		MarqueeB.SetDesignSize(size.X, num);
		MarqueeL.SetDesignSize(num, y);
		MarqueeR.SetDesignSize(num, y);
		MarqueeB.SetDesignPosition(0f, size.Y - num);
		MarqueeL.SetDesignPosition(0f, num);
		MarqueeR.SetDesignPosition(size.X - num, num);
		MarqueeT.TextureUVOffsetScale = new Vector4(flag ? vector.X : 0f, 0f, vector.X * (float)((!flag) ? 1 : (-1)), 0f);
		MarqueeB.TextureUVOffsetScale = new Vector4(flag ? vector.X : 0f, 0f, vector.X * (float)((!flag) ? 1 : (-1)), 0f);
		MarqueeL.TextureUVOffsetScale = new Vector4(0f, flag2 ? vector.Y : 0f, 0f, vector.Y * (float)((!flag2) ? 1 : (-1)));
		MarqueeR.TextureUVOffsetScale = new Vector4(0f, flag2 ? vector.Y : 0f, 0f, vector.Y * (float)((!flag2) ? 1 : (-1)));
	}

	public static Texture CreateMarqueeTexture()
	{
		Texture texture = new Texture
		{
			Sampler = TextureSampler.PointWrap,
			Format = TextureFormat.A8B8G8R8,
			Width = 2,
			Height = 2,
			Stride = 8,
			MipLevels = 1,
			Name = "UIMarquee",
			ImmediateLoad = true,
			Data = new byte[16]
		};
		Colour c = Colour.White;
		Colour c2 = new Colour(0f, 0f, 0f, 0.5f);
		BufferUtil.WriteColour(texture.Data, 0, ref c);
		BufferUtil.WriteColour(texture.Data, 4, ref c2);
		BufferUtil.WriteColour(texture.Data, 8, ref c2);
		BufferUtil.WriteColour(texture.Data, 12, ref c);
		return texture;
	}
}
