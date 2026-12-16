namespace Vanta.Core.Engine;

public struct InputKeyStroke
{
	public InputKeys Key;

	public InputKeys Modifier;

	public bool Pressed;

	public char Char;

	public InputKeyStroke(char c, InputKeys m)
	{
		Key = InputKeys.None;
		Modifier = m;
		Pressed = false;
		Char = c;
	}

	public InputKeyStroke(InputKeys k, InputKeys m, bool p)
	{
		Key = k;
		Modifier = m;
		Pressed = p;
		Char = '\0';
	}

	public override string ToString()
	{
		if (Char != '\0')
		{
			return Char.ToString();
		}
		return $"{Key} {(Pressed ? "Down" : "Up")}";
	}
}
