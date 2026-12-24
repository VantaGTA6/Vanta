namespace Vanta.Core.Engine;

/// <summary>What a simplified model, drawn far from the camera, stands for.</summary>
public enum DistantModel
{
	/// <summary>Not a simplified model.</summary>
	None,
	/// <summary>One object, which the level can bring in its place.</summary>
	OneObject,
	/// <summary>Several objects: there is nothing to select until the camera is nearer.</summary>
	ManyObjects
}
