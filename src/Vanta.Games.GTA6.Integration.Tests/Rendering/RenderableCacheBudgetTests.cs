using System.Collections.Generic;
using SharpDX.Direct3D11;
using Vanta.Core.Rendering;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class RenderableCacheBudgetTests
{
	public sealed class FakeRenderable : Renderable<string>
	{
		public static readonly List<string> LoadOrder = new();

		public override void Init(string key) { Item = key; DataSize = 100; }
		public override void Load(Device d) => LoadOrder.Add(Item);
		public override void Unload() { }
	}

	private static RenderableCacheLookup<string, FakeRenderable> Lookup(long limit)
	{
		FakeRenderable.LoadOrder.Clear();
		var lookup = new RenderableCacheLookup<string, FakeRenderable>(limit, time: 10, renderer: null);
		lookup.RenderThreadSync(1);
		return lookup;
	}

	[Fact]
	public void UploadsNearestFirst()
	{
		var lookup = Lookup(10_000);
		lookup.Get("far", 500f);
		lookup.Get("near", 2f);
		lookup.Get("mid", 40f);
		lookup.Get("unknown");
		for (int i = 0; i < 4; i++)
			lookup.LoadProc(null, 1);
		Assert.Equal(new[] { "near", "mid", "far", "unknown" }, FakeRenderable.LoadOrder);
	}

	[Fact]
	public void ItemThatBecomesMuchNearerMovesUp()
	{
		var lookup = Lookup(10_000);
		lookup.Get("a", 100f);
		lookup.Get("b", 50f);
		lookup.RenderThreadSync(2);
		lookup.Get("a", 5f); // next frame: much nearer than when it was queued
		lookup.LoadProc(null, 1);
		Assert.Equal("a", FakeRenderable.LoadOrder[0]);
		lookup.LoadProc(null, 1);
		lookup.LoadProc(null, 1); // stale duplicate of "a" is skipped
		Assert.Equal(new[] { "a", "b" }, FakeRenderable.LoadOrder);
	}

	[Fact]
	public void SkipsLoadsNobodyRequestedRecently()
	{
		var lookup = Lookup(10_000);
		lookup.Get("old", 1f);
		lookup.RenderThreadSync(30); // more than the 10 s cache time later
		lookup.LoadProc(null, 4);
		Assert.Empty(FakeRenderable.LoadOrder);
		Assert.Equal(1, lookup.StaleLoadsSkipped);
	}

	[Fact]
	public void EvictsLeastRecentlyUsedFarthestAbove90Percent()
	{
		var lookup = Lookup(1000);
		for (int i = 0; i < 10; i++)
			lookup.Get($"i{i}", i);
		lookup.LoadProc(null, 10);
		Assert.Equal(1000, lookup.CacheUse);
		lookup.RenderThreadSync(1.5);
		lookup.RenderThreadSync(2);
		// Items 0..2 are drawn this frame and must survive.
		for (int i = 0; i < 3; i++)
			lookup.Get($"i{i}", i);
		lookup.UnloadProc();
		lookup.RenderThreadSync(2);
		Assert.True(lookup.CacheUse <= 850, $"use {lookup.CacheUse}");
		Assert.Equal(2, lookup.EvictedItems);
		// Farthest of the unused items went first.
		Assert.False(lookup.CacheItems.ContainsKey("i9"));
		Assert.False(lookup.CacheItems.ContainsKey("i8"));
		for (int i = 0; i < 8; i++)
			Assert.True(lookup.CacheItems[$"i{i}"].IsLoaded);
	}

	[Fact]
	public void WhatThePreviousFrameShowedStaysWhileItFits()
	{
		var lookup = Lookup(1000);
		for (int i = 0; i < 10; i++)
			lookup.Get($"i{i}", i);
		lookup.LoadProc(null, 10);
		lookup.RenderThreadSync(2);
		lookup.UnloadProc(); // in the middle of the frame, before anything asked for its items
		Assert.Equal(0, lookup.EvictedItems);

		for (int i = 0; i < 12; i++)
			lookup.Get($"i{i}", i); // two more, near enough to load above the limit
		lookup.LoadProc(null, 10);
		lookup.RenderThreadSync(3);
		lookup.UnloadProc();
		Assert.Equal(2, lookup.EvictedItems);
	}

	[Fact]
	public void NearItemsLoadAboveTheLimitFarOnesDoNot()
	{
		var lookup = Lookup(150);
		lookup.Get("a", 300f);
		lookup.LoadProc(null, 1); // fits
		lookup.Get("far", 400f);
		lookup.Get("near", 10f);
		lookup.LoadProc(null, 2);
		Assert.True(lookup.CacheItems["near"].IsLoaded);
		Assert.False(lookup.CacheItems["far"].IsLoaded);
		Assert.Equal(1, lookup.OverBudgetLoads);
		Assert.Equal(1, lookup.RejectedByBudget);
	}
}
