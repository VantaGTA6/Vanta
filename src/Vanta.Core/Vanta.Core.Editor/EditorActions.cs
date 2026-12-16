namespace Vanta.Core.Editor;

public static class EditorActions
{
	public static EditorSelectAction Select = new EditorSelectAction();

	public static EditorTransformAction Move = new EditorTransformAction("Move");

	public static EditorTransformAction Scale = new EditorTransformAction("Scale");

	public static EditorTransformAction Rotate = new EditorTransformAction("Rotate");

	public static EditorTransformAction Transform = new EditorTransformAction("Transform");

	public static EditorCreateAction Create = new EditorCreateAction();

	public static EditorDeleteAction Delete = new EditorDeleteAction();

	public static EditorRenameAction Rename = new EditorRenameAction();

	public static EditorTransformAction GetTransformAction(GizmoMode mode)
	{
		return mode switch
		{
			GizmoMode.Move => Move, 
			GizmoMode.Scale => Scale, 
			GizmoMode.Rotate => Rotate, 
			GizmoMode.Transform => Transform, 
			_ => Transform, 
		};
	}
}
