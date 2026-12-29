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
		var bench = VantaBench.ParseArguments(args);
		if (Array.IndexOf(args, "--diagnostics") >= 0)
			VantaDiagnostics.Start(EncodePng);
		else
			Vanta.Forms.SetupWizard.Run(args);
		if (bench == null)
		{
			Application.Run(new MainForm(Array.Find(args, a => a.EndsWith(".vanta-map.json", StringComparison.OrdinalIgnoreCase)),
				offerLostWork: Array.IndexOf(args, "--diagnostics") < 0));
			return;
		}

		// Benchmark: fixed client size, process-only setting overrides, exit when the report is written.
		Settings.Load();
		VantaBench.ApplySettingOverrides(bench);
		var form = new MainForm();
		int at = Array.IndexOf(args, "--bench-size");
		var size = at >= 0 && at + 1 < args.Length && args[at + 1].Split('x') is [var w, var h]
			&& int.TryParse(w, out int width) && int.TryParse(h, out int height)
			? new Size(Math.Clamp(width, 320, 7680), Math.Clamp(height, 240, 4320)) : new Size(1600, 900);
		form.StartPosition = FormStartPosition.Manual;
		form.Location = new Point(0, 0);
		form.ClientSize = size;
		VantaBench.Start(bench, EncodePng, code => form.BeginInvoke(() =>
		{
			Environment.ExitCode = code;
			form.Close();
		}));
		Application.Run(form);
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
