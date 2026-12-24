using System.Linq;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class EditorGroundTests
{
	private static readonly BoundingBox Box = new(new Vector3(-1, 10, -1), new Vector3(1, 14, 1));

	[Fact]
	public void TheRaysStartAboveTheBottomInsideTheBox()
	{
		var rays = EditorGround.DownRays(Box, Vector3.UnitY, 1f);
		Assert.Equal(new Vector3(0, 11, 0), rays[0].Position);
		Assert.All(rays, r => Assert.Equal(-Vector3.UnitY, r.Direction));
		Assert.Equal(new[] { new Vector3(-0.5f, 11, 0), new Vector3(0, 11, -0.5f), new Vector3(0, 11, 0.5f), new Vector3(0.5f, 11, 0) },
			rays.Skip(1).Select(r => r.Position).OrderBy(p => p.X).ThenBy(p => p.Z));
	}

	[Fact]
	public void ATallObjectIsLookedForFromItsBaseFirst()
	{
		Assert.Equal(new[] { 1f, 4f }, EditorGround.StartHeights(Box, Vector3.UnitY));
		Assert.Equal(new[] { 0.4f }, EditorGround.StartHeights(new BoundingBox(Vector3.Zero, new Vector3(1, 0.4f, 1)), Vector3.UnitY));
	}

	[Fact]
	public void TheHeightFollowsTheUpDirection()
	{
		Assert.Equal(2f, EditorGround.HalfHeight(Box, Vector3.UnitY), 4);
		Assert.Equal(1f, EditorGround.HalfHeight(Box, -Vector3.UnitZ), 4);
	}

	[Fact]
	public void AStateStepGoesBothWays()
	{
		bool? applied = null;
		var step = new EditorStateAction("Blender", redo => applied = redo);
		step.ApplyUndoSnapshot(null, null, step.CreateUndoSnapshot(null, false), false);
		Assert.False(applied);
		step.ApplyUndoSnapshot(null, null, step.CreateUndoSnapshot(null, true), true);
		Assert.True(applied);
	}

	[Fact]
	public void AClickOnAHelperSelectsTheObjectItStandsInFor()
	{
		var source = new Entity();
		var hit = new SceneRayIntersection { CurrentHitEntity = new Entity { StandsInFor = source } };
		Assert.Same(source, EditorSelectionItem.Create(in hit, 950613734u, default).Entity);
	}

	[Fact]
	public void AnInteriorWithoutANameGetsAReadableOne()
	{
		Assert.Equal("casa", GTA6Map.InteriorName(new InteriorInstance { Name = "casa", Archetype = 1 }));
		Assert.Equal("Interior 0000a1b2", GTA6Map.InteriorName(new InteriorInstance { Name = "", Archetype = 0xa1b2 }));
	}
}
