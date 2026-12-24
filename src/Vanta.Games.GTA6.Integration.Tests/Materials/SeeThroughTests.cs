using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public sealed class SeeThroughTests
{
    static readonly JenkHash Masks = JenkHash.GenHash("DecalMasks"), Opacity = JenkHash.GenHash("AlphaScale");

    [Fact]
    public void Blended_meshes_move_after_the_sky_and_stay_visible_there()
    {
        var blended = new ShaderState(ShaderState.Raster.SolidDS, ShaderState.Blend.Default, ShaderState.Depth.DisableWrite);
        var window = Make("window", ShaderBucket.Alpha1, blended);
        var spectacles = Make("specsround_mr1_000/geom01", ShaderBucket.Alpha1, blended);
        var sunglasses = Make("shadesround_mr1_000/geom01", ShaderBucket.Alpha1, blended);
        var hair = Make("hair", ShaderBucket.Alpha1, ShaderState.Cutout);
        var body = Make("body", ShaderBucket.Solid, ShaderState.Solid);
        var piece = new Piece { Lods = [new PieceLod { Models = [new Model { Meshes = [window, spectacles, sunglasses, hair, body] }] }] };

        Assert.Equal(3, SeeThrough.DrawAfterSky(piece));

        Assert.All(new[] { window, spectacles, sunglasses }, m =>
        {
            Assert.Equal(ShaderBucket.Translucency, m.ShaderBucket);
            Assert.Equal(1f, m.ShaderInputs.GetFloat4(Masks).W); // zero makes the forward pass discard every pixel
        });
        Assert.Equal(ShaderBucket.Alpha1, hair.ShaderBucket);
        Assert.Equal(ShaderBucket.Solid, body.ShaderBucket);
        Assert.Equal(0.65f, window.ShaderInputs.GetFloat(Opacity));
        Assert.Equal(0.65f, sunglasses.ShaderInputs.GetFloat(Opacity));
        Assert.Equal(SeeThrough.ClearLensOpacity, spectacles.ShaderInputs.GetFloat(Opacity));
    }

    static Mesh Make(string name, ShaderBucket bucket, ShaderState state)
    {
        var shader = new DefaultShader();
        var inputs = shader.CreateShaderInputs();
        inputs.SetFloat(Opacity, 0.65f);
        inputs.SetFloat4(Masks, new Vector4(1, 1, 0, 0));
        return new Mesh { Name = name, Shader = shader, ShaderBucket = bucket, ShaderState = state, ShaderInputs = inputs };
    }
}
