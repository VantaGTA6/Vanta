namespace Vanta.Core.Engine;

public class StreamingLevelInst : StreamingLevel<Game, StreamingCache, FileManager>
{
	public StreamingLevelInst(string name)
		: base((Game)null, name)
	{
	}

	protected override bool StreamingInit()
	{
		return true;
	}

	protected override void StreamingUpdate()
	{
	}
}
