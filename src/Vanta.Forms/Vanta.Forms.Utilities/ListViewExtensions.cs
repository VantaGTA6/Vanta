using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Vanta.Forms.Utilities;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class ListViewExtensions
{
	public struct HDITEM
	{
		[Flags]
		public enum Mask
		{
			Format = 4
		}

		[Flags]
		public enum Format
		{
			SortDown = 0x200,
			SortUp = 0x400
		}

		public Mask mask;

		public int cxy;

		[MarshalAs(UnmanagedType.LPTStr)]
		public string pszText;

		public nint hbm;

		public int cchTextMax;

		public Format fmt;

		public nint lParam;

		public int iImage;

		public int iOrder;

		public uint type;

		public nint pvFilter;

		public uint state;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct LVITEM
	{
		public int mask;

		public int iItem;

		public int iSubItem;

		public int state;

		public int stateMask;

		[MarshalAs(UnmanagedType.LPTStr)]
		public string pszText;

		public int cchTextMax;

		public int iImage;

		public nint lParam;

		public int iIndent;

		public int iGroupId;

		public int cColumns;

		public nint puColumns;
	}

	public const int LVM_FIRST = 4096;

	public const int LVM_GETHEADER = 4127;

	public const int HDM_FIRST = 4608;

	public const int HDM_GETITEM = 4619;

	public const int HDM_SETITEM = 4620;

	private const int LVM_SETITEMSTATE = 4139;

	[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
	public static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

	[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
	public static extern nint SendMessage(nint hWnd, uint msg, nint wParam, ref HDITEM lParam);

	public static void SetSortIcon(this ListView listViewControl, int columnIndex, SortOrder order)
	{
		nint hWnd = SendMessage(listViewControl.Handle, 4127u, IntPtr.Zero, IntPtr.Zero);
		for (int i = 0; i <= listViewControl.Columns.Count - 1; i++)
		{
			nint wParam = new IntPtr(i);
			HDITEM lParam = new HDITEM
			{
				mask = HDITEM.Mask.Format
			};
			if (SendMessage(hWnd, 4619u, wParam, ref lParam) == IntPtr.Zero)
			{
				throw new Win32Exception();
			}
			if (order != SortOrder.None && i == columnIndex)
			{
				switch (order)
				{
				case SortOrder.Ascending:
					lParam.fmt &= ~HDITEM.Format.SortDown;
					lParam.fmt |= HDITEM.Format.SortUp;
					break;
				case SortOrder.Descending:
					lParam.fmt &= ~HDITEM.Format.SortUp;
					lParam.fmt |= HDITEM.Format.SortDown;
					break;
				}
			}
			else
			{
				lParam.fmt &= ~(HDITEM.Format.SortDown | HDITEM.Format.SortUp);
			}
			if (SendMessage(hWnd, 4620u, wParam, ref lParam) == IntPtr.Zero)
			{
				throw new Win32Exception();
			}
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Auto, EntryPoint = "SendMessage")]
	public static extern nint SendMessageLVItem(nint hWnd, int msg, int wParam, ref LVITEM lvi);

	public static void SelectAllItems(this ListView list)
	{
		SetItemState(list, -1, 2, 2);
	}

	public static void DeselectAllItems(this ListView list)
	{
		SetItemState(list, -1, 2, 0);
	}

	public static void SetItemState(ListView list, int itemIndex, int mask, int value)
	{
		LVITEM lvi = new LVITEM
		{
			stateMask = mask,
			state = value
		};
		SendMessageLVItem(list.Handle, 4139, itemIndex, ref lvi);
	}
}
