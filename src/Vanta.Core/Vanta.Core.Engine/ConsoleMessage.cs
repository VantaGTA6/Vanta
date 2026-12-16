namespace Vanta.Core.Engine;

public struct ConsoleMessage(object source, string message)
{
	public object Source = source;

	public string Message = message;

	public override string ToString()
	{
		if (Source == null)
		{
			return Message;
		}
		return Source.ToString() + ": " + Message;
	}
}
