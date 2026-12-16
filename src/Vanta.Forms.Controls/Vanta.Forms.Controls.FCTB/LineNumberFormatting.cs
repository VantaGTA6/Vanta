namespace Vanta.Forms.Controls.FCTB;

public abstract class LineNumberFormatting
{
	public abstract string FromLineNumberToString(int lineNumber);

	public abstract bool TryParseStringIntoLineNumber(string lineNumber, out int parsedLineNumber);
}
