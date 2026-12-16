using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Resources.Hotbar;

[GeneratedCode("System.Resources.Tools.StronglyTypedResourceBuilder", "18.0.0.0")]
[DebuggerNonUserCode]
[CompilerGenerated]
internal class HotbarResources
{
	private static ResourceManager resourceMan;

	private static CultureInfo resourceCulture;

	[EditorBrowsable(EditorBrowsableState.Advanced)]
	internal static ResourceManager ResourceManager
	{
		get
		{
			if (resourceMan == null)
			{
				resourceMan = new ResourceManager("Vanta.Core.Resources.Hotbar.HotbarResources", typeof(HotbarResources).Assembly);
			}
			return resourceMan;
		}
	}

	[EditorBrowsable(EditorBrowsableState.Advanced)]
	internal static CultureInfo Culture
	{
		get
		{
			return resourceCulture;
		}
		set
		{
			resourceCulture = value;
		}
	}

	internal static byte[] HotbarBox => (byte[])ResourceManager.GetObject("HotbarBox", resourceCulture);

	internal static byte[] HotbarCarNew => (byte[])ResourceManager.GetObject("HotbarCarNew", resourceCulture);

	internal static byte[] HotbarCarReset => (byte[])ResourceManager.GetObject("HotbarCarReset", resourceCulture);

	internal static byte[] HotbarCreate => (byte[])ResourceManager.GetObject("HotbarCreate", resourceCulture);

	internal static byte[] HotbarDelete => (byte[])ResourceManager.GetObject("HotbarDelete", resourceCulture);

	internal static byte[] HotbarDig => (byte[])ResourceManager.GetObject("HotbarDig", resourceCulture);

	internal static byte[] HotbarDraw => (byte[])ResourceManager.GetObject("HotbarDraw", resourceCulture);

	internal static byte[] HotbarHotdog => (byte[])ResourceManager.GetObject("HotbarHotdog", resourceCulture);

	internal static byte[] HotbarInteract => (byte[])ResourceManager.GetObject("HotbarInteract", resourceCulture);

	internal static byte[] HotbarJetpack => (byte[])ResourceManager.GetObject("HotbarJetpack", resourceCulture);

	internal static byte[] HotbarLight => (byte[])ResourceManager.GetObject("HotbarLight", resourceCulture);

	internal static byte[] HotbarMouse => (byte[])ResourceManager.GetObject("HotbarMouse", resourceCulture);

	internal HotbarResources()
	{
	}
}
