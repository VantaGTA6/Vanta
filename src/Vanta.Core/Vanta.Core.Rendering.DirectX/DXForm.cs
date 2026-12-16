using System;
using System.Drawing;
using Vanta.Core.Engine;

namespace Vanta.Core.Rendering.DirectX;

public interface DXForm
{
	nint OutputHandle { get; }

	Size OutputSize { get; }

	bool IsMinimized { get; }

	bool IsMaximized { get; }

	bool IsActive { get; }

	bool IsDisposed { get; }

	bool UseLoadingScene { get; }

	event EventHandler DXFormLoaded;

	event EventHandler DXFormClosing;

	event EventHandler DXFormResized;

	event EventHandler DXFormResizeBegin;

	event EventHandler DXFormResizeEnd;

	bool ConfirmQuit();

	void Quit();

	void UpdateStatus(string message);

	void ShowErrorMessage(string message, Exception ex = null);

	void ShowGamesConfig(Action onChanged = null);

	void SetCursorHidden(bool hidden);

	void SetCursorType(InputMouseCursor type);

	void SetWindowState(bool maximised, bool formborder);
}
