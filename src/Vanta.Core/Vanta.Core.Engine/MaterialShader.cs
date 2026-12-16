using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class MaterialShader : MetaNode
{
	public string Name;

	public string Config;

	public ShaderBucket Bucket;

	public ShaderState State;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Config = reader.ReadString("@Config");
		Bucket = reader.ReadEnum("@Bucket", ShaderBucket.Solid);
		State.RasterState = reader.ReadEnum("@RasterState", ShaderState.Raster.Solid);
		State.BlendState = reader.ReadEnum("@BlendState", ShaderState.Blend.Default);
		State.DepthState = reader.ReadEnum("@DepthState", ShaderState.Depth.Enabled);
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Config", Config);
		writer.WriteEnum("@Bucket", in Bucket);
		writer.WriteEnum("@RasterState", in State.RasterState);
		writer.WriteEnum("@BlendState", in State.BlendState);
		writer.WriteEnum("@DepthState", in State.DepthState);
	}

	public override string ToString()
	{
		return $"{Name} : {Config} : {Bucket} : {State}";
	}
}
