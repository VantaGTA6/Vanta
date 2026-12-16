using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta;

internal static class Program
{
	private static void LogCrash(string source, object ex)
	{
		try
		{
			File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "Vanta_Crash.log"),
				$"[{DateTime.Now:O}] [{source}] {ex}\r\n\r\n");
		}
		catch { }
	}

	[STAThread]
	private static void Main(string[] args)
	{
		AppDomain.CurrentDomain.UnhandledException += (_, e) => LogCrash("AppDomain", e.ExceptionObject);
		Application.ThreadException += (_, e) => LogCrash("UIThread", e.Exception);
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		if (Array.IndexOf(args, "--diagnostics") >= 0)
			VantaDiagnostics.Start(EncodePng);
		else
			Vanta.Forms.GameFolderPrompt.EnsureGameFolders();
		Application.Run(new MainForm());
	}

	private static byte[] EncodePng(VantaDiagnostics.Frame frame)
	{
		using var bitmap = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppRgb);
		var data = bitmap.LockBits(new Rectangle(0, 0, frame.Width, frame.Height),
			ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
		try
		{
			for (int i = 0; i < frame.Rgba.Length; i += 4)
				(frame.Rgba[i], frame.Rgba[i + 2]) = (frame.Rgba[i + 2], frame.Rgba[i]);
			int stride = frame.Width * 4;
			for (int y = 0; y < frame.Height; y++)
				Marshal.Copy(frame.Rgba, y * stride, data.Scan0 + y * data.Stride, stride);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		using var stream = new MemoryStream();
		bitmap.Save(stream, ImageFormat.Png);
		return stream.ToArray();
	}
}
