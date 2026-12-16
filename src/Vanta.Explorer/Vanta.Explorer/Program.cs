using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Forms.Explorer;

namespace Vanta.Explorer;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		if (Array.IndexOf(args, "--material-diagnostics") >= 0)
		{
			VantaDiagnostics.MaterialBenchmarkMode = Array.IndexOf(args, "--material-benchmark") >= 0;
			VantaDiagnostics.Start(EncodePng);
		}
		else
		{
			Vanta.Forms.GameFolderPrompt.EnsureGameFolders();
		}
		Application.Run(new ExploreForm());
	}

	private static byte[] EncodePng(VantaDiagnostics.Frame frame)
	{
		using var bitmap = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppRgb);
		var data = bitmap.LockBits(new Rectangle(0,0,frame.Width,frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
		try
		{
			for (int i=0;i<frame.Rgba.Length;i+=4)
				(frame.Rgba[i],frame.Rgba[i+2])=(frame.Rgba[i+2],frame.Rgba[i]);
			for (int y=0;y<frame.Height;y++)
				Marshal.Copy(frame.Rgba,y*frame.Width*4,data.Scan0+y*data.Stride,frame.Width*4);
		}
		finally { bitmap.UnlockBits(data); }
		using var stream = new MemoryStream();
		bitmap.Save(stream,ImageFormat.Png);
		return stream.ToArray();
	}
}
