using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;

namespace Vanta.Games.GTA6;

/// <summary>
/// Prop animation preview in the World Editor: the selected object's model is rebuilt with its own skeleton and
/// played with the clip stored under its name (map clip dictionaries). The rebuilt copy is a locked helper entity
/// over the placed one, which is hidden while the animation is shown; nothing goes into the map project.
/// </summary>
public partial class GTA6Map : IMapPropAnimationSession
{
	private sealed record PropAnimation(Entity Source, Entity Animated, string Clip);

	private readonly Dictionary<Entity, PropAnimation> _propAnimations = new(ReferenceEqualityComparer.Instance);

	public int PropAnimationCount => _propAnimations.Count;

	public string TogglePropAnimation(EditorScene editor)
	{
		var entity = editor?.CurrentSelection?.Items?.Select(i => i.Entity)
			.FirstOrDefault(e => e != null && (e.Level == this || _propAnimations.ContainsKey(e) || IsAnimatedCopy(e)))
			?? throw new InvalidOperationException("Selecione um objeto do mapa.");
		var running = _propAnimations.Values.FirstOrDefault(a => ReferenceEquals(a.Source, entity) || ReferenceEquals(a.Animated, entity));
		if (running != null)
		{
			var animator = running.Animated.Animator;
			animator.Playing = !animator.Playing;
			return animator.Playing ? $"Animação {running.Clip} retomada." : $"Animação {running.Clip} pausada.";
		}
		string name = string.IsNullOrWhiteSpace(entity.Name) ? null : entity.Name;
		string modelId = (entity as EditablePlacement)?.ModelId;
		var model = ResolvePlacementModel(modelId ?? name ?? "") ?? (name != null ? ResolvePlacementModel(name) : null);
		modelId ??= model?.ModelId;
		string modelName = model?.Name ?? name;
		if (string.IsNullOrEmpty(modelId) || string.IsNullOrEmpty(modelName))
			throw new InvalidOperationException("O objeto selecionado não tem um modelo do jogo.");
		if (FileManager == null) throw new InvalidOperationException("Os arquivos do jogo não estão carregados.");
		var clips = FileManager.FindModelClips(modelName);
		if (clips.Count == 0) throw new InvalidOperationException($"Nenhuma animação do jogo com o nome {modelName}.");
		var animated = CreateAnimatedProp(entity, modelId, modelName, clips[0], out string report);
		AddStreamExtra(animated);
		SetSourceVisible(entity, false);
		_propAnimations[entity] = new PropAnimation(entity, animated, clips[0].ClipName);
		StreamUpdateRequest = true;
		return $"Tocando {clips[0].ClipName} ({clips[0].DictionaryName}). {report}";
	}

	public void StopPropAnimations()
	{
		foreach (var a in _propAnimations.Values)
		{
			RemoveStreamExtra(a.Animated);
			a.Animated.Animator = null;
			SetSourceVisible(a.Source, true);
		}
		_propAnimations.Clear();
		StreamUpdateRequest = true;
	}

	/// <summary>Keeps the animated copies over their objects, and ends those whose object was deleted or replaced.</summary>
	private void UpdatePropAnimations()
	{
		if (_propAnimations.Count == 0)
			return;
		foreach (var a in _propAnimations.Values.ToArray())
		{
			if (a.Source is EditablePlacement placement && (!Owns(placement) || placement.Accepted.Deleted))
			{
				RemoveStreamExtra(a.Animated);
				a.Animated.Animator = null;
				SetSourceVisible(a.Source, true);
				_propAnimations.Remove(a.Source);
				StreamUpdateRequest = true;
			}
			else if (a.Animated.Position != a.Source.Position || a.Animated.Orientation != a.Source.Orientation || a.Animated.Scale != a.Source.Scale)
				a.Animated.SetTransform(a.Source.Position, a.Source.Orientation, a.Source.Scale);
		}
	}

	private bool IsAnimatedCopy(Entity e) => _propAnimations.Values.Any(a => ReferenceEquals(a.Animated, e));

	private static void SetSourceVisible(Entity e, bool visible)
	{
		e.RenderInMainView = visible;
		e.RenderInShadowView = visible;
		e.RenderInEnvmapView = visible;
	}

	private Entity CreateAnimatedProp(Entity source, string modelId, string modelName, NativeModelClip clip, out string report)
	{
		if (!GTA6MapFileCache.TryParseModelId(modelId, out var archiveName, out var offset, out var member))
			throw new InvalidOperationException($"Modelo inválido: {modelId}.");
		var rpf = Cache.GetArchive(archiveName) ?? throw new InvalidOperationException($"Arquivo {archiveName} não carregado.");
		var (d1, d2) = rpf.LoadResourceSegments(offset);
		var members = string.IsNullOrEmpty(member) ? null : Gta6DrawableDecoder.FindDictionaryMembers(d1);
		var decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, modelName, member, members);
		if (decoded?.Skeleton == null || decoded.Geometries.Count == 0)
			throw new InvalidOperationException($"{modelName} não tem esqueleto próprio para animar.");
		Func<ulong, Core.Engine.Texture> textures = LoadTexturesSetting.GetBool() && FileManager.TexturesByHash.Count > 0 ? Cache.TryGetTexture : null;
		var piece = Gta6DrawableDecoder.BuildPiece(decoded, textures, FileManager.TexturesByHash)
			?? throw new InvalidOperationException($"Não foi possível montar {modelName}.");
		var skin = NativeSkinPreview.Apply(decoded, piece);
		var dict = FileManager.LoadClipDictionary(clip.Dictionary);
		var info = NativeClipPlayback.CreatePreview(dict, NativeClipPlayback.ClipAt(dict, clip.ClipIndex), piece, decoded.Skeleton);
		var animated = new Entity(piece, source.Position, source.Orientation, source.Scale)
		{
			Level = this,
			Name = source.Name,
			EditorLocked = true,
			StandsInFor = source,
			DisablePhysics = true,
			StreamAutoCleanup = false,
		};
		animated.Animator = info.CreateAnimator(animated);
		if (animated.Animator is IAnimationPlaybackControl playback) playback.Loop = true;
		animated.Animator.Playing = true;
		animated.UpdateBounds();
		report = $"{skin.SkinnedMeshes + skin.RigidMeshes} malhas seguem os ossos, {skin.StaticMeshes} ficam paradas.";
		return animated;
	}
}
