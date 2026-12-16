using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Vanta.Core.Utilities;

public static class Clipboard
{
	private static uint UnicodeTextFormat = 13u;

	public static string GetText()
	{
		if (!IsClipboardFormatAvailable(UnicodeTextFormat))
		{
			return null;
		}
		if (!OpenClipboard())
		{
			return null;
		}
		try
		{
			nint clipboardData = GetClipboardData(UnicodeTextFormat);
			if (clipboardData == 0)
			{
				return null;
			}
			nint num = GlobalLock(clipboardData);
			if (num == 0)
			{
				return null;
			}
			try
			{
				int num2 = GlobalSize(clipboardData);
				byte[] array = new byte[num2];
				Marshal.Copy(num, array, 0, num2);
				return Encoding.Unicode.GetString(array, 0, Math.Max(0, num2 - 2));
			}
			finally
			{
				GlobalUnlock(num);
			}
		}
		finally
		{
			CloseClipboard();
		}
	}

	public static void SetText(string text)
	{
		if (string.IsNullOrEmpty(text) || !OpenClipboard())
		{
			return;
		}
		try
		{
			EmptyClipboard();
			byte[] bytes = Encoding.Unicode.GetBytes(text);
			nint num = Marshal.AllocHGlobal(bytes.Length + 2);
			if (num == 0)
			{
				return;
			}
			try
			{
				Marshal.Copy(bytes, 0, num, bytes.Length);
				Marshal.WriteInt16(num + bytes.Length, 0);
				SetClipboardData(UnicodeTextFormat, num);
				num = 0;
			}
			finally
			{
				if (num != 0)
				{
					Marshal.FreeHGlobal(num);
				}
			}
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static bool OpenClipboard()
	{
		for (int i = 0; i < 10; i++)
		{
			if (OpenClipboard(0))
			{
				return true;
			}
			Thread.Sleep(100);
		}
		return false;
	}

	[DllImport("User32.dll", SetLastError = true)]
	private static extern bool IsClipboardFormatAvailable(uint format);

	[DllImport("User32.dll", SetLastError = true)]
	private static extern nint GetClipboardData(uint uFormat);

	[DllImport("User32.dll", SetLastError = true)]
	private static extern nint SetClipboardData(uint uFormat, nint data);

	[DllImport("User32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint hWndNewOwner);

	[DllImport("User32.dll", SetLastError = true)]
	private static extern bool CloseClipboard();

	[DllImport("User32.dll", SetLastError = true)]
	private static extern bool EmptyClipboard();

	[DllImport("Kernel32.dll", SetLastError = true)]
	private static extern int GlobalSize(nint hMem);

	[DllImport("Kernel32.dll", SetLastError = true)]
	private static extern nint GlobalLock(nint hMem);

	[DllImport("Kernel32.dll", SetLastError = true)]
	private static extern bool GlobalUnlock(nint hMem);
}
