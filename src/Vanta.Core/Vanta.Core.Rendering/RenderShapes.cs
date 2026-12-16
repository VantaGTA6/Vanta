using Vanta.Core.Engine;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderShapes
{
	public RenderableMesh FullscreenQuad;

	public RenderableMesh UnsignedQuad;

	public RenderableMesh LightCone;

	public RenderableMesh LightSphere;

	public RenderableMesh LightCapsule;

	public RenderableMesh InvertedCube;

	public RenderShapes(Device device)
	{
		FullscreenQuad = CreateRenderable(device, Shape.CreateQuad(signed: true, invert: true));
		UnsignedQuad = CreateRenderable(device, Shape.CreateQuad(signed: false));
		LightCone = CreateRenderable(device, Light.GetSpotMesh());
		LightSphere = CreateRenderable(device, Light.GetPointMesh());
		LightCapsule = CreateRenderable(device, Light.GetCapsuleMesh());
		InvertedCube = CreateRenderable(device, Shape.CreateCube(signed: true, invert: true));
	}

	public void Dispose()
	{
		FullscreenQuad.Unload();
		FullscreenQuad = null;
		UnsignedQuad.Unload();
		UnsignedQuad = null;
		LightCone.Unload();
		LightCone = null;
		LightSphere.Unload();
		LightSphere = null;
		LightCapsule.Unload();
		LightCapsule = null;
		InvertedCube.Unload();
		InvertedCube = null;
	}

	public RenderableMesh GetLightMesh(LightType type)
	{
		return type switch
		{
			LightType.Spot => LightCone, 
			LightType.Point => LightSphere, 
			LightType.Capsule => LightCapsule, 
			_ => FullscreenQuad, 
		};
	}

	private RenderableMesh CreateRenderable(Device d, Mesh m)
	{
		RenderableMesh renderableMesh = new RenderableMesh();
		renderableMesh.Init(null, m);
		renderableMesh.Load(d);
		return renderableMesh;
	}
}
