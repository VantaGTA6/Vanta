using Vanta.Forms.Themes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta.Forms.Explorer;

/// <summary>
/// "Prop animation" button: a model opened from the game that has a clip of its own name in a map clip dictionary
/// (fans, wind pumps, doors…) plays it here, with the normal play/pause/restart/timeline controls.
/// </summary>
public partial class PreviewForm
{
	private ToolStripDropDownButton propAnimation;
	private long propAnimationGeneration = -1;
	private string propAnimationModel;

	private void InitializePropAnimation(ToolStrip strip)
	{
		propAnimation = new ToolStripDropDownButton("Prop animation") { Name = "PreviewPropAnimation", Visible = false,
			ToolTipText = "Play the animation the game stores under this model's name" };
		strip.Items.Add(propAnimation);
	}

	/// <summary>Look up the open model's own clips once per preview (in the background; the catalog may be built on first use).</summary>
	private void RefreshPropAnimation()
	{
		if (propAnimation == null) return;
		var pack = PiecePack;
		var piece = pack?.Pieces?.Count == 1 ? pack.Pieces.Values.First() : null;
		if (piece?.Skeleton?.Bones is not { Length: > 0 } || FileManager is not INativeClipProvider provider)
		{
			propAnimation.Visible = false;
			propAnimationGeneration = previewGeneration;
			return;
		}
		var names = new[] { piece.Name, Path.GetFileNameWithoutExtension(pack.FileInfo?.Name ?? "") }
			.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
		string key = string.Join("|", names);
		if (propAnimationGeneration == previewGeneration || (propAnimation.Visible && key == propAnimationModel)) return;
		propAnimationGeneration = previewGeneration;
		propAnimationModel = key;
		propAnimation.Visible = false;
		long generation = previewGeneration;
		Task.Run(() =>
		{
			var hits = new List<NativeModelClip>();
			foreach (var n in names)
			{
				try { hits.AddRange(provider.FindModelClips(n)); }
				catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
			}
			return hits.GroupBy(h => (h.Dictionary, h.ClipIndex)).Select(g => g.First()).ToList();
		}).ContinueWith(t =>
		{
			if (IsDisposed || t.Status != TaskStatus.RanToCompletion) return;
			BeginInvoke(() =>
			{
				if (IsDisposed || generation != previewGeneration || !ReferenceEquals(PiecePack, pack)) return;
				ShowPropClips(t.Result, pack, piece, provider);
			});
		});
	}

	private void ShowPropClips(IReadOnlyList<NativeModelClip> clips, PiecePack pack, Piece piece, INativeClipProvider provider)
	{
		propAnimation.DropDownItems.Clear();
		foreach (var clip in clips)
		{
			var item = new ToolStripMenuItem($"{clip.ClipName}  ({clip.DictionaryName})");
			item.Click += (_, _) => PlayPropClip(clip, pack, piece, provider);
			propAnimation.DropDownItems.Add(item);
		}
		propAnimation.Visible = clips.Count > 0;
	}

	private void PlayPropClip(NativeModelClip clip, PiecePack pack, Piece piece, INativeClipProvider provider)
	{
		try
		{
			Cursor = Cursors.WaitCursor;
			var preview = provider.CreateNativePreview(clip.Dictionary, clip.ClipIndex, pack, piece);
			PlayNativeClip(preview, FileManager);
			QueueAnimationCommand(a => a.Playing = true);
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException or InvalidOperationException)
		{
			MessageBox.Show(this, Lang.T(ex.Message), Lang.T("Cannot play the prop animation"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
		finally { Cursor = Cursors.Default; }
	}
}
