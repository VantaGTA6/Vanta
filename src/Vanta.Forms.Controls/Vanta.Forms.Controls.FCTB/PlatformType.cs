using System;
using System.Runtime.InteropServices;

namespace Vanta.Forms.Controls.FCTB;

public static class PlatformType
{
	private struct SYSTEM_INFO
	{
		public ushort wProcessorArchitecture;

		public ushort wReserved;

		public uint dwPageSize;

		public nint lpMinimumApplicationAddress;

		public nint lpMaximumApplicationAddress;

		public nuint dwActiveProcessorMask;

		public uint dwNumberOfProcessors;

		public uint dwProcessorType;

		public uint dwAllocationGranularity;

		public ushort wProcessorLevel;

		public ushort wProcessorRevision;
	}

	private const ushort PROCESSOR_ARCHITECTURE_INTEL = 0;

	private const ushort PROCESSOR_ARCHITECTURE_IA64 = 6;

	private const ushort PROCESSOR_ARCHITECTURE_AMD64 = 9;

	private const ushort PROCESSOR_ARCHITECTURE_UNKNOWN = ushort.MaxValue;

	[DllImport("kernel32.dll")]
	private static extern void GetNativeSystemInfo(ref SYSTEM_INFO lpSystemInfo);

	[DllImport("kernel32.dll")]
	private static extern void GetSystemInfo(ref SYSTEM_INFO lpSystemInfo);

	public static Platform GetOperationSystemPlatform()
	{
		SYSTEM_INFO lpSystemInfo = default;
		if (Environment.OSVersion.Version.Major > 5 || (Environment.OSVersion.Version.Major == 5 && Environment.OSVersion.Version.Minor >= 1))
		{
			GetNativeSystemInfo(ref lpSystemInfo);
		}
		else
		{
			GetSystemInfo(ref lpSystemInfo);
		}
		switch (lpSystemInfo.wProcessorArchitecture)
		{
		case 6:
		case 9:
			return Platform.X64;
		case 0:
			return Platform.X86;
		default:
			return Platform.Unknown;
		}
	}
}
