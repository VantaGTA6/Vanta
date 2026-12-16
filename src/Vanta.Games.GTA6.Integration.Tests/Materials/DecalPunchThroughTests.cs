using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.RPF9;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class DecalPunchThroughTests
{
    static Texture Bc1(ushort width, ushort height, ushort endpoint0, ushort endpoint1, uint selectors,
        TextureFormat format = TextureFormat.BC1)
    {
        byte[] data = new byte[((width + 3) / 4) * ((height + 3) / 4) * 8];
        for (int offset = 0; offset < data.Length; offset += 8)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset), endpoint0);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset + 2), endpoint1);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 4), selectors);
        }
        return Texture.Create("qa-mask", width, height, format, data, false, TextureSamplerPreset.PointClamp);
    }

    static Texture Bc3(ushort endpoint,byte opacity,bool masked,TextureFormat format)
    {
        var data=new byte[16];
        data[0]=opacity;data[1]=0;
        ulong selectors=0;
        if(masked)
            for(int i=0;i<16;i++)if((i%4)%2!=0)selectors|=1UL<<(i*3);
        for(int j=0;j<6;j++)data[2+j]=(byte)(selectors>>(j*8));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(8),endpoint);
        return Texture.Create("qa-fractional-mask",4,4,format,data,false,TextureSamplerPreset.PointClamp);
    }

    // Completely original fixture: one triangular terrain decal, an independently authored
    // effect and a caller-supplied compressed texture. Never loads game data or dumps.
    static Piece Build(Texture texture, uint[] colors = null, Texture normal = null, Gta6EmbeddedTexture palette = null)
    {
        var tmp = Directory.CreateTempSubdirectory("vanta-decal-fixture-");
        string json = Path.Combine(tmp.FullName, "shader_effects.json");
        var dbProperty = typeof(MaterialsIntegration).GetProperty(nameof(MaterialsIntegration.Db));
        var previous = MaterialsIntegration.Db;
        try
        {
            File.WriteAllText(json, """
                {"effects":[{"effect":"fixture_terrain_decal","database":0,
                "textures":[{"slot":0,"param":"12345678","var":"12345678","paramName":"diffusetex","array":false,"dim":1}, {"slot":1,"param":"87654321","var":"87654321","paramName":"bumptex","array":false,"dim":1}],
                "programs":{},"samplers":1,"constantBuffers":0,"constantMembers":0}]}
                """);
            new MaterialsIntegration { DumpsDir = tmp.FullName }.Register(null);
            uint effect = NameHash.Joaat("fixture_terrain_decal");
            var d = new Gta6DecodedDrawable { Name = "authored-paper-mark" };
            d.Geometries.Add(new Gta6DecodedGeometry
            {
                Name = "mark", RenderBucket = 4, GeomIndex = 0, LodIndex = 0, ShaderIndex = 0,
                Positions = new[] { new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(0,1,0) },
                Normals = Enumerable.Repeat(Vector3.UnitZ, 3).ToArray(),
                Uv0 = new[] { Vector2.Zero, Vector2.UnitX, Vector2.UnitY },
                Colors0 = colors ?? Enumerable.Repeat(uint.MaxValue, 3).ToArray(),
                Indices = new ushort[] { 0,1,2 }
            });
            d.ShaderRecords[0] = new ShaderRecord(0, effect, new[] { 0x12345678u, 0x87654321u, 0x2C8D7182u });
            d.ShaderEffects[0] = effect;
            d.ShaderSamplers[0] = new() { [0] = 1 };
            if (palette != null) { d.EmbeddedTextures[palette.Hash] = palette; d.ShaderSamplers[0][2] = palette.Hash; }
            uint dxgi = texture.Format switch { TextureFormat.BC1SRGB => 72u, TextureFormat.BC3 => 77u, TextureFormat.BC3SRGB => 78u, _ => 71u };
            var entries = new Dictionary<ulong, Rpf9FileEntry>
            {
                [1] = new() { TextureInfo = new EtpfTextureInfo {
                     Width = texture.Width, Height = texture.Height, FormatCode = dxgi << 3, W1 = dxgi << 3 } }
            };
            if (normal != null)
            {
                d.ShaderSamplers[0][1] = 2;
                entries[2] = new() { TextureInfo = new EtpfTextureInfo {
                    Width = normal.Width, Height = normal.Height, FormatCode = 83u << 3, W1 = 83u << 3 } };
            }
            return Gta6DrawableDecoder.BuildPiece(d, h => h == 1 ? texture : h == 2 ? normal : null, entries);
        }
        finally
        {
            dbProperty.SetValue(null, previous);
            File.Delete(json);
            Directory.Delete(tmp.FullName, false);
        }
    }

    [Theory]
    [InlineData(TextureFormat.BC1)]
    [InlineData(TextureFormat.BC1SRGB)]
    public void Dxt1WithMixedBinaryCoverageSurvivesDecalClassification(TextureFormat format)
    {
        var t = Bc1(4, 4, 0, 0xf800, 0xddddddddu, format);
        var p = Build(t);
        Assert.NotNull(p);
        var mesh = Assert.Single(p.AllModels.SelectMany(m => m.Meshes));
        Assert.Equal(ShaderBucket.Decal1, mesh.ShaderBucket);
        Assert.Equal(ShaderState.Depth.DisableWrite, mesh.ShaderState.DepthState);
        Assert.True(mesh.DontCastShadows);
        Assert.Same(t, mesh.Textures[0]);
        for (int i = 0; i < mesh.VertexCount; i++) Assert.Equal(255, mesh.VertexData[i * mesh.VertexStride + 31]);
    }

    [Fact]
    public void AuthoredCompactPalette_PreservesVertexOpacityAndSafeFallback()
    {
        var palette = new Gta6EmbeddedTexture(42, 3, 1, new byte[]
        {
            0, 0, 0, 255,      // existing sentinel behavior, not an authored black tint
            64, 128, 192, 17,  // palette alpha must not replace the vertex's fade
            10, 30, 50, 255
        });
        var t = Bc1(4, 4, 0, 0xf800, 0xddddddddu);
        var mesh = Assert.Single(Build(t, new[] { 0x7f010000u, 0x40000000u, 0xff050000u },
            palette: palette).AllModels.SelectMany(m => m.Meshes));
        var expected = new[] { 0x7f01ffffu, 0x4000ffffu, 0xff05ffffu };
        for (int i = 0; i < 3; i++)
            Assert.Equal(expected[i], BinaryPrimitives.ReadUInt32LittleEndian(mesh.VertexData.AsSpan(i * mesh.VertexStride + 28,4)));
        Assert.Same(t,mesh.Textures[0]);
        Assert.Equal((ushort)256,mesh.Textures[4].Width);
        Assert.Equal((ushort)1,mesh.Textures[4].Height);
        Assert.Equal(new byte[] {192,128,64,255},mesh.Textures[4].Data[4..8]);
        Assert.Equal(new byte[] {255,255,255,255},mesh.Textures[4].Data[..4]);
        Assert.Equal(new byte[] {255,255,255,255},mesh.Textures[4].Data[20..24]);
        Assert.Equal(ShaderBucket.Decal1,mesh.ShaderBucket);
        Assert.Equal(ShaderState.Depth.DisableWrite,mesh.ShaderState.DepthState);
    }
    [Fact]
    public void MissingMalformedAndWidePaletteDoNotAcquireCompactDecalTintMap()
    {
        var t=Bc1(4,4,0xffff,0,0);
        var colors=Enumerable.Repeat(0x80010000u,3).ToArray();
        var controls=new Gta6EmbeddedTexture[]{
            null, new(42,3,1,new byte[8]),
            new(42,2,1,new byte[12]),
            new(42,2,2,new byte[16]),
            new(42,257,1,new byte[257*4])
        };
        foreach(var palette in controls)
        {
            var mesh=Assert.Single(Build(t,colors,palette:palette).AllModels.SelectMany(m=>m.Meshes));
            Assert.True(mesh.Textures.Length<=4 || mesh.Textures[4]==null);
            Assert.Same(t,mesh.Textures[0]);
            for(int i=0;i<mesh.VertexCount;i++)Assert.Equal(128,mesh.VertexData[i*mesh.VertexStride+31]);
        }
    }

    [Fact]
    public void OpaqueInvisiblePaddedAndInvalidDxt1KeepConservativeSuppression()
    {
        Assert.Null(Build(Bc1(4, 4, 0xf800, 0, uint.MaxValue))); // selector 3 is opaque in four-color mode
        Assert.Null(Build(Bc1(4, 4, 0, 0xf800, 0x55555555))); // no transparent selectors
        Assert.Null(Build(Bc1(4, 4, 0, 0xf800, uint.MaxValue))); // entirely transparent
        Assert.Null(Build(Bc1(1, 1, 0, 0xf800, 0xfffffffdu))); // transparency exists only in padded block texels
        var truncated = Bc1(8, 4, 0, 0xf800, 0xddddddddu);
        truncated.Data = truncated.Data[..8];
        Assert.Null(Build(truncated));
        var missing = Bc1(4, 4, 0, 0xf800, 0xddddddddu);
        missing.Data = null;
        Assert.Null(Build(missing));
        var missingMip = Bc1(4, 4, 0, 0xf800, 0xddddddddu);
        missingMip.MipLevels = 2;
        Assert.Null(Build(missingMip));
        missingMip.Data = missingMip.Data.Concat(new byte[8]).ToArray();
        Assert.NotNull(Build(missingMip));
        var mipOnlyAlpha = Bc1(4, 4, 0, 0xf800, 0x55555555);
        mipOnlyAlpha.MipLevels = 2;
        mipOnlyAlpha.Data = mipOnlyAlpha.Data.Concat(Bc1(2, 2, 0, 0xf800, 0xddddddddu).Data).ToArray();
        Assert.Null(Build(mipOnlyAlpha));
        var acrossBlocks = Bc1(8, 4, 0, 0xf800, uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(acrossBlocks.Data.AsSpan(12), 0x55555555);
        Assert.NotNull(Build(acrossBlocks));
        // Existing intentional fade on an opaque texture remains eligible.
        Assert.NotNull(Build(Bc1(4, 4, 0xf800, 0, 0), new[] { 0xffffffffu, 0x80ffffffu, 0xffffffu }));
    }

    [Fact]
    public void WARP_ComposesRetainedMaskOverReceiverWithExistingDecalState()
    {
        var t = Bc1(4, 4, 0, 0xf800, 0xddddddddu);
        var p = Build(t);
        Assert.NotNull(p);
        var mesh = Assert.Single(p.AllModels.SelectMany(m => m.Meshes));
        using var device = new Device(DriverType.Warp);
        var ctx = device.ImmediateContext;
        var states = new RenderStates(device);
        var gpu = new RenderableTexture();
        gpu.Init(mesh.Textures[0]); gpu.Load(device);
        Assert.NotNull(gpu.ShaderResourceView);
        try
        {
            var compile = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.NonPublic|BindingFlags.Static);
            byte[] Compile(string source, string profile) => (byte[])compile.Invoke(null, new object[]{source,"AuthoredDecalCoverage",profile});
            using var vs = new VertexShader(device, Compile("""
                struct Out {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
                Out Main(uint i:SV_VertexID) {Out o; o.uv=float2(i==2?2:0,i==1?2:0);
                o.p=float4(o.uv.x*2-1,1-o.uv.y*2,.75,1);return o;}
                ""","vs_4_0"));
            using var ps = new PixelShader(device, Compile("""
                Texture2D<float4> T:register(t0);SamplerState S:register(s0);
                float4 Main(float4 p:SV_POSITION,float2 uv:TEXCOORD0):SV_Target{return T.SampleLevel(S,uv,0);}
                """, "ps_4_0"));
            const int size = 16;
            var colorDescription = new Texture2DDescription { Width=size, Height=size, ArraySize=1,
                MipLevels=1, Format=Format.R8G8B8A8_UNorm, SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.RenderTarget, Usage=ResourceUsage.Default };
            using var color = new Texture2D(device,colorDescription);
            using var target = new RenderTargetView(device,color);
            colorDescription.BindFlags=BindFlags.None; colorDescription.Usage=ResourceUsage.Staging;
            colorDescription.CpuAccessFlags=CpuAccessFlags.Read;
            using var readback = new Texture2D(device,colorDescription);
            var depthDescription=new Texture2DDescription { Width=size, Height=size, ArraySize=1, MipLevels=1,
                Format=Format.R32_Typeless, SampleDescription=new SampleDescription(1,0),
                BindFlags=BindFlags.DepthStencil, Usage=ResourceUsage.Default };
            using var depth = new Texture2D(device,depthDescription);
            using var dsv = new DepthStencilView(device,depth,new DepthStencilViewDescription {
                Format=Format.D32_Float,Dimension=DepthStencilViewDimension.Texture2D });
            depthDescription.BindFlags=BindFlags.None;depthDescription.Usage=ResourceUsage.Staging;
            depthDescription.CpuAccessFlags=CpuAccessFlags.Read;
            using var depthReadback = new Texture2D(device,depthDescription);
            using var raster = new RasterizerState(device,new RasterizerStateDescription {
                CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true });
            ctx.Rasterizer.State = raster; ctx.Rasterizer.SetViewport(0,0,size,size);
            ctx.InputAssembler.PrimitiveTopology = PrimitiveTopology.TriangleList;
            ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
            ctx.PixelShader.SetShaderResource(0,gpu.ShaderResourceView);ctx.PixelShader.SetSampler(0,states.SSClampPoint);
            ctx.OutputMerger.SetRenderTargets(dsv,target);
            ctx.OutputMerger.SetBlendState(states.GetBS(mesh.ShaderState.BlendState));
            ctx.OutputMerger.SetDepthStencilState(states.GetDS(mesh.ShaderState.DepthState));
            ctx.ClearDepthStencilView(dsv,DepthStencilClearFlags.Depth,.5f,0);
            ctx.ClearRenderTargetView(target,new SharpDX.Mathematics.Interop.RawColor4(0,1,0,1));
            byte[] ReadColor()
            {
                ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                ctx.CopyResource(color,readback);
                var pixels=ctx.MapSubresource(readback,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                try
                {
                    var data = new byte[size*size*4];
                    for(int y=0;y<size;y++) Marshal.Copy(pixels.DataPointer+y*pixels.RowPitch,data,y*size*4,size*4);
                    return data;
                }
                finally { ctx.UnmapSubresource(readback,0); }
            }
            var before = ReadColor(); // exactly the receiver-only result when a decal is omitted
            ctx.OutputMerger.SetRenderTargets(dsv,target);
            ctx.Draw(3,0);
            var after = ReadColor();
            ctx.CopyResource(depth,depthReadback);
            var depths=ctx.MapSubresource(depthReadback,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
            int visible=0, holes=0;
            try
            {
                for(int y=0;y<size;y++) for(int x=0;x<size;x++)
                {
                    bool red=(x/4)%2==0;
                    int rgba=BitConverter.ToInt32(after,(y*size+x)*4);
                    Assert.Equal(unchecked((int)0xff00ff00),BitConverter.ToInt32(before,(y*size+x)*4));
                    Assert.Equal(red?unchecked((int)0xff0000ff):unchecked((int)0xff00ff00),rgba);
                    Assert.Equal(.5f,BitConverter.Int32BitsToSingle(Marshal.ReadInt32(depths.DataPointer+y*depths.RowPitch+x*4)),5);
                    if(red) visible++; else holes++;
                }
            }
            finally { ctx.UnmapSubresource(depthReadback,0); }
            Assert.Equal(128,visible);Assert.Equal(128,holes);
            if (Environment.GetEnvironmentVariable("VANTA_DECAL_QA_OUTPUT") is {Length: >0} output)
            {
                Directory.CreateDirectory(output);
                File.WriteAllBytes(Path.Combine(output,"receiver-only.rgba"), before);
                File.WriteAllBytes(Path.Combine(output,"retained-decal.rgba"), after);
                File.WriteAllText(Path.Combine(output,"pixel-metrics.txt"),
                    $"Size={size}x{size}; changed={visible}; unchanged={holes}; depth=.5 for all pixels");
            }
        }
        finally
        {
            ctx.ClearState();gpu.Unload();states.Dispose();
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WARP_ProductDeferredShaderPreservesReceiverNormalAndMaterial(bool withNormal)
    {
        var t = Bc1(4, 4, 0, 0xf800, 0xddddddddu);
        var data = new byte[4*4*16];
        for(int i=0;i<data.Length;i+=16){ data[i]=192;data[i+1]=192;data[i+8]=128;data[i+9]=128; }
        var normal = withNormal ? Texture.Create("authored-bent-normal",16,16,TextureFormat.BC5,data,false,TextureSamplerPreset.PointClamp) : null;
        var mesh = Assert.Single(Build(t,normal:normal).AllModels.SelectMany(m => m.Meshes));
        using var device = new Device(DriverType.Warp);
        var ctx = device.ImmediateContext;
        var states = new RenderStates(device);
        var gpu = new RenderableTexture();
        gpu.Init(mesh.Textures[0]); gpu.Load(device);
        Assert.NotNull(gpu.ShaderResourceView);
        var normalGpu=new RenderableTexture();
        if(withNormal){ Assert.Same(normal,mesh.Textures[1]);normalGpu.Init(normal);normalGpu.Load(device);Assert.NotNull(normalGpu.ShaderResourceView); }
        try
        {
            var compile = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.NonPublic|BindingFlags.Static);
            byte[] vsCode = (byte[])compile.Invoke(null,new object[]{"""
                struct O{float4 p:SV_POSITION;float3 n:NORMAL0;float4 c:COLOR0;float2 uv:TEXCOORD0;
                float4 t:TEXCOORD1;float3 b:TEXCOORD2;float4 d:TEXCOORD3;float4 w:TEXCOORD4;};
                O Main(uint id:SV_VertexID){O o;float2 uv=float2(id==2?2:0,id==1?2:0);
                o.p=float4(uv.x*2-1,1-uv.y*2,.75,1);o.n=float3(0,0,1);o.c=float4(1,1,1,1);
                o.uv=uv;o.t=float4(1,0,0,1);o.b=float3(0,1,0);o.d=float4(0,0,1,1);o.w=float4(uv,1,1);return o;}
                ""","AuthoredDeferredDecal","vs_4_0"});
            using var vs = new VertexShader(device,vsCode);
            using var ps = new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSD").Bytecode);
            var words = (byte[])mesh.ShaderInputs.Data.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(words,withNormal?3u:1u); // uploaded albedo slot bit
            using var meshBuffer=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,words);
            using var scene=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,new float[52]);
            using var inst=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,new uint[92]);
            using var raster=new RasterizerState(device,new RasterizerStateDescription {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            const int size=16;
            var desc=new Texture2DDescription {Width=size,Height=size,ArraySize=1,MipLevels=1,
                Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
            var targets=Enumerable.Range(0,4).Select(_=>new Texture2D(device,desc)).ToArray();
            var views=targets.Select(x=>new RenderTargetView(device,x)).ToArray();
            desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            try
            {
                ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
                ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
                ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
                ctx.PixelShader.SetConstantBuffer(0,inst);ctx.PixelShader.SetConstantBuffer(3,scene);ctx.PixelShader.SetConstantBuffer(4,meshBuffer);
                                ctx.PixelShader.SetSampler(0,states.SSClampPoint);ctx.PixelShader.SetShaderResource(0,gpu.ShaderResourceView);
                if(withNormal){ctx.PixelShader.SetSampler(1,states.SSClampPoint);ctx.PixelShader.SetShaderResource(1,normalGpu.ShaderResourceView);}
                ctx.OutputMerger.SetBlendState(states.GetBS(mesh.ShaderState.BlendState));
                ctx.OutputMerger.SetDepthStencilState(states.GetDS(mesh.ShaderState.DepthState));
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null, views);
                var fills=new[] { new SharpDX.Mathematics.Interop.RawColor4(0,1,0,1),
                    new SharpDX.Mathematics.Interop.RawColor4(.25f,.75f,.5f,1),
                    new SharpDX.Mathematics.Interop.RawColor4(.4f,.6f,.8f,1),
                    new SharpDX.Mathematics.Interop.RawColor4(.3f,.2f,.1f,1) };
                for(int i=0;i<4;i++)ctx.ClearRenderTargetView(views[i],fills[i]);
                byte[][] Read()
                {
                    ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                    var colors=new byte[4][];
                    for(int k=0;k<4;k++){
                        ctx.CopyResource(targets[k],staging);
                        var bits=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                        try{
                            colors[k]=new byte[size*size*4];
                            for(int y=0;y<size;y++)Marshal.Copy(bits.DataPointer+y*bits.RowPitch,colors[k],y*size*4,size*4);
                        }finally{ctx.UnmapSubresource(staging,0);}
                    }
                    return colors;
                }
                var before=Read();
                ctx.OutputMerger.SetRenderTargets((DepthStencilView)null, views);
                ctx.Draw(3,0);
                var after=Read();
                int same=0, changed=0;
                foreach(int k in Enumerable.Range(0,4))
                {
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                    {
                        int off=(y*size+x)*4;
                        bool isHole=(x/4)%2!=0;
                        if(k==0 && !isHole)
                        {
                            Assert.Equal(unchecked((int)0xff0000ff),BitConverter.ToInt32(after[0],off));changed++;
                        }
                        else if(k==1 && withNormal && !isHole)
                        {
                            Assert.InRange(after[k][off],190,194);
                            Assert.InRange(after[k][off+1],127,129);
                            Assert.InRange(after[k][off+2],235,241);
                            changed++;
                        }
                        else
                        {
                            bool equals=before[k].AsSpan(off,4).SequenceEqual(after[k].AsSpan(off,4));
                            Assert.True(equals,$"MRT {k} ({x},{y}) before={Convert.ToHexString(before[k].AsSpan(off,4))} after={Convert.ToHexString(after[k].AsSpan(off,4))}");
                            same++;
                        }
                    }
                }
                Assert.Equal(withNormal?256:128,changed);Assert.Equal(withNormal?768:896,same);
            }
            finally
            {
                ctx.ClearState();foreach(var v in views)v.Dispose();foreach(var t0 in targets)t0.Dispose();
            }
        }
        finally{ctx.ClearState();gpu.Unload();if(withNormal)normalGpu.Unload();states.Dispose();}
    }
    [Theory]
    [InlineData(1, false, 64,128,192, false, 0xffff, 128, 255)]
    [InlineData(1, true, 64,128,192, false, 0xffff, 128, 255)]
    [InlineData(0, true, 255,255,255, false, 0xffff, 128, 255)]
    [InlineData(255, true, 255,255,255, false, 0xffff, 128, 255)]
    [InlineData(1, true, 64,128,192, false, 0xbc09, 64, 255)]
    [InlineData(1, true, 64,128,192, true, 0xbc09, 64, 255)]
    [InlineData(1, true, 64,128,192, false, 0xbc09, 192, 255)]
    [InlineData(1, true, 64,128,192, true, 0xbc09, 192, 255)]
    [InlineData(1, true, 64,128,192, false, 0xbc09, 64, 127)]
    [InlineData(1, true, 64,128,192, true, 0xbc09, 64, 127)]
    [InlineData(1, true, 64,128,192, false, 0xbc09, 192, 127)]
    [InlineData(1, true, 64,128,192, true, 0xbc09, 192, 127)]
    public void WARP_ActualDecalVertexAndPixelShadersUseAuthoredPaletteTint(int index,bool masked,int red,int green,int blue,bool srgb,int endpoint,int fade,int opacity)
    {
        var format=opacity==255?(srgb?TextureFormat.BC1SRGB:TextureFormat.BC1):(srgb?TextureFormat.BC3SRGB:TextureFormat.BC3);
        var tex=opacity==255
            ? (masked?Bc1(4,4,0,(ushort)endpoint,0xddddddddu,format):Bc1(4,4,(ushort)endpoint,0,0,format))
            : Bc3((ushort)endpoint,(byte)opacity,masked,format);
        var palette=new Gta6EmbeddedTexture(42,2,1,new byte[] {0,0,0,255, 64,128,192,17});
        var vertices=Enumerable.Repeat(((uint)fade<<24)|((uint)index<<16),3).ToArray();
        var untinted=Assert.Single(Build(tex,vertices).AllModels.SelectMany(m=>m.Meshes));
        var tinted=Assert.Single(Build(tex,vertices,palette:palette).AllModels.SelectMany(m=>m.Meshes));
        Assert.Equal(56,untinted.VertexStride);
        Assert.Equal(56,tinted.VertexStride);
        using var device=new Device(DriverType.Warp);
        var ctx=device.ImmediateContext;
        var states=new RenderStates(device);
        var gpu=new RenderableTexture();gpu.Init(tex);gpu.Load(device);
        try
        {
            Assert.NotNull(gpu.ShaderResourceView);
            const int size=32;
            var vsCode=CoreShaders.GetCode<ShaderCodeVS>("DefaultVSD").Bytecode;
            using var vs=new VertexShader(device,vsCode);
            using var ps=new PixelShader(device,CoreShaders.GetCode<ShaderCodePS>("DefaultPSD").Bytecode);
            using var layout=new InputLayout(device,vsCode,new[]{
                new InputElement("POSITION",0,Format.R32G32B32A32_Float,0,0),
                new InputElement("NORMAL",0,Format.R32G32B32_Float,16,0),
                new InputElement("COLOR",0,Format.R8G8B8A8_UNorm,28,0),
                new InputElement("TEXCOORD",0,Format.R32G32_Float,32,0),
                new InputElement("TANGENT",0,Format.R32G32B32A32_Float,40,0)});
            var inst=new float[92];
            for(int m=0;m<4;m++)for(int j=0;j<4;j++)inst[m*16+j*5]=1;
            inst[64]=inst[69]=inst[74]=1;inst[79]=.5f;
            inst[0]=inst[5]=2;inst[12]=inst[13]=-1;inst[14]=.75f;
            using var ib=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,inst);
            using var scene=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,new uint[64]);
            using var raster=new RasterizerState(device,new RasterizerStateDescription {CullMode=CullMode.None,FillMode=FillMode.Solid,IsDepthClipEnabled=true});
            var desc=new Texture2DDescription {Width=size,Height=size,ArraySize=1,MipLevels=1,
                Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),BindFlags=BindFlags.RenderTarget,Usage=ResourceUsage.Default};
            var targets=Enumerable.Range(0,4).Select(_=>new Texture2D(device,desc)).ToArray();
            var views=targets.Select(x=>new RenderTargetView(device,x)).ToArray();
            desc.BindFlags=BindFlags.None;desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
            using var staging=new Texture2D(device,desc);
            try
            {
                ctx.Rasterizer.State=raster;ctx.Rasterizer.SetViewport(0,0,size,size);
                ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;ctx.InputAssembler.InputLayout=layout;
                ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);
                ctx.VertexShader.SetConstantBuffer(0,ib);ctx.VertexShader.SetConstantBuffer(3,scene);
                ctx.PixelShader.SetConstantBuffer(0,ib);ctx.PixelShader.SetConstantBuffer(3,scene);
                ctx.PixelShader.SetSampler(0,states.SSClampPoint);ctx.PixelShader.SetShaderResource(0,gpu.ShaderResourceView);
                byte[][] Draw(Mesh mesh)
                {
                    using var vb=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.VertexBuffer,mesh.VertexData);
                    using var ix=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.IndexBuffer,mesh.Indices);
                    ctx.InputAssembler.SetVertexBuffers(0,new VertexBufferBinding(vb,mesh.VertexStride,0));ctx.InputAssembler.SetIndexBuffer(ix,Format.R16_UInt,0);
                    var words=(byte[])mesh.ShaderInputs.Data.Clone();
                    var tintGpu=new RenderableTexture();
                    if(mesh.Textures.Length>4 && mesh.Textures[4]!=null){tintGpu.Init(mesh.Textures[4]);tintGpu.Load(device);Assert.NotNull(tintGpu.ShaderResourceView);}
                    ctx.VertexShader.SetShaderResource(5,tintGpu.ShaderResourceView);ctx.VertexShader.SetSampler(5,states.SSClampPoint);
                    ctx.PixelShader.SetShaderResource(5,tintGpu.ShaderResourceView);ctx.PixelShader.SetSampler(5,states.SSClampPoint);
                    BinaryPrimitives.WriteUInt32LittleEndian(words,tintGpu.ShaderResourceView!=null?17u:1u);
                    using var cb=SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,words);
                    ctx.VertexShader.SetConstantBuffer(4,cb);ctx.PixelShader.SetConstantBuffer(4,cb);
                    ctx.OutputMerger.SetBlendState(states.GetBS(mesh.ShaderState.BlendState));
                    ctx.OutputMerger.SetDepthStencilState(states.GetDS(mesh.ShaderState.DepthState));
                    ctx.OutputMerger.SetRenderTargets((DepthStencilView)null,views);
                    var fills=new[]{new SharpDX.Mathematics.Interop.RawColor4(0,0,0,1),
                        new SharpDX.Mathematics.Interop.RawColor4(.2f,.4f,.6f,1),
                        new SharpDX.Mathematics.Interop.RawColor4(.3f,.5f,.7f,1),
                        new SharpDX.Mathematics.Interop.RawColor4(.4f,.6f,.8f,1)};
                    for(int k=0;k<4;k++)ctx.ClearRenderTargetView(views[k],fills[k]);
                    ctx.DrawIndexed(mesh.Indices.Length,0,0);
                    ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
                    var colors=new byte[4][];
                    for(int k=0;k<4;k++)
                    {
                        ctx.CopyResource(targets[k],staging);
                        var bits=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                        try{
                            colors[k]=new byte[size*size*4];
                            for(int y=0;y<size;y++)Marshal.Copy(bits.DataPointer+y*bits.RowPitch,colors[k],y*size*4,size*4);
                        }finally{ctx.UnmapSubresource(staging,0);}
                    }
                    ctx.VertexShader.SetShaderResource(5,null);ctx.PixelShader.SetShaderResource(5,null);tintGpu.Unload();
                    return colors;
                }
                var a=Draw(untinted);var b=Draw(tinted);
                // BC1 endpoint decompression followed by SRV transfer (where declared),
                // linear RGB tint, then independent vertex alpha composition over black.
                float Component(int bits,int width)
                {
                    int expanded=width==5?(bits<<3)|(bits>>2):(bits<<2)|(bits>>4);
                    float v=expanded/255f;
                    return srgb?(v<=.04045f?v/12.92f:MathF.Pow((v+.055f)/1.055f,2.4f)):v;
                }
                var albedo=new[] {Component((endpoint>>11)&31,5),Component((endpoint>>5)&63,6),Component(endpoint&31,5)};
                var tintCoefficients=new[] {red/255f,green/255f,blue/255f};
                int count=0;
                for(int off=0;off<a[0].Length;off+=4)
                {
                    // Actual DefaultVSD/PSD split, vertex fade and existing alpha blend.
                    bool covered=a[0][off]>1;
                    if(!covered){Assert.True(a[0].AsSpan(off,4).SequenceEqual(b[0].AsSpan(off,4)));continue;}
                    count++;
                    for(int channel=0;channel<3;channel++)
                    {
                        var expected=albedo[channel]*fade*opacity/255f;
                        Assert.True(Math.Abs(a[0][off+channel]-expected)<=1.5f,
                            $"albedo {format}/{endpoint:X4} fade={fade} channel={channel}: observed={a[0][off+channel]}, expected={expected}");
                        Assert.True(Math.Abs(b[0][off+channel]-expected*tintCoefficients[channel])<=1.5f,
                            $"tint {format}/{endpoint:X4} fade={fade} channel={channel}: observed={b[0][off+channel]}, expected={expected*tintCoefficients[channel]}");
                    }
                    var message=$"rgba baseline={Convert.ToHexString(a[0].AsSpan(off,4))} tint={Convert.ToHexString(b[0].AsSpan(off,4))}";
                    Assert.True(Math.Abs(b[0][off]-(a[0][off]*red/255f))<=2,message);
                    Assert.True(Math.Abs(b[0][off+1]-(a[0][off+1]*green/255f))<=2,message);
                    Assert.True(Math.Abs(b[0][off+2]-(a[0][off+2]*blue/255f))<=2,message);
                    Assert.Equal(a[0][off+3],b[0][off+3]);
                }
                Assert.InRange(count,masked?280:400,masked?350:600);
                for(int k=1;k<4;k++)Assert.True(a[k].SequenceEqual(b[k]));
                if(Environment.GetEnvironmentVariable("VANTA_DECAL_TONE_OUTPUT") is {Length: >0} output)
                {
                    Directory.CreateDirectory(output);
                    var stem= $"index{index}-masked{masked}"+(endpoint==0xffff?"":$"-{format}-fade{fade}")+(opacity==255?"":$"-alpha{opacity}");
                    File.WriteAllBytes(Path.Combine(output,stem+"-untinted.rgba"),a[0]);
                    File.WriteAllBytes(Path.Combine(output,stem+"-tint.rgba"),b[0]);
                    int pixel=Enumerable.Range(0,size*size).First(i=>a[0][i*4]>1)*4;
                    Assert.True(pixel>=0);
                    File.WriteAllText(Path.Combine(output,stem+"-metrics.txt"),
                        $"size={size}x{size}; covered={count}; baseline={Convert.ToHexString(a[0].AsSpan(pixel,4))}; tint={Convert.ToHexString(b[0].AsSpan(pixel,4))}; unchanged other MRTs");
                }
            }
            finally{ctx.ClearState();foreach(var v in views)v.Dispose();foreach(var t0 in targets)t0.Dispose();}
        }
        finally{ctx.ClearState();gpu.Unload();states.Dispose();}
    }
}
