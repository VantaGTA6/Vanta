using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class EditorPanelsAndWaterTests
{
	private const float Tabs = UISidePanels.TabsWidth;

	[Theory]
	[InlineData(1500f, 410f, 310f, 410f, 310f)] // room for both
	[InlineData(700f, 410f, 310f, 326f, 310f)]  // the left one gives way
	[InlineData(700f, 410f, 600f, 300f, 336f)]  // down to its minimum, then the right one stops
	[InlineData(400f, 410f, 310f, 300f, 200f)]  // too narrow for both: the minimums
	[InlineData(1500f, 5000f, 0f, 1436f, 0f)]   // alone: the whole viewport
	public void SidePanelsShareTheViewport(float viewport, float left, float right, float leftWidth, float rightWidth)
	{
		Assert.Equal(leftWidth, UISidePanels.Width(viewport, left, 300f, right, 200f, keeps: false), 2);
		if (right > 0f)
			Assert.Equal(rightWidth, UISidePanels.Width(viewport, right, 200f, left, 300f, keeps: true), 2);
		if (right > 0f && viewport >= 500f + Tabs)
			Assert.True(leftWidth + rightWidth + Tabs <= viewport);
	}

	[Fact]
	public void WaterIsFoundFromAboveOnly()
	{
		var water = new Vanta.Core.Engine.Water
		{
			Patches =
			[
				new WaterPatch { Min = new Vector2(0f, 0f), Max = new Vector2(100f, 100f), Height = 0f },
				new WaterPatch { Min = new Vector2(40f, 40f), Max = new Vector2(60f, 60f), Height = 5f },
			],
		};
		float? Down(float x, float y, float z) => water.SurfaceDistance(new Ray(new Vector3(x, y, z), -Vector3.UnitZ));
		Assert.Equal(20f, Down(10f, 10f, 20f));
		Assert.Equal(15f, Down(50f, 50f, 20f)); // the higher surface comes first
		Assert.Null(Down(150f, 10f, 20f));
		Assert.Null(Down(10f, 10f, -1f));
		Assert.Null(water.SurfaceDistance(new Ray(new Vector3(10f, 10f, -5f), Vector3.UnitZ)));
		var slanted = water.SurfaceDistance(new Ray(new Vector3(0f, 10f, 30f), Vector3.Normalize(new Vector3(4f, 0f, -3f))));
		Assert.Equal(50f, slanted.Value, 3);
		Assert.Null(new Vanta.Core.Engine.Water().SurfaceDistance(new Ray(Vector3.UnitZ, -Vector3.UnitZ)));
	}

	[Fact]
	public void TexturesAreSavedAsPngAndOneBadDoesNotStopTheRest()
	{
		string folder = System.IO.Directory.CreateTempSubdirectory("vanta-textures-").FullName;
		try
		{
			Texture Make(string name) => Texture.Create(name, 8, 4, (x, y) => 0xFF0000FFu, mips: false);
			var files = MaterialBrowser.FilesFor([Make("a:b"), new Texture { Name = "empty", Width = 4, Height = 4 }, Make("a:b")], folder);
			Assert.Equal(["a_b.png", "empty.png", "a_b_2.png"], files.ConvertAll(f => System.IO.Path.GetFileName(f.Path)));
			var (saved, error) = MaterialBrowser.Save(files);
			Assert.Equal(2, saved);
			Assert.NotNull(error);
			Assert.Equal((8, 4), Vanta.Core.Utilities.TexturePng.PngSize(System.IO.File.ReadAllBytes(files[2].Path)));
			Assert.False(System.IO.File.Exists(files[1].Path));
		}
		finally
		{
			System.IO.Directory.Delete(folder, recursive: true);
		}
	}

	[Fact]
	public void ATextureUsedByTwoMeshesIsListedOnce()
	{
		Texture a = new() { Name = "a", Width = 4, Height = 4 }, b = new() { Name = "b", Width = 4, Height = 4 };
		var piece = new Piece("p", 100f, new Mesh { Textures = [a, b, null] }, new Mesh { Textures = [b, a] }, new Mesh());
		Assert.Equal([a, b], MaterialBrowser.TexturesOf(piece));
		Assert.Empty(MaterialBrowser.TexturesOf(null));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void TabsFitTheirTextsAgainAfterTheLanguageChanges(bool vertical)
	{
		var before = UIText.Translate;
		try
		{
			UITabStrip Strip()
			{
				var strip = new UITabStrip { IsVertical = vertical, TabButtonAutoSize = true, AutoSizeForButtons = true };
				strip.AddButton("One");
				strip.AddButton("Two");
				return strip;
			}
			UIText.Translate = null;
			var changed = Strip();
			float old = vertical ? changed.TabButtons[1].Position.Y : changed.TabButtons[1].Position.X;
			UIText.Translate = text => text + " and a longer text";
			UIText.LanguageVersion++;
			changed.Update();
			var fresh = Strip();
			Assert.True((vertical ? changed.TabButtons[1].Position.Y : changed.TabButtons[1].Position.X) > old);
			Assert.Equal(fresh.Size, changed.Size);
			for (int i = 0; i < 2; i++)
			{
				Assert.Equal(fresh.TabButtons[i].Position, changed.TabButtons[i].Position);
				Assert.Equal(fresh.TabButtons[i].Size, changed.TabButtons[i].Size);
				if (vertical)
					Assert.Equal(fresh.TabButtons[i].VerticalText.Position, changed.TabButtons[i].VerticalText.Position);
			}
		}
		finally
		{
			UIText.Translate = before;
			UIText.LanguageVersion++;
		}
	}
}
