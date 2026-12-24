using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIViewTile : UIItem
{
	public UIControl Thumbnail;

	public UIText Label;

	public Piece Piece;

	public UIViewTileSceneView View;

	public string Name;

	public bool AnimateAlways;

	public bool AnimateOnHover = true;

	public float AnimateDelay = 0.5f;

	public float AnimateDelayTimer;

	public UIViewTile(Piece p, int w, int h, string text, float viewDist = 2.6f, float entityRot = 0f)
	{
		SetDesignSize(w, h);
		NeedsUpdate = true;
		Thumbnail = new UIControl();
		Thumbnail.DrawBacking = true;
		Thumbnail.BackColour = default;
		Thumbnail.SetDesignPosition(0f, 0f);
		Thumbnail.SetDesignSize(w, h);
		Add(Thumbnail);
		Name = text ?? "NoName";
		if (text != null)
		{
			Label = new UIText(text);
			Label.SetDesignSize(w - 2, 20f);
			Label.SetDesignPosition(1f, h - 20);
			Label.TextAlign = UITextAlign.Center;
			Label.TextAutoEllipsis = true;
			Add(Label);
		}
		Piece = p;
		if (p != null)
		{
			View = new UIViewTileSceneView(p, w, h, viewDist, entityRot);
			EnsureTexture();
			EnsureEntity();
		}
	}

	public virtual void Clear()
	{
		Thumbnail.TextureMode = UITextureMode.None;
		Thumbnail.Texture = null;
		Thumbnail.Visible = false;
		View?.Clear();
	}

	public virtual void EnsureTexture()
	{
		if (Thumbnail.Texture == null)
		{
			Texture texture = new Texture();
			texture.SourceView = View;
			texture.Sampler = TextureSampler.PointClamp;
			texture.ImmediateLoad = true;
			Thumbnail.Texture = texture;
			Thumbnail.TextureMode = UITextureMode.RGBA;
			View.RenderCompleted = false;
		}
	}

	public virtual void EnsureEntity()
	{
		View.EnsureEntity();
	}

	public virtual void EnsurePiece()
	{
	}

	public virtual void AnimateCamera()
	{
		if (AnimateDelay > 0f)
		{
			AnimateDelayTimer += Canvas.ElapsedTime;
			if (AnimateDelayTimer < AnimateDelay)
			{
				return;
			}
		}
		// While the model loads again the last picture stays, so the camera waits too.
		if (!View.LastRenderWhole)
		{
			View.RenderThisFrame = true;
			return;
		}
		Camera camera = View.Camera;
		camera.TargetRotation.X += Canvas.ElapsedTime;
		camera.CurrentRotation = camera.TargetRotation;
		camera.Update(100f);
		View.Update();
		View.RenderThisFrame = true;
	}

	public override void Update()
	{
		base.Update();
		if (View?.Entity == null)
		{
			return;
		}
		int num;
		if (!AnimateAlways)
		{
			if (AnimateOnHover)
			{
				num = (ItemHovered ? 1 : 0);
				if (num != 0)
				{
					goto IL_003a;
				}
			}
			else
			{
				num = 0;
			}
			AnimateDelayTimer = 0f;
			goto IL_004d;
		}
		num = 1;
		goto IL_003a;
		IL_003a:
		AnimateCamera();
		goto IL_004d;
		IL_004d:
		// The model may have been unloaded since the first picture: draw again until it is all there.
		if (num == 0 && !View.LastRenderWhole)
		{
			View.RenderThisFrame = true;
			num = 1;
		}
		if (num != 0 || !View.RenderCompleted)
		{
			Canvas.AdditionalViews.Add(View);
		}
		Thumbnail.Visible = View.RenderCompleted;
	}
}
