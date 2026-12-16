using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

// Authored scene-independent light directions. No archive or captured game data.
public class ShadowLightBasisTests
{
    private static Camera CameraForFixture() => new()
    {
        Position = new Vector3(2, 3, 4),
        ViewMatrix = Matrix4x4.Identity,
        ProjMatrix = Matrix4x4.CreatePerspectiveFieldOfView(1f, 16f / 9, 0.1f, 1000)
    };

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0.00001f, 1, 0)]
    [InlineData(0, -1, 0.00001f)]
    public void ParallelLightDirection_ProducesFiniteOrthogonalCascades(float x, float y, float z)
    {
        var direction = Vector3.Normalize(new Vector3(x, y, z));
        var view = new CSMShadowView();
        view.Update(CameraForFixture(), direction);
        view.UpdateRenderData();
        AssertFinite(view.LightView);
        var basis = new[] {
            new Vector3(view.LightView.M11, view.LightView.M21, view.LightView.M31),
            new Vector3(view.LightView.M12, view.LightView.M22, view.LightView.M32),
            new Vector3(view.LightView.M13, view.LightView.M23, view.LightView.M33)
        };
        Assert.All(basis, v => Assert.InRange(v.Length(), 0.9999f, 1.0001f));
        Assert.InRange(Math.Abs(Vector3.Dot(basis[0], basis[1])), 0, 0.0001f);
        Assert.InRange(Math.Abs(Vector3.Dot(basis[0], basis[2])), 0, 0.0001f);
        Assert.InRange(Math.Abs(Vector3.Dot(basis[1], basis[2])), 0, 0.0001f);
        Assert.InRange(Vector3.Distance(basis[2], direction), 0, 0.0001f);
        Assert.NotEmpty(view.Cascades);
        foreach (var cascade in view.Cascades)
        {
            Assert.True(float.IsFinite(cascade.ZNear) && float.IsFinite(cascade.ZFar));
            Assert.True(cascade.ZNear < cascade.ZFar);
            AssertFinite(cascade.RenderData.Matrix);
            AssertFinite(cascade.RenderData.MatrixInv);
        }
    }

    [Fact]
    public void OrdinaryLightDirection_PreservesExistingLightBasis()
    {
        var direction = Vector3.Normalize(new Vector3(1, 2, 3));
        var view = new CSMShadowView();
        view.Update(CameraForFixture(), direction);
        Assert.Equal(Matrix4x4Ext.LookAtLH(-direction, Vector3.Zero, Vector3.UnitY), view.LightView);
    }

    [Fact]
    public void ParallelLightDirection_WarpDepthCoverageRestored()
    {
        var view = new CSMShadowView();
        view.Update(CameraForFixture(), Vector3.UnitY);
        var cascade = view.Cascades[0].RenderData;
        var vertices = new[] { new Vector4(1,3,0,1), new Vector4(3,3,0,1), new Vector4(2,3,2,1) };
        var old = Matrix4x4Ext.LookAtLH(-Vector3.UnitY, Vector3.Zero, Vector3.UnitY) * cascade.Ortho;
        var result = CompareDepthCoverage(vertices,old,cascade.Matrix,"");
        Assert.Equal(0,result.Before);
        Assert.InRange(result.After,1,4095);
    }

    [Fact]
    public void CascadeProjection_WarpRestoresPeripheralCaster()
    {
        const float fov = 1f, aspect = 16f/9f;
        var camera = new Camera
        {
            Position = new Vector3(22.17f,-17.93f,4.81f),
            ViewMatrix = Matrix4x4.CreateFromYawPitchRoll(.22f,-.17f,.08f),
            ProjMatrix = Matrix4x4.CreatePerspectiveFieldOfView(fov,aspect,.1f,1000)
        };
        var view = new CSMShadowView();
        view.Update(camera,Vector3.UnitZ);
        var data = view.Cascades[0].RenderData;
        Assert.True(Matrix4x4.Invert(view.SceneCamView,out var cameraToScene));
        float sy = MathF.Tan(fov/2), sx = sy*aspect, far = data.IntervalFar;
        Vector4 Scene(float u,float v,float d) => Vector4.Transform(new Vector4(u*sx*d,v*sy*d,-d,1),cameraToScene);
        var min = new Vector4(float.MaxValue);
        var max = new Vector4(float.MinValue);
        foreach(float d in new[]{0f,far})
        foreach(int u in new[]{-1,1})
        foreach(int v in new[]{-1,1})
        {
            var light = Vector4.Transform(Scene(u,v,d),view.LightView);
            min=Vector4.Min(min,light);max=Vector4.Max(max,light);
        }
        // Reconstruct the previous near-to-far-diagonal projection, retaining the
        // exact old both-edge floor policy. Production baseline already failed the
        // independent corner test; this comparison isolates its raster consequence.
        float diameter=(Scene(1,1,0)-Scene(-1,-1,far)).XYZ().Length();
        var padding=(new Vector4(diameter)-(max-min))*.5f; padding.Z=padding.W=0;
        min-=padding;max+=padding;
        float texel=diameter/CSMShadowmap.TextureSize.GetInt();
        min.X=MathF.Floor(min.X/texel)*texel;max.X=MathF.Floor(max.X/texel)*texel;
        min.Y=MathF.Floor(min.Y/texel)*texel;max.Y=MathF.Floor(max.Y/texel)*texel;
        var old=view.LightView*Matrix4x4Ext.OrthoOffCenterLH(min.X,max.X,min.Y,max.Y,MathF.Floor(min.Z)-20,MathF.Floor(max.Z)+20);
        int edgeX=1,edgeY=1;float worst=0;
        foreach(int u in new[]{-1,1}) foreach(int v in new[]{-1,1})
        {
            var c=Vector4.Transform(Scene(u,v,far),old);
            float w=Math.Max(Math.Abs(c.X),Math.Abs(c.Y));
            if(w>worst){worst=w;edgeX=u;edgeY=v;}
        }
        Assert.True(worst>1.2f);
        var vertices=new[]{Scene(edgeX*.86f,edgeY*.86f,far*.98f),
            Scene(edgeX*.99f,edgeY*.86f,far*.98f),Scene(edgeX*.86f,edgeY*.99f,far*.98f)};
        var result=CompareDepthCoverage(vertices,old,data.Matrix,"peripheral-",256);
        Assert.Equal(0,result.Before);
        Assert.InRange(result.After,1,65535);
    }

    private static (int Before,int After) CompareDepthCoverage(Vector4[] vertices,Matrix4x4 before,Matrix4x4 after,string prefix,int size=64)
    {
        using var device = new Device(DriverType.Warp);
        var context = device.ImmediateContext;
        var compiler = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.Static | BindingFlags.NonPublic);
        var code = (byte[])compiler.Invoke(null, new object[] {
            "float4 Main(float4 p:POSITION):SV_POSITION {return p;}", "AuthoredShadowDepth", "vs_4_0" });
        using var vs = new VertexShader(device, code);
        using var layout = new InputLayout(device, code, new[] {
            new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0) });
        using var raster = new RasterizerState(device, new RasterizerStateDescription
        { CullMode = CullMode.None, FillMode = FillMode.Solid, IsDepthClipEnabled = true });
        using var state = new DepthStencilState(device, new DepthStencilStateDescription
        { IsDepthEnabled = true, DepthWriteMask = DepthWriteMask.All, DepthComparison = Comparison.Less });
        var desc = new Texture2DDescription
        {
            Width = size, Height = size, ArraySize = 1, MipLevels = 1,
            Format = Format.R32_Typeless, SampleDescription = new SampleDescription(1, 0),
            BindFlags = BindFlags.DepthStencil, Usage = ResourceUsage.Default
        };
        using var depth = new Texture2D(device, desc);
        using var dsv = new DepthStencilView(device, depth,
            new DepthStencilViewDescription { Format = Format.D32_Float, Dimension = DepthStencilViewDimension.Texture2D });
        desc.BindFlags = BindFlags.None;
        desc.Usage = ResourceUsage.Staging;
        desc.CpuAccessFlags = CpuAccessFlags.Read;
        using var staging = new Texture2D(device, desc);
        context.Rasterizer.State = raster;
        context.Rasterizer.SetViewport(0, 0, size, size);
        context.OutputMerger.SetDepthStencilState(state);
        context.InputAssembler.InputLayout = layout;
        context.InputAssembler.PrimitiveTopology = PrimitiveTopology.TriangleList;
        context.VertexShader.Set(vs);

        int Draw(Matrix4x4 matrix, string label)
        {
            var data = new float[12];
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = Vector4.Transform(vertices[i], matrix);
                new[] {v.X,v.Y,v.Z,v.W}.CopyTo(data, i*4);
            }
            using var buffer = Buffer.Create(device, BindFlags.VertexBuffer, data);
            context.InputAssembler.SetVertexBuffers(0, new VertexBufferBinding(buffer,16,0));
            context.OutputMerger.SetRenderTargets(dsv, Array.Empty<RenderTargetView>());
            context.ClearDepthStencilView(dsv, DepthStencilClearFlags.Depth, 1, 0);
            context.Draw(3, 0);
            context.OutputMerger.SetRenderTargets((RenderTargetView)null);
            context.CopyResource(depth, staging);
            var mapped = context.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            var row = new float[size];
            var mask = new byte[size*size];
            int count = 0;
            try
            {
                for (int y = 0; y < size; y++)
                {
                    Marshal.Copy(mapped.DataPointer + y*mapped.RowPitch,row,0,size);
                    for(int x=0;x<size;x++)
                        if (float.IsFinite(row[x]) && row[x] < 1f) { count++; mask[y*size+x]=255; }
                }
            }
            finally { context.UnmapSubresource(staging,0); }
            var dir = Environment.GetEnvironmentVariable("VANTA_SHADOW_BASIS_CAPTURE");
            if (!string.IsNullOrWhiteSpace(dir) && System.IO.Directory.Exists(dir))
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, prefix+label+".gray"),mask);
            return count;
        }
        int beforeCount=Draw(before,"before"),afterCount=Draw(after,"after");
        context.ClearState();
        return (beforeCount,afterCount);
    }

    [Theory]
    [InlineData(1f, 16f/9f, 0f,0f,1f)]
    [InlineData(1.2f, 21f/9f, 1f,0f,0f)]
    [InlineData(1.4f, 16f/9f, 0.4f,1f,-0.3f)]
    [InlineData(.65f, 4f/3f, 1f,2f,3f)]
    public void CascadeProjection_ContainsCompletePerspectiveSlice(float fov, float aspect, float x, float y, float z)
    {
        var camera = new Camera
        {
            Position = new Vector3(22.17f, -17.93f, 4.81f),
            ViewMatrix = Matrix4x4.CreateFromYawPitchRoll(.22f,-.17f,.08f),
            ProjMatrix = Matrix4x4.CreatePerspectiveFieldOfView(fov, aspect, .1f, 1000)
        };
        var view = new CSMShadowView();
        view.Update(camera, Vector3.Normalize(new Vector3(x,y,z)));
        Assert.True(Matrix4x4.Invert(view.SceneCamView, out var cameraToScene));
        float slopeY = MathF.Tan(fov/2);
        float slopeX = slopeY*aspect;
        foreach (var cascade in view.Cascades)
        {
            var data = cascade.RenderData;
            float worst = 0;
            foreach (var depth in new[]{data.IntervalNear,data.IntervalFar})
            foreach (int sx in new[]{-1,1})
            foreach (int sy in new[]{-1,1})
            {
                var scene = Vector4.Transform(new Vector4(sx*slopeX*depth,sy*slopeY*depth,-depth,1),cameraToScene);
                var clip = Vector4.Transform(scene,data.Matrix);
                worst = Math.Max(worst,Math.Max(Math.Abs(clip.X/clip.W),Math.Abs(clip.Y/clip.W)));
                Assert.InRange(clip.Z/clip.W,-1e-4f,1.0001f);
            }
            Assert.True(worst <= 1.00001f, $"Cascade {cascade.Index}: corner beyond shadow projection ({worst:F6})");
        }
    }
    [Fact]
    public void CascadeTexelSize_IsStableAcrossPositionAndLightRotation()
    {
        var view = new CSMShadowView();
        var camera = CameraForFixture();
        view.Update(camera, Vector3.Normalize(new Vector3(1,2,3)));
        var expected = Array.ConvertAll(view.Cascades.ToArray(), c => c.RenderData.WorldUnitsPerTexel);
        camera.Position += new Vector3(49.321f, -63.671f, 25.122f);
        camera.ViewMatrix = Matrix4x4.CreateFromYawPitchRoll(.81f, -.35f, .51f);
        view.Update(camera, Vector3.Normalize(new Vector3(-1,3,2)));
        for (int i = 0; i < expected.Length; i++)
            Assert.InRange(Math.Abs(view.Cascades[i].RenderData.WorldUnitsPerTexel - expected[i]),0,expected[i]*1e-5f);
    }
    private static void AssertFinite(Matrix4x4 m)
    {
        Assert.All(new[] {m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
            m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44}, v => Assert.True(float.IsFinite(v)));
    }
}
