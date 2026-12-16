using System.Text.RegularExpressions;

namespace Vanta.Forms.Controls.FCTB;

public class RuleDesc
{
	private Regex regex;

	public string pattern;

	public RegexOptions options;

	public Style style;

	public Regex Regex
	{
		get
		{
			if (regex == null)
			{
				regex = new Regex(pattern, SyntaxHighlighter.RegexCompiledOption | options);
			}
			return regex;
		}
	}
}
