using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Engine;

public class BackgroundBox : Entity
{
	public SceneView View;

	public Texture Texture;

	public Shape Box;

	public float ActiveRadius;

	public bool IsActive;

	public bool NeedsUpdate = true;

	public bool ShouldRender;

	public static Setting SizeSetting = Settings.Register("Render.BackgroundBox.Size", SettingType.Int, 2048);

	public BackgroundBox(Level level, float activeRadius)
	{
		Name = "BackgroundBox";
		Level = level;
		ActiveRadius = activeRadius;
		View = SceneView.CreateCubemap(level.Scene, SizeSetting.GetInt());
		View.EnvLevel = level;
		View.EnvLevelPos64 = Vector3L.Zero;
		View.EnvLevelOri = Quaternion.Identity;
		View.EnvLevelRel = Quaternion.Identity;
		Texture = new Texture();
		Texture.SourceView = View;
		Texture.Sampler = TextureSampler.LinearClamp;
		Box = Shape.CreateCube(signed: true, invert: true);
		Box.SetCoreShader<BackgroundShader>(ShaderBucket.Galactic1);
		Box.Textures = new Texture[1] { Texture };
		Piece = new Piece(Box, 1E+30f);
		Piece.ImmediateLoad = true;
	}

	public void Update()
	{
		if (Level == null)
		{
			return;
		}
		float num = 1E+30f;
		if (Level is StreamingLevelBase streamingLevelBase)
		{
			num = (streamingLevelBase.Use64bitCoords ? streamingLevelBase.StreamPosition64.ToVector3() : streamingLevelBase.StreamPosition).Length();
		}
		else
		{
			Camera camera = Level.Scene?.Camera;
			if (camera?.CurrentLevel == Level)
			{
				num = camera.Position.Length();
			}
		}
		IsActive = num < ActiveRadius;
		RequireRenderThreadSync = true;
	}

	public override void RenderThreadSync()
	{
		ShouldRender = IsActive;
	}

	public void GetSceneView(List<SceneView> views)
	{
		if (NeedsUpdate)
		{
			views.Add(View);
			NeedsUpdate = false;
		}
	}

	public void GetEntities(SceneViewProjection proj)
	{
		if (proj.View.Type != SceneViewType.ShadowMap && proj.View.Type != SceneViewType.CubeMap)
		{
			proj.Entities.Add(this);
		}
	}
}
