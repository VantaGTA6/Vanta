using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class EditorHelperCache
{
	public SimpleCache<Piece, EditorHelperPiece> Pieces = new SimpleCache<Piece, EditorHelperPiece>();

	public SimpleCache<Entity, EditorHelper> Entities = new SimpleCache<Entity, EditorHelper>();

	public JenkHash SelectionModeHash;

	public void BeginFrame()
	{
		Pieces.BeginFrame();
		Entities.BeginFrame();
	}

	public EditorHelperPiece GetHelperPiece(Piece piece)
	{
		if (!Pieces.TryGet(in piece, out var val))
		{
			val = EditorHelperPiece.CreateHelperPiece(piece, SelectionModeHash);
			Pieces.Create(in piece, in val);
		}
		return val;
	}

	public EditorHelper GetHelper(Entity entity)
	{
		if (entity == null)
		{
			return null;
		}
		if (!Entities.TryGet(in entity, out var val))
		{
			val = new EditorHelper(entity);
			Entities.Create(in entity, in val);
		}
		val.Piece = GetHelperPiece(entity.Piece);
		val.UpdateFromEditorEntity(updateBounds: false);
		return val;
	}
}
