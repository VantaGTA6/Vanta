using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

/// <summary>World-view refraction input binding with an original GPU colour-coordinate fixture.</summary>
public sealed class WorldRefractionInputsTests
{
    [Fact]
    public void WorldDeferredRefractionDoesNotRequirePostProcessing()
    {
        using var fixture=new Fixture(1,false);
        fixture.Scene.BlurSceneColour(fixture.Renderer,fixture.Context,fixture.View);
        Assert.True(fixture.Shader.BeginBucket(fixture.Context,fixture.View));
        Assert.Same(fixture.Scene.RefractionSceneColour,fixture.Shader.SceneTex.ShaderResourceView);
        Assert.Same(fixture.Scene.SceneDepth.SRV,fixture.Shader.DepthTex.ShaderResourceView);
    }

    [Fact]
    public void WorldRefractionSceneCoordinatesUsePhysicalDeferredDimensions()
    {
        using var native=new Fixture(1,true);
        float[] reference=native.DrawCoordinateProbe();
        using var supersampled=new Fixture(2,true);
        float[] actual=supersampled.DrawCoordinateProbe();
        float error=reference.Zip(actual,(a,b)=>MathF.Abs(a-b)).Max();
        System.Console.WriteLine($"REFRACT_COORD reference/SSAA max channel error={error}");
        string dir=Environment.GetEnvironmentVariable("VANTA_REFRACTION_INPUT_QA");
        if(!string.IsNullOrWhiteSpace(dir)&&Directory.Exists(dir))
        {
            SaveRgb(Path.Combine(dir,"native.rgb"),reference);
            SaveRgb(Path.Combine(dir,"ssaa.rgb"),actual);
        }
        Assert.InRange(error,0f,1e-5f);
        var vars=supersampled.Shader.SceneVars;
        Assert.Equal((uint)Fixture.PhysicalWidth,BitConverter.ToUInt32(vars.Data,vars.SceneWidth.Offset));
        Assert.Equal((uint)Fixture.PhysicalHeight,BitConverter.ToUInt32(vars.Data,vars.SceneHeight.Offset));
        Assert.Equal(2u,BitConverter.ToUInt32(vars.Data,vars.SampleCount.Offset));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WorldRefractionWithoutBlurStillHasNonAliasedStableBaseSource(bool post)
    {
        bool prior=DeferredScene.SSREnable.GetBool();
        try
        {
            DeferredScene.SSREnable.Set(false);
            using var fixture=new Fixture(1,post);
            fixture.DrawScenePattern();
            fixture.Scene.BlurSceneColour(fixture.Renderer,fixture.Context,fixture.View);
            var input=fixture.Scene.RefractionSceneColour;
            Assert.NotSame(fixture.Scene.SceneColour.SRV,input);
            Assert.Equal(1,input.Description.Texture2D.MipLevels);
            fixture.Scene.SetSceneColour(fixture.Context);
            fixture.Context.PixelShader.SetShaderResource(0,input);
            using var bound=fixture.Context.PixelShader.GetShaderResources(0,1)[0];
            Assert.NotNull(bound);
            fixture.Context.PixelShader.SetShaderResource(0,null);
            fixture.Context.ClearRenderTargetView(fixture.Scene.SceneColour.RTV,new RawColor4(1,0,1,1));
            float[] probe=fixture.DrawCoordinateProbe(prepare:false);
            Assert.InRange(probe[0],.5f/Fixture.PhysicalWidth-1e-6f,.5f/Fixture.PhysicalWidth+1e-6f);
            Assert.InRange(probe[1],.5f/Fixture.PhysicalHeight-1e-6f,.5f/Fixture.PhysicalHeight+1e-6f);
            Assert.Equal(.25f,probe[2]);
            fixture.Scene.Clear(fixture.Context);
            Assert.Same(fixture.Scene.SceneColour.SRV,fixture.Scene.RefractionSceneColour);
        }
        finally { DeferredScene.SSREnable.Set(prior); }
    }

    private static void SaveRgb(string path,float[] values)
    {
        byte[] bytes=new byte[values.Length/4*3];
        for(int i=0;i<values.Length/4;i++)for(int c=0;c<3;c++)
            bytes[i*3+c]=(byte)Math.Clamp((int)MathF.Round(values[i*4+c]*255f),0,255);
        File.WriteAllBytes(path,bytes);
    }

    private sealed class Fixture:IDisposable
    {
        internal const int PhysicalWidth=64,PhysicalHeight=32;
        internal readonly Device Device=new(Environment.GetEnvironmentVariable("VANTA_REFRACTION_QA_HARDWARE")=="1" ? DriverType.Hardware : DriverType.Warp);
        internal readonly DeviceContext Context;
        internal readonly Renderer Renderer;
        internal readonly DeferredScene Scene;
        internal readonly PostScene Post;
        internal readonly RenderableSceneView View;
        internal readonly RefractShader Shader;
        private readonly PixelShader pattern;
        private readonly PixelShader probe;
        private static byte[] Compile(string source,string label)=>
            (byte[])typeof(VantaTwoLayerShader).GetMethod("CompileSource",BindingFlags.Static|BindingFlags.NonPublic)
             .Invoke(null,new object[]{source,label,"ps_5_0"});

        internal Fixture(int ssaa,bool post)
        {
            Context=Device.ImmediateContext;
            using(var dxgi=Device.QueryInterface<SharpDX.DXGI.Device>())
            using(var adapter=dxgi.Adapter)
                System.Console.WriteLine($"REFRACT_QA adapter={adapter.Description.Description.TrimEnd('\0')}");
            Renderer=new Renderer{Device=Device,RenderStates=new RenderStates(Device),RenderShapes=new RenderShapes(Device)};
            Renderer.RenderableCache.Shaders.Device=Device;
            Renderer.CommonShaders.Load(Device);
            Scene=new DeferredScene(Device,PhysicalWidth/ssaa,PhysicalHeight/ssaa,ssaa,2);
            Post=post?new PostScene(Device,PhysicalWidth/ssaa,PhysicalHeight/ssaa,ssaa,2):null;
            var engineScene=new Scene(null){
                DefaultDirectionalLight=new Light(),DefaultAmbientLight=new Light()};
            View=new RenderableSceneView{
                Item=new SceneView{Scene=engineScene},
                DeferredScene=Scene,PostScene=Post,
                Params=new SceneViewParams{Width=PhysicalWidth/ssaa,Height=PhysicalHeight/ssaa,SampleCount=-1,
                    Type=SceneViewType.Screen,Shading=SceneViewShading.Deferred}};
            View.LocalProjection.Params=new SceneViewProjectionParams{ViewMatrix=Matrix4x4.Identity,
                ViewProjMatrix=Matrix4x4.Identity,ViewProjInvMatrix=Matrix4x4.Identity,
                ProjMatrix=Matrix4x4.Identity,ProjInvMatrix=Matrix4x4.Identity};
            Shader=new RefractShader();
            Shader.Init(Renderer);
            Shader.SceneVars.Create(Device);
            pattern=new PixelShader(Device,Compile($$"""
                float4 Main(float4 p:SV_Position):SV_Target
                {
                    return float4(p.x/{{PhysicalWidth}}.0,p.y/{{PhysicalHeight}}.0,0.25,1);
                }
                ""","OriginalWorldRefractionGradient"));
            string Field(ShaderVar variable)=>$"slots[{variable.Offset/16}].{"xyzw"[(variable.Offset%16)/4]}";
            var vars=Shader.SceneVars;
            probe=new PixelShader(Device,Compile($$"""
                cbuffer RefractSceneInput:register(b0) { uint4 slots[{{(vars.Size+15)/16}}]; }
                Texture2D<float4> Colour:register(t0);
                SamplerState ClampLinear:register(s0);
                float4 Main(float4 p:SV_Position):SV_Target
                {
                    float2 uv=p.xy*float2(asfloat({{Field(vars.SceneWidthInv)}}),asfloat({{Field(vars.SceneHeightInv)}}));
                    return Colour.SampleLevel(ClampLinear,uv,0);
                }
                ""","OriginalWorldRefractionCoordinateProbe"));
        }

        private void Draw(PixelShader ps)
        {
            Renderer.SetShaderState(Context,in ShaderState.SolidNoBlendNoDepth,force:true);
            var quad=Renderer.RenderShapes.FullscreenQuad;
            var vs=Renderer.CommonShaders.EmptyVS;
            Context.VertexShader.Set(vs.Shader);
            Context.PixelShader.Set(ps);
            Context.InputAssembler.InputLayout=vs.GetInputLayout(Device,quad.VertexLayout);
            quad.Render(Context);
        }

        internal void DrawScenePattern()
        {
            Scene.Clear(Context);
            Scene.SetSceneColour(Context);
            Draw(pattern);
        }

        internal float[] DrawCoordinateProbe(bool prepare=true)
        {
            if(prepare)
            {
                DrawScenePattern();
                Scene.BlurSceneColour(Renderer,Context,View);
            }
            Assert.True(Shader.BeginBucket(Context,View));
            Shader.SceneVars.Update(Context);
            var target=new GpuTexture(Device,PhysicalWidth,PhysicalHeight,Format.R32G32B32A32_Float);
            try
            {
                target.SetRenderTarget(Context);
                Context.Rasterizer.SetViewport(0,0,PhysicalWidth,PhysicalHeight);
                Context.PixelShader.SetConstantBuffer(0,Shader.SceneVars.Buffer);
                Context.PixelShader.SetShaderResource(0,Shader.SceneTex.ShaderResourceView);
                Context.PixelShader.SetSampler(0,Shader.SceneTex.SamplerState);
                Draw(probe);
                Context.PixelShader.SetShaderResource(0,null);
                Context.OutputMerger.SetRenderTargets((RenderTargetView)null);
                var desc=target.Texture.Description;
                desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
                using var staging=new Texture2D(Device,desc);
                Context.CopyResource(target.Texture,staging);
                var mapped=Context.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                try
                {
                    var data=new float[PhysicalWidth*PhysicalHeight*4];
                    for(int y=0;y<PhysicalHeight;y++)
                        Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,data,y*PhysicalWidth*4,PhysicalWidth*4);
                    return data;
                }
                finally{Context.UnmapSubresource(staging,0);}
            }
            finally{Context.ClearState();target.Dispose();}
        }

        public void Dispose()
        {
            Context.ClearState();
            pattern.Dispose();probe.Dispose();
            Shader.SceneVars.Dispose();
            Scene.Dispose();Post?.Dispose();
            Renderer.RenderableCache.Shaders.RenderThreadSync(0);
            Renderer.RenderableCache.OnDeviceDestroyed();
            Renderer.CommonShaders.Unload();Renderer.RenderShapes.Dispose();Renderer.RenderStates.Dispose();
            Device.Dispose();
        }
    }
}