using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public static class Scenes
{
	public static Setting TestSceneSubLevelTest = Settings.Register("TestScene.EnableSubLevelTest", SettingType.Bool, false);

	public static Setting TestSceneVoxelTest = Settings.Register("TestScene.EnableVoxelTest", SettingType.Bool, false);

	public static Setting TestSceneObjects = Settings.Register("TestScene.EnableObjects", SettingType.Bool, true);

	public static Setting TestSceneCredits = Settings.Register("TestScene.EnableCredits", SettingType.Bool, true);

	public static Setting TestSceneHelp = Settings.Register("TestScene.EnableHelp", SettingType.Bool, true);

	public static Setting TestSceneLogo = Settings.Register("TestScene.EnableLogo", SettingType.Bool, true);

	public static Setting[] TestSceneSettings = new Setting[5] { TestSceneVoxelTest, TestSceneObjects, TestSceneCredits, TestSceneHelp, TestSceneLogo };

	public static Scene CreateEarthScene(SceneManager sceneMan, Level wrapper = null, Level child = null, PlayerUICreateOptions uiOptions = PlayerUICreateOptions.All)
	{
		Scene scene = new Scene(sceneMan, "EarthScene");
		float num = 6000000f;
		float num2 = 6150000f;
		Vector4 vector = new Vector4(10f, 10f, 12.1f, 1f);
		Vector4 colour = vector * 0.002f;
		Level level = new Level("Star System", 1f, use64bitCoords: true);
		Level level2 = new Level("Planet", 0.0001f, use64bitCoords: true);
		Level level3 = child ?? new Level
		{
			Name = "Level"
		};
		level3.Position64 = new Vector3L(0L, 0L, (long)num * 10000);
		level.Position64 = new Vector3L(0L, -1000000L, -100000L);
		level.RenderFurthestFirst = true;
		BoundingBox boundingBox = new BoundingBox(new Vector3(0f - num2), new Vector3(num2));
		BoundingSphere boundingSphere = new BoundingSphere(Vector3.Zero, num2);
		Atmosphere atmosphere = Atmosphere.CreateEarthLike(num, num2);
		atmosphere.LightSources[0].Colour = vector;
		atmosphere.LightSources[1].Colour = colour;
		Light light = Light.CreateAmbient(envmap: true, new Vector3(0.001f, 0.001f, 0.0015f), new Vector3(0.005f, 0.005f, 0.0075f), new Vector3(0.002f, 0.002f, 0.001f), new Vector3(0.008f, 0.008f, 0.004f), 1f);
		Light light2 = Light.CreateDirectional(new Vector3(0.2593434f, 0.4794255f, -0.8383867f), new Vector3(1.608618f, 1.392422f, 0.9535328f), new Vector3(0.002f, 0.002f, 0.002f), 10f);
		Piece piece = new Piece();
		PieceLod[] array = new PieceLod[1];
		PieceLod pieceLod = new PieceLod();
		Model[] models = new Atmosphere[1] { atmosphere };
		pieceLod.Models = models;
		pieceLod.LodDist = 1E+14f;
		array[0] = pieceLod;
		piece.Lods = array;
		piece.Name = "Planet";
		piece.BoundingBox = boundingBox;
		piece.BoundingSphere = boundingSphere;
		piece.ImmediateLoad = true;
		level2.Piece = piece;
		level2.BoundingSphere = boundingSphere;
		level2.BoundingBox = boundingBox;
		level2.UseBoundingSphere = true;
		level2.Position64 = new Vector3L(0L, 148280000000L, 0L);
		level2.SetLights(light, light2);
		level2.SetOrientation(Quaternion.CreateFromAxisAngle(Vector3.UnitY, FloatUtil.DegToRad(66.5f)));
		level.Add(level2);
		level2.Add(level3);
		Texture normal = Texture.CreateOnePx(new Colour(0.5f, 0.5f, 1f, 1f));
		Shape shape = Shape.CreateSphere(5, invert: false, 1734000f);
		Colour colour2 = new Colour(1f, 1f, 1f, 1f);
		shape.SetDefaultTextures(attrs: Texture.CreateOnePx(new Colour(0f, 0f, 1f, 1f)), albedo: Texture.CreateOnePx(colour2), normal: normal);
		Entity entity = new Entity(shape);
		entity.Position64 = level2.Position64 + new Vector3L(0L, 384400000L, 0L);
		level.Add(entity);
		Level level4 = level2;
		while (level4.Level != null)
		{
			level4 = level4.Level;
		}
		if (wrapper != null)
		{
			wrapper.Add(level4);
			level4 = wrapper;
			while (level4.Level != null)
			{
				level4 = level4.Level;
			}
		}
		scene.CreateDefaultPlayer(uiOptions);
		scene.CreateDefaultCamera();
		scene.CreateDefaultWeather();
		scene.AddFixedLevel(level4);
		scene.DefaultAmbientLight = light;
		scene.DefaultDirectionalLight = light2;
		scene.Player.Level = level3;
		return scene;
	}

	public static Scene CreateTestScene(SceneManager sceneMan, Level wrapper = null)
	{
		LevelPack levelPack = ContentManager.LoadCore<LevelPack>("Levels/Test.cxlx");
		Dictionary<string, bool> dictionary = new Dictionary<string, bool>();
		dictionary["TestObjects"] = TestSceneObjects.GetBool();
		dictionary["TestLogo"] = TestSceneLogo.GetBool();
		dictionary["TestHelp"] = TestSceneHelp.GetBool();
		dictionary["TestCredits"] = TestSceneCredits.GetBool();
		Level level = levelPack.Instantiate(sceneMan, dictionary);
		Scene scene = CreateEarthScene(sceneMan, wrapper, level, PlayerUICreateOptions.All);
		scene.Name = "TestScene";
		scene.Player.Position = levelPack.Spawn;
		Level level2 = level.Level;
		if (TestSceneSubLevelTest.GetBool())
		{
			Level level3 = new Level("Test SubLevel");
			level3.Position = new Vector3(0f, 100f, 0f);
			level3.UseSubProjection = true;
			level3.InitRenderData();
			level.Add(level3);
			Entity e = new Entity(Shape.CreateBox(new Vector3(10f)), new Vector3(0f, -5f, 5f));
			level3.Add(e);
			Level level4 = new Level("Test SubLevel2");
			level4.Position64 = level.Position64 + new Vector3L(200000L, 1000000L, 0L);
			level4.UseSubProjection = true;
			level4.InitRenderData();
			level2.Add(level4);
			Entity e2 = new Entity(Shape.CreateBox(new Vector3(10f)), new Vector3(0f, -5f, 5f));
			level4.Add(e2);
			Level level5 = new Level("Test SubLevel3", 0.0001f, use64bitCoords: true);
			level5.Position64 = level.Position64 + new Vector3L(-200000L, 1000000L, 0L);
			level5.UseSubProjection = true;
			level5.InitRenderData();
			level2.Add(level5);
			Entity entity = new Entity(Shape.CreateBox(new Vector3(100000f)));
			entity.Position64 = new Vector3L(0L, -50000L, 50000L);
			level5.Add(entity);
		}
		if (TestSceneVoxelTest.GetBool())
		{
			VoxelWorld voxelWorld = new VoxelWorld(new VoxelPlanetTest(6000000.0));
			voxelWorld.TargetLevel = level;
			voxelWorld.TargetOrigin = new Vector3D(0.0, 0.0, 6000000.0);
			voxelWorld.StreamPlayer = scene.Player;
			level2.Add(voxelWorld);
			(sceneMan.EditorScene as EditorScene).BuildSystem.VoxelWorld = voxelWorld;
		}
		return scene;
	}

	public static Scene CreateLoadingScene(SceneManager sceneMan)
	{
		Random rnd = new Random((int)DateTime.Now.Ticks / 1000000);
		Level level = new Level
		{
			Name = "Loading Level"
		};
		Scene scene = CreateEarthScene(sceneMan, null, level, PlayerUICreateOptions.None);
		scene.Name = "LoadingScene";
		scene.Player.FirstPersonMode = false;
		scene.Player.TimeOfDayControl = rnd.NextFloat(3f, 21f);
		scene.DontRender = true;
		float radius = 0.1f;
		Texture albedo = Texture.CreateOnePx(Colour.White);
		Texture normal = Texture.CreateOnePx(new Colour(0.5f, 0.5f, 1f, 1f));
		Texture attrs = Texture.CreateOnePx(new Colour(0.9f, 0f, 1f, 1f));
		Shape shape = Shape.CreateSphere(4, invert: false, radius);
		shape.SetDefaultTextures(albedo, normal, attrs);
		shape.ShaderInputs = shape.Shader.CreateShaderInputs();
		shape.ShaderInputs.SetFloat(2212361363u, 0.1f);
		Shape shape2 = Shape.CreateSphere(4, invert: false, radius);
		shape2.SetCoreShader<RefractShader>(ShaderBucket.Translucency);
		attrs = Texture.CreateOnePx(new Colour(0.5f, 0.9f, 1f, 1f));
		Shape shape3 = Shape.CreateSphere(4, invert: false, radius);
		shape3.SetDefaultTextures(albedo, normal, attrs);
		float t = rnd.NextFloat(0f, 30f);
		int num = 40;
		Quaternion frot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.5707963f);
		Entity[] ents = new Entity[num];
		for (int i = 0; i < num; i++)
		{
			Vector3 pos = entPos(i);
			Entity entity = new Entity(i switch
			{
				1 => (Mesh)shape2, 
				0 => shape, 
				_ => shape3, 
			}, in pos);
			ents[i] = entity;
			level.Add(entity);
		}
		// Vanta logo (3D text): name in the logo's pink, subtitle in cyan
		Matrix3x4 upright = Matrix3x4.CreateTransform(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI / 2f));
		Mesh vantaText = UIFont.LargeFont.GetText3D("Vanta", new Colour(1f, 0.3f, 0.85f, 1f), 0.9f, new Vector2(1000f), upright, 1.1f);
		level.Add(new Entity(new Piece("Vanta", 200f, vantaText), new Vector3(-5.5f, 0f, 0.6f)));
		Mesh subText = UIFont.LargeFont.GetText3D("MODDING TOOLKIT", new Colour(0.35f, 0.85f, 1f, 1f), 0.9f, new Vector2(1000f), upright, 0.32f);
		level.Add(new Entity(new Piece("Modding Toolkit", 200f, subText), new Vector3(-1.6f, 0f, -0.08f)));
		Entity patronent = new Entity(CreatePatronPiece(), new Vector3(-2f, 0f, -1.4f));
		level.Add(patronent);
		Matrix3x4 value = Matrix3x4.CreateTransform(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI / 2f));
		Mesh text3D = UIFont.LargeFont.GetText3D("Loading...", Colour.White, 0.9f, new Vector2(1000f), value, 0.4f);
		Entity e = new Entity(new Piece("Loading...", 200f, text3D), new Vector3(-2f, 0f, 1.5f));
		level.Add(e);
		bool wasdisabled = true;
		level.UpdateAction = (float elapsed) =>
		{
			level.IsLoading = scene.DontRender;
			if (scene.DontRender)
			{
				wasdisabled = true;
			}
			else
			{
				if (wasdisabled)
				{
					scene.Camera.FollowEntity.Position = new Vector3(0f, -2f, 0f);
					scene.Camera.TargetRotation = Vector3.Zero;
					scene.Camera.TargetDistance = 1f;
					scene.Camera.CurrentDistance = 1f;
					scene.Player.TimeOfDayControl = rnd.NextFloat(3f, 21f);
					scene.InvalidateEnvironmentMap();
					patronent.SetPiece(CreatePatronPiece());
					wasdisabled = false;
				}
				t += elapsed;
				for (int j = 0; j < num; j++)
				{
					Vector3 position = entPos(j);
					ents[j].SetPosition(in position);
				}
			}
		};
		return scene;
		Vector3 entPos(int num2)
		{
			float x = (float)num2 / (float)num * ((float)Math.PI * 2f) + t;
			float num3 = MathF.Cos(x);
			float num4 = MathF.Sin(x);
			Vector3 b = new Vector3(0f - num3, num4, num3 * num4);
			return (frot * Quaternion.CreateFromAxisAngle(Vector3.UnitY, t * 0.2f)).Multiply(in b);
		}
	}

	/// <summary>Loading screen footer (was Vanta's "Patron of the moment").</summary>
	public static Piece CreatePatronPiece()
	{
		Matrix3x4 upright = Matrix3x4.CreateTransform(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI / 2f));
		Mesh text = UIFont.LargeFont.GetText3D("by zking0d", Colour.White, 0.9f, new Vector2(1000f), upright, 0.4f);
		return new Piece("Credits", 200f, text);
	}
}
