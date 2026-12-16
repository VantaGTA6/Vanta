using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public sealed class TranslucentOrderingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TransformedMeshBoundsAndBvhAgreeWithVertexPositions(bool halfPrecision)
    {
        var mesh = MakePane(halfPrecision, -10);
        Assert.Equal(new Vector3(-1, -1, -10), mesh.GetVertexPosition(0));
        Assert.Equal(new Vector3(0, 0, -10), mesh.BoundingBox.Center);
        Assert.Equal(new Vector3(-1, -1, -10), mesh.BVH.Triangles[0].Vertex1);
        mesh.SetVertexPosition(0, new Vector3(-2, -1, -11));
        Assert.Equal(new Vector3(-2, -1, -11), mesh.GetVertexPosition(0));
    }

    [Fact]
    public void RendererOrdersHalfPrecisionPaneByItsTransformedDepthAndKeepsStableTies()
    {
        var near = MakePane(false, -5);
        var far = MakePane(true, -10);
        var equal = MakePane(false, -10);
        var otherProjection = MakePane(false, -100);
        var meshes = new RenderList<RenderableMeshInst>();
        meshes.Add(Instance(near, 0));
        meshes.Add(Instance(far, 0));
        meshes.Add(Instance(equal, 0));
        meshes.Add(Instance(otherProjection, 1));
        var sort = typeof(Renderer).GetMethod("SortTranslucentMeshes", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(sort);
        sort.Invoke(null, [meshes]);
        Assert.Same(far, meshes[0].Mesh.Mesh);
        Assert.Same(equal, meshes[1].Mesh.Mesh);
        Assert.Same(near, meshes[2].Mesh.Mesh);
        Assert.Same(otherProjection, meshes[3].Mesh.Mesh);
    }

    private static RenderableMeshInst Instance(Mesh mesh, int projection) => new()
    {
        Mesh = new RenderableMesh { Mesh = mesh },
        Inst = new RenderableInst { Projection = projection, WorldViewMatrix = Matrix4x4.CreateTranslation(0, 0, -2) }
    };

    private static Mesh MakePane(bool halfPrecision, float z)
    {
        byte[] positions = halfPrecision
            ? MemoryMarshal.AsBytes(new Half4[] { new(-1f, -1f, 0f, 1f), new(1f, -1f, 0f, 1f), new(0f, 1f, 0f, 1f) }.AsSpan()).ToArray()
            : MemoryMarshal.AsBytes(new Vector3[] { new(-1, -1, 0), new(1, -1, 0), new(0, 1, 0) }.AsSpan()).ToArray();
        var mesh = new Mesh
        {
            VertexLayout = new VertexLayout("P", halfPrecision ? "8" : "3"),
            VertexStride = halfPrecision ? 8 : 12,
            VertexData = positions,
            VertexCount = 3,
            Indices = [0, 1, 2],
            Topology = MeshTopology.TriangleList
        };
        var transform = Matrix3x4.Identity;
        transform.Translation = new Vector3(0, 0, z);
        mesh.UpdateTransform(in transform);
        return mesh;
    }
}
