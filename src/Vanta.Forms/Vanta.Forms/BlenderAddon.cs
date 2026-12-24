using System.IO;
using System.IO.Compression;

namespace Vanta.Forms;

/// <summary>The Blender add-on (tools/vanta_gta6_blender) carried inside the program.</summary>
public static class BlenderAddon
{
	/// <summary>Writes it the way Blender installs an add-on from a file: a folder with an __init__.py.</summary>
	public static void WriteZip(Stream target)
	{
		using var source = typeof(BlenderAddon).Assembly.GetManifestResourceStream("Blender.__init__.py")
			?? throw new FileNotFoundException("The Blender add-on is missing from this build.");
		using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
		using var entry = zip.CreateEntry("vanta_gta6_blender/__init__.py").Open();
		source.CopyTo(entry);
	}
}
