using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device=SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class AuthoredDecalPaletteTests
{
    static readonly byte[] Data=
    [
        5,10,15,255, 255,0,0,17, 20,30,40,255,
        40,50,60,255, 8,16,24,128, 70,80,90,255,
        90,100,110,255, 32,128,224,0, 111,121,131,255
    ];

    private static Mesh Fixture(DefaultShader shader)
    {
        byte[] bc1=new byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(bc1.AsSpan(2),0xffff);
        BinaryPrimitives.WriteUInt32LittleEndian(bc1.AsSpan(4),0xddddddddu);
        var albedo=Texture.Create("original-white-mark",4,4,TextureFormat.BC1,bc1,false,TextureSamplerPreset.PointClamp);
        var layout=new VertexLayout("PNCTX");
        var buffer=new byte[3*layout.Stride];
        Vector2[] uv=[Vector2.Zero,Vector2.UnitX,Vector2.UnitY];
        for(int i=0;i<3;i++)
        {
            int o=i*layout.Stride;
            float[] pos=[uv[i].X,uv[i].Y,0,1, 0,0,1];
            System.Buffer.BlockCopy(pos,0,buffer,o,28);
            buffer[o+28]=255;buffer[o+29]=255;buffer[o+30]=255;buffer[o+31]=128;
            float[] tail=[uv[i].X,uv[i].Y,1,0,0,1];
            System.Buffer.BlockCopy(tail,0,buffer,o+32,24);
        }
        var config=shader.CreateShaderInputs();
        System.Buffer.BlockCopy(shader.MeshVarsDefault.Data,0,config.Data,0,config.Data.Length);
        config.SetUInt32(JenkHash.GenHash("DecalMode"),1);
        config.SetFloat(JenkHash.GenHash("AlphaScale"),1);
        config.SetFloat4(JenkHash.GenHash("DecalMasks"),new Vector4(1,0,0,0));
        var mesh=new Mesh{Name="original-three-row-mark",Shader=shader,ShaderInputs=config,
            VertexLayout=layout,VertexStride=layout.Stride,VertexCount=3,VertexData=buffer,Indices=[0,1,2],
            Topology=MeshTopology.TriangleList,DontCastShadows=true,Textures=[albedo,null,null]};
        mesh.SetShaderBucket(ShaderBucket.Decal1);
        mesh.UpdateVertexLayoutDependencies();mesh.UpdateBounds();
        return mesh;
    }

    [Fact]
    public void ExplicitPaletteValidatesRowsIndicesAndPreservesSourceBuffers()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>new AuthoredDecalPalette(0,3,Data,false));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new AuthoredDecalPalette(3,257,Data,false));
        Assert.Throws<ArgumentException>(()=>new AuthoredDecalPalette(3,3,Data[..^1],false));
        Assert.Throws<ArgumentException>(()=>new AuthoredDecalPalette(1,1,new byte[]{0,0,0,255},false));
        var palette=new AuthoredDecalPalette(3,3,Data,false);
        var mesh=Fixture(new DefaultShader());
        var old=(byte[])mesh.VertexData.Clone();
        var oldInput=(byte[])mesh.ShaderInputs.Data.Clone();
        var oldTex=mesh.Textures;
        Assert.Throws<ArgumentException>(()=>palette.CreateMeshVariant(mesh,[1,2]));
        Assert.Throws<ArgumentException>(()=>palette.CreateMeshVariant(mesh,[1,2,3]));
        var variant=palette.CreateMeshVariant(mesh,[0,1,2]);
        Assert.Equal(old,mesh.VertexData);
        Assert.Equal(oldInput,mesh.ShaderInputs.Data);
        Assert.Same(oldTex,mesh.Textures);
        Assert.NotSame(variant.VertexData,mesh.VertexData);Assert.NotSame(variant.ShaderInputs.Data,mesh.ShaderInputs.Data);
        Assert.Equal(1u,variant.ShaderInputs.GetUInt32(JenkHash.GenHash("ColourTintMode")));
        for(int i=0;i<3;i++)
        {
            int o=i*variant.VertexStride;
            Assert.Equal((byte)i,variant.VertexData[o+30]);Assert.Equal((byte)128,variant.VertexData[o+31]);
            Assert.Equal(old.AsSpan(o,28).ToArray(),variant.VertexData.AsSpan(o,28).ToArray());
            Assert.Equal(old.AsSpan(o+32,24).ToArray(),variant.VertexData.AsSpan(o+32,24).ToArray());
        }
        Assert.Same(mesh.Textures[0],variant.Textures[0]);
        var map=variant.Textures[4];
        Assert.Equal((ushort)256,map.Width);Assert.Equal((ushort)3,map.Height);
        Assert.Equal(new byte[]{0,0,255,255},map.Data[4..8]);
        // The dark color is explicit, not treated as a legacy sentinel.
        Assert.Equal(new byte[]{24,16,8,255},map.Data.AsSpan((256+1)*4,4).ToArray());
        Assert.Equal(new byte[]{255,255,255,255},map.Data[12..16]);
        Assert.Throws<ArgumentException>(()=>palette.CreateMeshVariant(variant,[0,1,2]));
        var malformed=mesh.Clone();malformed.VertexStride--;
        Assert.Throws<ArgumentException>(()=>palette.CreateMeshVariant(malformed,[0,1,2]));
    }

    [Fact]
    public void SelectRowIsPerEntityAndRejectsUndeclaredOrMixedMesh()
    {
        var palette=new AuthoredDecalPalette(3,3,Data,true);
        var mesh=Fixture(new DefaultShader());
        var variant=palette.CreateMeshVariant(mesh,[1,1,1]);
        Assert.Equal(TextureFormat.A8R8G8B8SRGB,variant.Textures[4].Format);
        var piece=new Piece(variant);
        var a=new Entity(piece);var b=new Entity(piece);
        palette.SelectRow(a,0);palette.SelectRow(b,2);
        Assert.Equal(1f/6,a.ColourTintValue);Assert.Equal(5f/6,b.ColourTintValue);
        palette.SelectRow(a,1);
        Assert.Equal(.5f,a.ColourTintValue);Assert.Equal(5f/6,b.ColourTintValue);
        Assert.Throws<ArgumentOutOfRangeException>(()=>palette.SelectRow(a,-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>palette.SelectRow(a,3));
        Assert.Equal(.5f,a.ColourTintValue);
        Assert.Throws<ArgumentException>(()=>palette.SelectRow(new Entity(new Piece(mesh)),0));
        var mixed=new Entity(new Piece("mixed",100,mesh,variant));
        Assert.Throws<ArgumentException>(()=>palette.SelectRow(mixed,1));
    }

    [Theory]
    [InlineData(false,1,false)]
    [InlineData(true,1,false)]
    [InlineData(false,255,false)]
    [InlineData(true,255,false)]
    [InlineData(false,1,true)]
    [InlineData(true,1,true)]
    public void Warp_ActualDefaultDeferredShadersSampleRowsPerEntity(bool srgb,int index,bool minimum)
    {
        const int size=32;
        using var device=new Device(DriverType.Warp);var ctx=device.ImmediateContext;
        var shader=new DefaultShader();
        byte[] colors=(byte[])Data.Clone();
        if(minimum){colors[16]=1;colors[17]=colors[18]=0;}
        byte[] data=colors;
        int columns=3;
        if(index==255)
        {
            columns=256;data=new byte[columns*3*4];Array.Fill(data,(byte)255);
            for(int row=0;row<3;row++)colors.AsSpan((row*3+1)*4,4).CopyTo(data.AsSpan((row*columns+index)*4,4));
        }
        var palette=new AuthoredDecalPalette(columns,3,data,srgb);
        var mesh=palette.CreateMeshVariant(Fixture(shader),[(byte)index,(byte)index,(byte)index]);
        var piece=new Piece(mesh);
        var entities=new[]{new Entity(piece),new Entity(piece),new Entity(piece)};
        for(int row=0;row<3;row++)palette.SelectRow(entities[row],row);
        var vs=shader.Deferred.Passes[0].VS;var ps=shader.Deferred.Passes[0].PS;
        vs.EnsureShader(device);ps.EnsureShader(device);
        shader.InstVars.Create(device);shader.MeshVars.Create(device);shader.SceneVars.Create(device);
        var states=new RenderStates(device);
        var albedo=new RenderableTexture();var tint=new RenderableTexture();
        albedo.Init(mesh.Textures[0]);albedo.Load(device);albedo.IsLoaded=true;albedo.Sampler=states.SSClampPoint;
        tint.Init(mesh.Textures[4]);tint.Load(device);tint.IsLoaded=true;tint.Sampler=states.SSClampPoint;
        Assert.NotNull(albedo.ShaderResourceView);Assert.NotNull(tint.ShaderResourceView);
        var renderable=new RenderableMesh{Mesh=mesh,ShaderConfig=mesh.ShaderConfig,TextureCount=5,Textures=[albedo,null,null,null,tint],BoneIndex=-1,AnimateUVWIndex=-1};
        using var vb=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.VertexBuffer,mesh.VertexData);
        using var ix=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.IndexBuffer,mesh.Indices);
        using var raster=new RasterizerState(device,new RasterizerStateDescription{CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
        var desc=new Texture2DDescription{Width=size,Height=size,ArraySize=1,MipLevels=1,Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
        var targets=Enumerable.Range(0,4).Select(_=>new Texture2D(device,desc)).ToArray();
        var views=targets.Select(x=>new RenderTargetView(device,x)).ToArray();
        desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
        using var staging=new Texture2D(device,desc);
        var fills=new[]{new SharpDX.Mathematics.Interop.RawColor4(.2f,.4f,.6f,1),
            new SharpDX.Mathematics.Interop.RawColor4(.25f,.5f,.75f,1),
            new SharpDX.Mathematics.Interop.RawColor4(.3f,.5f,.7f,1),
            new SharpDX.Mathematics.Interop.RawColor4(.4f,.6f,.8f,1)};
        try
        {
            ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
            ctx.InputAssembler.InputLayout=vs.GetInputLayout(device,mesh.VertexLayout);Assert.NotNull(ctx.InputAssembler.InputLayout);
            ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,mesh.VertexStride,0));ctx.InputAssembler.SetIndexBuffer(ix,Format.R16_UInt,0);
            byte[][] Read()
            {
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                var result=new byte[4][];
                for(int k=0;k<4;k++)
                {
                    ctx.CopyResource(targets[k],staging);
                    var map=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                    try{result[k]=new byte[size*size*4];for(int y=0;y<size;y++)Marshal.Copy(map.DataPointer+y*map.RowPitch,result[k],y*size*4,size*4);}
                    finally{ctx.UnmapSubresource(staging,0);}
                }
                return result;
            }
            for(int i=0;i<4;i++)ctx.ClearRenderTargetView(views[i],fills[i]);
            var background=Read();
            byte[][] Draw(Entity entity)
            {
                var inst=new RenderableMeshInst {Mesh=renderable,Inst=new RenderableInst
                {
                    EntityRef=entity,Piece=new RenderablePiece(),
                    WorldViewProjMatrix=Matrix4x4.CreateScale(2,2,1)*Matrix4x4.CreateTranslation(-1,-1,.75f),
                    WorldViewMatrix=Matrix4x4.Identity,WorldMatrix=Matrix4x4.Identity,RelInvMatrix=Matrix4x4.Identity
                }};
                Assert.True(shader.UpdateMeshVars(renderable));Assert.True(shader.UpdateInstVars(ref inst));
                Assert.Equal(17u,BitConverter.ToUInt32(shader.MeshVars.Data));
                vs.Begin(ctx);ps.Begin(ctx);
                ctx.OutputMerger.SetBlendState(states.GetBS(mesh.ShaderState.BlendState));
                ctx.OutputMerger.SetDepthStencilState(states.GetDS(mesh.ShaderState.DepthState));
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,views);
                for(int i=0;i<4;i++)ctx.ClearRenderTargetView(views[i],fills[i]);
                ctx.DrawIndexed(3,0,0);
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);ps.End(ctx);vs.End(ctx);
                return Read();
            }
            var a=Draw(entities[0]);var b=Draw(entities[1]);var c=Draw(entities[2]);var back=Draw(entities[0]);
            Assert.Equal(a[0],back[0]);
            float Decode(float x)=>!srgb?x:x<=.04045f?x/12.92f:MathF.Pow((x+.055f)/1.055f,2.4f);
            var images=new[]{a,b,c};int changed=0;
            for(int i=0;i<size*size;i++)
            {
                int o=i*4;
                bool covered=!a[0].AsSpan(o,4).SequenceEqual(background[0].AsSpan(o,4));
                if(covered)changed++;
                for(int row=0;row<3;row++)for(int k=0;k<3;k++)
                {
                    int expected=covered?(int)MathF.Round((background[0][o+k]*(127f/255))+Decode(colors[(row*3+1)*4+k]/255f)*128):background[0][o+k];
                    Assert.True(Math.Abs(images[row][0][o+k]-expected)<=1,$"Row {row}, pixel {i}, channel {k}: expected {expected}, got {images[row][0][o+k]}");
                }
            }
            Assert.Equal(312,changed);
            foreach(var image in images)for(int k=1;k<4;k++)Assert.Equal(background[k],image[k]);
            var outDir=Environment.GetEnvironmentVariable("VANTA_MULTIROW_QA_OUTPUT");
            if(!minimum&&!string.IsNullOrWhiteSpace(outDir)&&Directory.Exists(outDir))
                for(int row=0;row<3;row++)File.WriteAllBytes(Path.Combine(outDir,$"{(srgb?"srgb":"linear")}-{index}-row{row}.rgba"),images[row][0]);
        }
        finally
        {
            ctx.ClearState();albedo.Unload();tint.Unload();states.Dispose();
            foreach(var view in views)view.Dispose();foreach(var target in targets)target.Dispose();
            shader.InstVars.Dispose();shader.MeshVars.Dispose();shader.SceneVars.Dispose();vs.Dispose();ps.Dispose();
        }
    }
}
