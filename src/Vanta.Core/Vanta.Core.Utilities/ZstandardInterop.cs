using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Vanta.Core.Utilities;

internal static class ZstandardInterop
{
	[StructLayout(LayoutKind.Sequential)]
	public class Buffer
	{
		public nint Data = IntPtr.Zero;

		public nuint Size = UIntPtr.Zero;

		public nuint Position = UIntPtr.Zero;
	}

	[Flags]
	private enum LoadLibraryFlags : uint
	{
		DONT_RESOLVE_DLL_REFERENCES = 1u,
		LOAD_IGNORE_CODE_AUTHZ_LEVEL = 0x10u,
		LOAD_LIBRARY_AS_DATAFILE = 2u,
		LOAD_LIBRARY_AS_DATAFILE_EXCLUSIVE = 0x40u,
		LOAD_LIBRARY_AS_IMAGE_RESOURCE = 0x20u,
		LOAD_LIBRARY_SEARCH_APPLICATION_DIR = 0x200u,
		LOAD_LIBRARY_SEARCH_DEFAULT_DIRS = 0x1000u,
		LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR = 0x100u,
		LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x800u,
		LOAD_LIBRARY_SEARCH_USER_DIRS = 0x400u,
		LOAD_WITH_ALTERED_SEARCH_PATH = 8u
	}

	static ZstandardInterop()
	{
		if (Environment.OSVersion.Platform == PlatformID.Win32NT)
		{
			LoadLibraryEx(Path.Combine(Path.GetDirectoryName(typeof(ZstandardInterop).Assembly.Location), "libzstd.dll"), IntPtr.Zero, LoadLibraryFlags.LOAD_LIBRARY_SEARCH_APPLICATION_DIR);
		}
	}

	public static void ThrowIfError(nuint code)
	{
		if (ZSTD_isError(code))
		{
			throw new IOException(Marshal.PtrToStringAnsi(ZSTD_getErrorName(code)));
		}
	}

	[DllImport("kernel32", SetLastError = true)]
	private static extern nint LoadLibraryEx(string lpFileName, nint hReservedNull, LoadLibraryFlags dwFlags);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern uint ZSTD_versionNumber();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern int ZSTD_maxCLevel();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nint ZSTD_createCStream();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_initCStream(nint zcs, int compressionLevel);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_freeCStream(nint zcs);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_CStreamInSize();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_CStreamOutSize();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_compressStream(nint zcs, [MarshalAs(UnmanagedType.LPStruct)] Buffer outputBuffer, [MarshalAs(UnmanagedType.LPStruct)] Buffer inputBuffer);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nint ZSTD_createCDict(nint dictBuffer, nuint dictSize, int compressionLevel);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_freeCDict(nint cdict);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_initCStream_usingCDict(nint zcs, nint cdict);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nint ZSTD_createDStream();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_initDStream(nint zds);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_freeDStream(nint zds);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_DStreamInSize();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_DStreamOutSize();

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_decompressStream(nint zds, [MarshalAs(UnmanagedType.LPStruct)] Buffer outputBuffer, [MarshalAs(UnmanagedType.LPStruct)] Buffer inputBuffer);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nint ZSTD_createDDict(nint dictBuffer, nuint dictSize);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_freeDDict(nint ddict);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_initDStream_usingDDict(nint zds, nint ddict);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_flushStream(nint zcs, [MarshalAs(UnmanagedType.LPStruct)] Buffer outputBuffer);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	public static extern nuint ZSTD_endStream(nint zcs, [MarshalAs(UnmanagedType.LPStruct)] Buffer outputBuffer);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	internal static extern bool ZSTD_isError(nuint code);

	[DllImport("libzstd", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint ZSTD_getErrorName(nuint code);
}
