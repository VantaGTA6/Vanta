using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Content;

[GeneratedCode("System.Resources.Tools.StronglyTypedResourceBuilder", "18.0.0.0")]
[DebuggerNonUserCode]
[CompilerGenerated]
internal class CoreContentResource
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
				resourceMan = new ResourceManager("Vanta.Core.Content.CoreContentResource", typeof(CoreContentResource).Assembly);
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

	internal static byte[] Entities_VantaLogo_cxex => (byte[])ResourceManager.GetObject("Entities/VantaLogo.cxex", resourceCulture);

	internal static byte[] Entities_TestCar_cxex => (byte[])ResourceManager.GetObject("Entities/TestCar.cxex", resourceCulture);

	internal static byte[] Entities_TestCar2_cxex => (byte[])ResourceManager.GetObject("Entities/TestCar2.cxex", resourceCulture);

	internal static byte[] Geometry_Hotdog_cxgx => (byte[])ResourceManager.GetObject("Geometry/Hotdog.cxgx", resourceCulture);

	internal static byte[] Geometry_Teapot_cxgx => (byte[])ResourceManager.GetObject("Geometry/Teapot.cxgx", resourceCulture);

	internal static byte[] Levels_Test_cxlx => (byte[])ResourceManager.GetObject("Levels/Test.cxlx", resourceCulture);

	internal static byte[] Materials_Cloud_cxmx => (byte[])ResourceManager.GetObject("Materials/Cloud.cxmx", resourceCulture);

	internal static byte[] Materials_Default_cxmx => (byte[])ResourceManager.GetObject("Materials/Default.cxmx", resourceCulture);

	internal static byte[] Materials_Refract_cxmx => (byte[])ResourceManager.GetObject("Materials/Refract.cxmx", resourceCulture);

	internal static byte[] Textures_Test_cxtg => (byte[])ResourceManager.GetObject("Textures/Test.cxtg", resourceCulture);

	internal CoreContentResource()
	{
	}
}
