using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class MapEditorWorkflowTests
{
	[Fact]
	public void CreateGroupIsOneUndoableEditorOperation()
	{
		var manager = new SceneManager { InputMan = new InputManager() };
		manager.UIScene = new UIScene(manager);
		var editor = new EditorScene(manager);
		var level = new PlacementLevel();
		var first = new Vector3(1f, 2f, 3f);
		var second = first + new Vector3(4f, -5f, 6f);
		var args = new[]
		{
			new BaseCreateArgs(new Transform(first)) { Type = BaseCreateType.Entity },
			new BaseCreateArgs(new Transform(second)) { Type = BaseCreateType.Entity }
		};

		Assert.Equal(2, editor.CreateObjects(level, args));
		Assert.Equal(2, editor.CurrentSelection.Items.Length);
		Assert.Single(editor.UndoStack);
		Assert.Equal(first, level.Objects[0].Position);
		Assert.Equal(second, level.Objects[1].Position);

		editor.Undo();
		Assert.True(editor.InvokeActions.TryDequeue(out var undo));
		undo();
		Assert.Empty(level.Objects);
		Assert.Single(editor.RedoStack);

		editor.Redo();
		Assert.True(editor.InvokeActions.TryDequeue(out var redo));
		redo();
		Assert.Equal(2, level.Objects.Count);
		Assert.Equal(first, level.Objects[0].Position);
		Assert.Equal(second, level.Objects[1].Position);
	}

	private sealed class PlacementLevel : Level
	{
		public readonly List<Entity> Objects = new();

		public override BaseObject CreateObject(in BaseCreateArgs args)
		{
			var entity = new Entity { Level = this };
			var transform = args.Transform;
			entity.SetTransform(in transform);
			InsertObject(entity);
			return entity;
		}

		public override void InsertObject(BaseObject obj) => Objects.Add((Entity)obj);

		public override void DeleteObject(BaseObject obj) => Objects.Remove((Entity)obj);
	}
}
