using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class LodFadeTests
{
	[Theory]
	[InlineData(0.25f, false, 4, 0b0001u)]
	[InlineData(0.5f, false, 4, 0b0011u)]
	[InlineData(0.75f, false, 4, 0b0111u)]
	[InlineData(0.25f, true, 4, 0b1000u)]
	[InlineData(0.5f, true, 4, 0b1100u)]
	[InlineData(0.75f, true, 4, 0b1110u)]
	public void IncomingAndOutgoingUseComplementarySamples(float alpha, bool fadingOut, int samples, uint expected)
	{
		Assert.True(LodFade.SampleMask(alpha, fadingOut, samples, out uint mask));
		Assert.Equal(expected, mask);
		// The other side of the same cross-fade covers exactly the remaining samples.
		Assert.True(LodFade.SampleMask(1f - alpha, !fadingOut, samples, out uint other));
		Assert.Equal(0u, mask & other);
		Assert.Equal(0b1111u, mask | other);
	}

	[Fact]
	public void FullyVisibleAndInvisibleNeedNoMask()
	{
		Assert.True(LodFade.SampleMask(1f, false, 4, out uint full));
		Assert.Equal(0u, full);
		Assert.False(LodFade.SampleMask(0.05f, false, 4, out _));
		Assert.False(LodFade.SampleMask(0f, true, 4, out _));
	}

	[Fact]
	public void WithoutMsaaTheSwitchHappensHalfWay()
	{
		Assert.False(LodFade.SampleMask(0.4f, false, 1, out _));
		Assert.True(LodFade.SampleMask(0.6f, false, 1, out uint m));
		Assert.Equal(0u, m);
		Assert.True(LodFade.SampleMask(0.6f, true, 1, out _));
		Assert.False(LodFade.SampleMask(0.5f, true, 1, out _));
	}

	[Fact]
	public void LightsOfAnEntityEndWithItsFadeOut()
	{
		var entity = new Entity();
		Assert.False(LodFade.IsGone(entity, 10)); // in the scene
		entity.FadeOutStart = 10;
		Assert.False(LodFade.IsGone(entity, 10 + LodFade.Duration * 0.5));
		Assert.True(LodFade.IsGone(entity, 10 + LodFade.Duration * 1.01));
	}

	[Fact]
	public void DroppedEntityStaysWhileFadingAndAddedEntityWaitsForFirstDraw()
	{
		var set = new StreamingSet<Entity>();
		var tracker = new LodFade.Tracker();
		var parent = new Entity();
		var child = new Entity();

		set.BeginIteration();
		set.Add(parent);
		tracker.Update(set);
		set.EndIteration();
		Assert.True(parent.FadeInPending);
		parent.FadeInPending = false; // as if drawn long ago

		// LOD switch: the level now selects the child instead of the parent.
		set.BeginIteration();
		set.Add(child);
		tracker.Update(set);
		set.EndIteration();
		Assert.Contains(parent, set.ActiveSet);
		Assert.False(double.IsNaN(parent.FadeOutStart));
		Assert.True(child.FadeInPending);
		Assert.Equal(1, tracker.FadingOut);

		// The renderer starts the fade-in on the first draw and reports the parent as fading out.
		double now = LodFade.Now;
		Assert.Equal(0f, LodFade.Alpha(child, now, out bool childOut));
		Assert.False(childOut);
		Assert.False(child.FadeInPending);
		float parentAlpha = LodFade.Alpha(parent, now, out bool parentOut);
		Assert.True(parentOut);
		Assert.InRange(parentAlpha, 0.5f, 1f);
		Assert.Equal(1f, LodFade.Alpha(child, now + LodFade.Duration + 0.01, out _));

		// Once the fade time has passed the parent leaves the set.
		parent.FadeOutStart = LodFade.Now - LodFade.Duration - 1.0;
		set.BeginIteration();
		set.Add(child);
		tracker.Update(set);
		set.EndIteration();
		Assert.DoesNotContain(parent, set.ActiveSet);
		Assert.True(double.IsNaN(parent.FadeOutStart));
		Assert.Equal(0, tracker.FadingOut);
	}

	[Fact]
	public void EntityThatComesBackFadesInFromItsCurrentAlpha()
	{
		var set = new StreamingSet<Entity>();
		var tracker = new LodFade.Tracker();
		var e = new Entity();
		set.BeginIteration();
		set.Add(e);
		tracker.Update(set);
		set.EndIteration();
		e.FadeInPending = false;

		set.BeginIteration();
		tracker.Update(set);
		set.EndIteration();
		Assert.False(double.IsNaN(e.FadeOutStart));

		set.BeginIteration();
		set.Add(e);
		tracker.Update(set);
		set.EndIteration();
		Assert.True(double.IsNaN(e.FadeOutStart));
		Assert.False(e.FadeInPending);
		float alpha = LodFade.Alpha(e, LodFade.Now, out bool fadingOut);
		Assert.False(fadingOut);
		Assert.InRange(alpha, 0.5f, 1f);
	}
}
