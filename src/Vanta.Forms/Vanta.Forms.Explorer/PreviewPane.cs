using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Controls.FCTB;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>
/// Shows the selected file beside the list: model, texture, text or metadata, audio, and a hex dump for the rest.
/// Files are read and decoded in the background; a newer selection cancels the one still loading.
/// </summary>
public sealed class PreviewPane : UserControl
{
	private const long MaxFileSize = 96L << 20;

	private const int MaxText = 400_000;

	private const int MaxHex = 32 * 1024;

	/// <summary>One background read of the archives at a time, shared with the gallery.</summary>
	internal static readonly SemaphoreSlim Work = new(1);

	private readonly ExploreForm explorer;

	private readonly Label title = new() { Dock = DockStyle.Top, Height = 24, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0), UseMnemonic = false };

	private readonly Label details = new() { Dock = DockStyle.Top, Height = 20, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0), UseMnemonic = false };

	private readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Padding = new Padding(16), UseMnemonic = false };

	private readonly ToolStrip actions = new() { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden };

	private readonly ToolStripButton open = new("Open") { Name = "PreviewOpen", ToolTipText = "Open in its own viewer (Enter)" };

	private readonly ToolStripButton extract = new("Extract...") { Name = "PreviewExtract", ToolTipText = "Extract the selected files (Ctrl+E)" };

	private readonly Panel content = new() { Dock = DockStyle.Fill };

	private readonly FastColoredTextBox text = new() { Dock = DockStyle.Fill, ReadOnly = true, ShowFoldingLines = false, WordWrap = false };

	private readonly Panel images = new() { Dock = DockStyle.Fill };

	private readonly PictureBox picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };

	private readonly ComboBox textures = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };

	private PreviewForm model;

	private AudioForm audio;

	private Form script;

	private CancellationTokenSource loading;

	private MainListItem shown;

	public event EventHandler CloseRequested;

	private sealed record Loaded(string Kind, string Text = null, PiecePack Pieces = null, TexturePack Textures = null, AudioPack Audio = null, ScriptDocument Script = null, string Note = null);

	public PreviewPane(ExploreForm explorer)
	{
		this.explorer = explorer;
		Name = "PreviewPane";
		title.Font = new Font(Font, FontStyle.Bold);
		var close = new ToolStripButton("Close") { Name = "PreviewClose", Alignment = ToolStripItemAlignment.Right, ToolTipText = "Hide the preview (F3)" };
		open.Click += (_, _) => { if (shown != null) OpenShown(); };
		extract.Click += (_, _) => explorer.ExtractSelection();
		close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
		actions.Items.AddRange(new ToolStripItem[] { open, extract, close });
		textures.SelectedIndexChanged += (_, _) => ShowTexture((textures.SelectedItem as TextureChoice)?.Texture);
		images.Controls.Add(picture);
		images.Controls.Add(textures);
		content.Controls.AddRange(new Control[] { message, text, images });
		Controls.Add(content);
		Controls.Add(details);
		Controls.Add(title);
		Controls.Add(actions);
		Theme.SetRole(details, ThemeRole.Muted);
		Theme.SetRole(message, ThemeRole.Muted);
		ShowItem(null);
	}

	private sealed record TextureChoice(Texture Texture)
	{
		public override string ToString() => $"{Texture.Name}   {Texture.Width} x {Texture.Height}   {Texture.Format}";
	}

	private void OpenShown()
	{
		if (shown.Folder != null) explorer.Navigate(shown.Folder);
		else explorer.View(shown);
	}

	/// <summary>Preview this entry of the list; null clears the pane.</summary>
	public async void ShowItem(MainListItem item)
	{
		if (item != null && item == shown) return;
		loading?.Cancel();
		shown = item;
		open.Enabled = extract.Enabled = item != null;
		title.Text = item?.Name ?? "";
		details.Text = item == null ? "" : string.Join("   ", new[] { Lang.T(item.FileTypeText), Lang.T(item.FileSizeText), item.Attributes }.Where(s => !string.IsNullOrEmpty(s)));
		if (item == null)
		{
			ShowMessage("Select a file to preview it here.");
			return;
		}
		if (item.Folder != null)
		{
			ShowMessage("Double-click to open.\n\n" + item.Path);
			return;
		}
		if (item.FileSize > MaxFileSize)
		{
			ShowMessage("This file is too large to preview (" + item.FileSizeText + ").\nDouble-click to open it.");
			return;
		}
		var source = loading = new CancellationTokenSource();
		CancellationToken token = source.Token;
		try
		{
			// Moving through the list with the keyboard should not read every file on the way.
			await Task.Delay(140, token);
			ShowMessage("Loading...");
			await Work.WaitAsync(token);
			Loaded loaded;
			try { loaded = await Task.Run(() => Load(item), token); }
			finally { Work.Release(); }
			if (token.IsCancellationRequested || IsDisposed) return;
			Present(item, loaded);
		}
		catch (OperationCanceledException) { }
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			if (!token.IsCancellationRequested && !IsDisposed) ShowMessage("This file cannot be previewed.\n\n" + ex.Message);
		}
	}

	private Loaded Load(MainListItem item)
	{
		FileManager manager = explorer.GetFileManager(item);
		GameArchiveFileInfo file = item.File;
		byte[] data;
		if (file != null)
		{
			if (file.Archive == null) return new Loaded("message", "This entry has no archive to read from.");
			data = file.Archive.ExtractFile(file);
		}
		else
		{
			data = File.ReadAllBytes(item.FullPath);
			file = manager?.CreateFileEntry(item.Name, item.FullPath, ref data);
		}
		if (data == null) return new Loaded("message", "This entry could not be read.");
		if (manager == null || file == null || item.FileType == null) return Hex(data, null);
		string note = null;
		try
		{
			if (manager is INativeClipProvider clips && clips.IsClipDictionary(file)) return new Loaded("text", Describe(clips.ReadClipDictionary(file)));
			switch (item.FileType.DefaultAction)
			{
			case FileTypeAction.ViewModels:
				if (manager.LoadPiecePack(file, data, loadDependencies: true) is { } pieces) return new Loaded("model", Pieces: pieces);
				break;
			case FileTypeAction.ViewTextures:
				if (manager.LoadTexturePackForViewer(file, data) is { Textures.Count: > 0 } pack) return new Loaded("texture", Textures: pack);
				break;
			case FileTypeAction.ViewAudio:
				if (manager.LoadAudioPack(file, data) is { } sounds) return new Loaded("audio", Audio: sounds);
				break;
			case FileTypeAction.ViewScript:
				if (manager.LoadScript(file, data) is { } document) return new Loaded("script", Script: document);
				break;
			case FileTypeAction.ViewText:
				return new Loaded("text", manager.ConvertToText(file, data, out _));
			case FileTypeAction.ViewXml:
				return new Loaded("xml", manager.ConvertToXml(file, data, out _, out _));
			}
			if (item.FileType.XmlConvertible) return new Loaded("xml", manager.ConvertToXml(file, data, out _, out _));
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			note = ex.Message;
		}
		return Hex(data, note);
	}

	private static string Describe(NativeClipDictionaryInfo info)
	{
		var s = new StringBuilder();
		s.AppendLine($"{info.Clips.Count} clips. Open the file to play them on a model.").AppendLine();
		foreach (var clip in info.Clips) s.AppendLine($"{clip.Duration,8:0.00} s  {clip.Bones,4} bones  {clip.Name}{(clip.Complete ? "" : "  (incomplete)")}");
		return s.ToString();
	}

	private static Loaded Hex(byte[] data, string note)
	{
		int count = Math.Min(data.Length, MaxHex);
		string head = data.Length > count ? $"First {TextUtil.GetBytesReadable(count)} of {TextUtil.GetBytesReadable(data.Length)}\n\n" : "";
		return new Loaded("text", head + HexDump(data.AsSpan(0, count)), Note: note);
	}

	public static string HexDump(ReadOnlySpan<byte> data)
	{
		var s = new StringBuilder(data.Length * 5);
		for (int row = 0; row < data.Length; row += 16)
		{
			var line = data.Slice(row, Math.Min(16, data.Length - row));
			s.Append(row.ToString("X6")).Append("  ");
			for (int i = 0; i < 16; i++) s.Append(i < line.Length ? line[i].ToString("X2") : "  ").Append(' ');
			s.Append(' ');
			foreach (byte b in line) s.Append(b is >= 32 and < 127 ? (char)b : '.');
			s.Append('\n');
		}
		return s.ToString();
	}

	private void Present(MainListItem item, Loaded loaded)
	{
		if (!string.IsNullOrEmpty(loaded.Note)) details.Text += "   " + loaded.Note.ReplaceLineEndings(" ");
		switch (loaded.Kind)
		{
		case "message":
			ShowMessage(loaded.Text);
			break;
		case "model":
			if (model == null || model.IsDisposed)
			{
				model = new PreviewForm(explorer);
				model.Embed(content);
			}
			model.LoadPiecePack(loaded.Pieces, explorer.GetFileManager(item));
			Bring(model);
			break;
		case "texture":
			textures.BeginUpdate();
			textures.Items.Clear();
			foreach (Texture texture in loaded.Textures.Textures.Values.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)) textures.Items.Add(new TextureChoice(texture));
			textures.EndUpdate();
			textures.SelectedIndex = 0;
			Bring(images);
			break;
		case "audio":
			if (audio == null || audio.IsDisposed) audio = Embed(new AudioForm());
			audio.LoadPack(loaded.Audio, item.Name);
			Bring(audio);
			break;
		case "script":
			script?.Close();
			var viewer = Embed(ExploreForm.NewScriptViewer(explorer.GetFileManager(item)));
			script = viewer;
			viewer.AddScript(loaded.Script);
			Bring(viewer);
			break;
		default:
			string value = loaded.Text ?? "";
			if (value.Length > MaxText) value = value[..MaxText] + "\n\n[Preview cut here. Open the file to see all of it.]";
			text.Language = Language.Custom;
			text.Text = "";
			// Highlighting a very long document would hold the window.
			if (loaded.Kind == "xml" && value.Length < 150_000) text.Language = Language.XML;
			text.Text = value;
			text.ClearUndo();
			Bring(text);
			break;
		}
	}

	private T Embed<T>(T form) where T : Form
	{
		form.TopLevel = false;
		form.FormBorderStyle = FormBorderStyle.None;
		form.MinimumSize = Size.Empty;
		form.Dock = DockStyle.Fill;
		content.Controls.Add(form);
		form.Show();
		return form;
	}

	private void ShowTexture(Texture texture)
	{
		Image old = picture.Image;
		try
		{
			picture.Image = texture == null ? null : TextureBitmap.Decode(texture, 1024);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			picture.Image = null;
			details.Text = ex.Message;
		}
		old?.Dispose();
	}

	private void ShowMessage(string value)
	{
		message.Text = value;
		Bring(message);
	}

	private void Bring(Control view)
	{
		view.Visible = true;
		view.BringToFront();
		foreach (Control other in content.Controls.Cast<Control>().ToArray())
			if (other != view) other.Visible = false;
		if (view != audio) audio?.StopPlayback();
	}

	/// <summary>Closes the embedded viewers, so their device and player are released.</summary>
	public void Shutdown()
	{
		loading?.Cancel();
		foreach (Form form in content.Controls.OfType<Form>().ToArray()) form.Close();
	}
}
