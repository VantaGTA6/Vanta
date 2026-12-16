namespace Vanta.Core.Engine;

public abstract class StreamingLevel<TGame, TCache, TFMan> : StreamingLevelBase where TGame : Game where TCache : StreamingCache where TFMan : FileManager
{
	public TGame Game;

	public TCache Cache;

	public TFMan FileManager;

	public StreamingLevel(TGame game, string name)
		: base(name)
	{
		Game = game;
	}

	public override Game GetGame()
	{
		return Game;
	}

	public override StreamingCache GetCache()
	{
		return Cache;
	}

	public override FileManager GetFileManager()
	{
		return FileManager;
	}
}
