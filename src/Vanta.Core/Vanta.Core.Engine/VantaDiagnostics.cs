using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;

namespace Vanta.Core.Engine;

public static class VantaDiagnostics
{
	// Single in-flight request shared by the named-pipe server and the in-process benchmark driver.
	internal static Request PendingSlot;

	/// <summary>Set by the DirectX manager: adapter name and dedicated VRAM.</summary>
	internal static Func<(string Name, long DedicatedBytes)?> AdapterInfoProvider;

	/// <summary>Set by the renderer: number of renderables waiting for GPU upload.</summary>
	internal static Func<int> GpuUploadQueueProvider;

	/// <summary>Set by the DirectX manager: GPU cache use, limits and eviction counters.</summary>
	internal static Func<object> GpuCacheStatsProvider;
	private static RenderOverrides renderOverrides = new(null, null, null, null, null, null, null, null, false);
	private static readonly bool PreviewSsr = Environment.GetEnvironmentVariable("VANTA_PREVIEW_SSR") == "1";

	private sealed record RenderOverrides(bool? ScreenSpaceReflections, bool? RefractionBlur, bool? EnvironmentMap,
		bool? AmbientOcclusion, string DeferredBuffer, string EnvironmentComponent, int? DebugSample,
		bool? Ocean, bool FreezeRefraction);

	internal static bool OceanVisible => Volatile.Read(ref renderOverrides).Ocean != false;

	internal static bool RefractionFrozen => Volatile.Read(ref renderOverrides).FreezeRefraction;

	internal static bool ScreenSpaceReflectionsEnabled =>
		Volatile.Read(ref renderOverrides).ScreenSpaceReflections ?? PreviewSsr;

	internal static bool RefractionBlurEnabled =>
		Volatile.Read(ref renderOverrides).RefractionBlur ?? DeferredScene.SSREnable.GetBool();

	internal static bool EnvironmentMapEnabled =>
		Volatile.Read(ref renderOverrides).EnvironmentMap ?? Renderer.EnableEnvironmentMap.GetBool();

	internal static bool AmbientOcclusionEnabled =>
		Volatile.Read(ref renderOverrides).AmbientOcclusion ?? DeferredScene.SSAOEnable.GetBool();

	internal static (string Buffer, int? Sample) DeferredDebugSelection
	{
		get
		{
			var options = Volatile.Read(ref renderOverrides);
			return (options.DeferredBuffer ?? DeferredScene.DebugOutput.GetString(), options.DebugSample);
		}
	}

	internal static string EnvironmentComponent =>
		Volatile.Read(ref renderOverrides).EnvironmentComponent ?? "all";

	public sealed record Frame(int Width, int Height, byte[] Rgba, int BackBufferSamples, int? DeferredSamples, int? DebugSample,
		bool ScreenSpaceReflectionsApplied, int OceanRenderables, int HiddenOceanRenderables, object PreviewAudit = null);

	public sealed record FrameStats(long FrameNumber, int ProjectPlacementsWithDraws, int ProjectMeshDraws,
		double CpuRenderMilliseconds, int Width, int Height, double? GpuRenderMilliseconds = null,
		int MeshDraws = 0, int Entities = 0, int Lights = 0, int Views = 0,
		long VramEstimateBytes = 0, long? VramLocalBytes = null, int OccludedEntities = 0);

	public sealed class Request
	{
		public string Command { get; init; }
		public string Filter { get; init; }
		public string[] Keys { get; init; }
		public float[] Position { get; init; }
		public float[] Direction { get; init; }
		public float MaxDistance { get; init; } = 100f;
		public bool IncludeDynamic { get; init; }
		public bool IncludeGpu { get; init; }
		public float[] Rotation { get; init; }
		/// <summary>set_camera: optional time of day in hours (0..24) for the editor sun.</summary>
		public float? TimeOfDay { get; init; }
		public float? OrbitDistance { get; init; }
		public float[] Point { get; init; }
		public string Action { get; init; }
		public int? Steps { get; init; }
		public bool ShowSurface { get; init; }
		public bool? ClothContact { get; init; }
		public bool? ClothSurfaceContact { get; init; }
		public bool? ClothConvexContact { get; init; }
		public bool? ClothAuthoredMass { get; init; }
		public string Path { get; init; }
		public string Model { get; init; }
		public string WorldId { get; init; }
		public string PackageVersion { get; init; }
		public int? InteriorId { get; init; }
		public string EntitySet { get; init; }
		public string[] EntitySets { get; init; }
		public bool AddToSelection { get; init; }
		public float[] Orientation { get; init; }
		public float[] Scale { get; init; }
		public bool? Ssr { get; init; }
		public bool? RefractionBlur { get; init; }
		public bool? Ocean { get; init; }
		public bool FreezeRefraction { get; init; }
		public bool? EnvironmentMap { get; init; }
		public bool? PostProcessing { get; init; }
		public bool? Ssao { get; init; }
		public bool? Occlusion { get; init; }
		public string DebugBuffer { get; init; }
		public int? DebugSample { get; init; }
		public string EnvironmentComponent { get; init; }
		public bool RefreshEnvironmentMap { get; init; }
		internal TaskCompletionSource<object> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public void Complete(object value) => Completion.TrySetResult(value);
		public void Fail(Exception error) => Completion.TrySetException(error);
	}

	// Only the explicitly launched Explorer benchmark bypasses live viewport input.
	public static bool MaterialBenchmarkMode { get; set; }
	internal static bool PreviewMemberAudit => MaterialBenchmarkMode &&
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_PREVIEW_MEMBERS") == "1";
	internal static object PreviewMemberState(Scene scene)
	{
		var camera=scene?.Camera;
		var level=camera?.FollowEntity?.Level;
		var hierarchy=scene?.Player?.UI?.Mainbar?.HierarchyPage?.Hierarchy;
		var editor=hierarchy?.Editor;
		if(level==null || level is StreamingLevelBase || hierarchy==null) return null;
		return new {
			Level=level.Name, Center=Coordinates(camera.FollowEntity.Position),
			Distance=camera.CurrentDistance, Rotation=Coordinates(camera.CurrentRotation), Position=Coordinates(camera.Position),
			Selected=editor?.CurrentSelection.Items?.Select(x=>x.ActualEntity?.Piece?.Name).ToArray(),
			TreeSelected=hierarchy.EntityPage.Tree.SelectedNodes.Select(x=>(x.Tag as Entity)?.Piece?.Name).ToArray(),
			TreeMembers=hierarchy.EntityPage.ObjectNodes.Keys.OfType<Entity>().Select(x=>x.Piece?.Name).ToArray(),
			Members=level.Entities.Where(x=>x.Piece!=null).Select(x=>new {
				Name=x.Piece.Name,x.Enabled,Center=Coordinates(x.BoundingSphere.Center),Radius=x.BoundingSphere.Radius,
				Position=Coordinates(x.Position),Scale=Coordinates(x.Scale),Lod=x.GetLodLevel(),x.PieceLodOverride,
				LodDistances=x.Piece.Lods?.Select(l=>l?.LodDist).ToArray(),
				MeshNames=x.Piece.AllModels?.SelectMany(m=>m.Meshes).Select(m=>m.Name).ToArray()
			}).ToArray()
		};
	}

	private static string materialMeshModel;
	private static string materialMeshSuffix;
	private static bool materialMeshOnly;
	private static readonly bool DiagnosticCsmA8Only =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_CSM_A8_ONLY") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");

	private static readonly bool DiagnosticFixedCascadeLod =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_CSM_FIXED_LOD") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");

	internal static int? CascadeControlFixedLod(string pieceName) =>
		DiagnosticFixedCascadeLod ? pieceName switch {
			"prop_am_fence_wire_01a" => 0,
			"prop_am_rob_lockbox_03b" => 3,
			_ => null
		} : null;

	internal static bool MaterialMeshVisible(string name)
	{
		// Private map control: keep only the verified A8 mesh of this exact prop,
		// including its LOD variants. Both baseline and candidate share this filter.
		if (DiagnosticCsmA8Only && name?.StartsWith("prop_am_fence_wire_01a_",StringComparison.Ordinal) == true)
			return name.EndsWith("_sh06",StringComparison.Ordinal);
		if (!MaterialBenchmarkMode || materialMeshModel == null || name == null
			|| !name.StartsWith(materialMeshModel + "_", StringComparison.Ordinal)) return true;
		return name.EndsWith(materialMeshSuffix, StringComparison.Ordinal) == materialMeshOnly;
	}
	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<InputManager,InputManager> materialBenchmarkInputs=new();
	internal static InputManager MaterialBenchmarkInput(InputManager live) =>
		MaterialBenchmarkMode ? materialBenchmarkInputs.GetValue(live,key=>new InputManager { Core=key.Core }) : live;

	public static void Start(Func<Frame, byte[]> encodePng) => _ = Task.Run(() => Serve(encodePng));

	public static bool IsPending(string command) => Volatile.Read(ref PendingSlot)?.Command == command;

	public static Request Take(string command)
	{
		var request = Volatile.Read(ref PendingSlot);
		return request?.Command == command && Interlocked.CompareExchange(ref PendingSlot, null, request) == request
			? request : null;
	}

	public static float[] Coordinates(Vector3 value) => [value.X, value.Y, value.Z];

	private static async Task Serve(Func<Frame, byte[]> encodePng)
	{
		while (true)
		{
			using var pipe = new NamedPipeServerStream($"vanta-diagnostics-{Environment.ProcessId}", PipeDirection.InOut, 1,
				PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
			await pipe.WaitForConnectionAsync();
			using var reader = new StreamReader(pipe, leaveOpen: true);
			using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			Request request = null;
			object response;
			try
			{
				string line = await reader.ReadLineAsync(timeout.Token);
				if (line == null)
					continue;
				request = JsonSerializer.Deserialize<Request>(line);
				if (request?.Command is not ("camera" or "set_camera" or "capture" or "frame_stats" or "inspect_lod"
					or "set_hidden_placements" or "pick" or "set_render_options" or "edit_map" or "collision_ray" or "material_orbit" or "preview_members"))
					throw new ArgumentException("Unknown diagnostics command.");
				if (request.Filter?.Length > 120)
					throw new ArgumentException("The model filter must contain at most 120 characters.");
				if (request.Command == "set_hidden_placements" && (request.Keys == null || request.Keys.Length > 64
					|| Array.Exists(request.Keys, key => string.IsNullOrWhiteSpace(key) || key.Length > 120)))
					throw new ArgumentException("Provide at most 64 non-empty placement keys.");
				if (request.Command == "set_camera")
				{
					ValidateVector(request.Position, "position", 30000f);
					ValidateVector(request.Rotation, "rotation", MathF.Tau);
					if (request.TimeOfDay is float hour && !(hour >= 0f && hour <= 24f))
						throw new ArgumentException("The time of day must be between 0 and 24 hours.");
				}
				if (request.Command == "preview_members")
				{
					if (!PreviewMemberAudit || request.Action is not ("list" or "select" or "orbit" or "lod" or "visibility")
						|| request.Model?.Length > 120 || (request.OrbitDistance is float dist && (!float.IsFinite(dist) || dist <= 0 || dist > 30000))
						|| request.Steps is < -1 or > 16)
						throw new ArgumentException("Requires isolated preview member benchmark.");
					if (request.Rotation != null) ValidateVector(request.Rotation,"rotation",MathF.Tau);
				}
				if (request.Command == "material_orbit")
				{
					if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE"))
						|| request.Model?.StartsWith("prop_am_",StringComparison.Ordinal) != true || request.Model.Length > 120
						|| (request.OrbitDistance is float distance && (!float.IsFinite(distance) || distance <= 0 || distance > 30000)))
						throw new ArgumentException("Material orbit requires an opt-in prop preview and a valid distance.");
					if (request.Rotation != null) ValidateVector(request.Rotation,"rotation",MathF.Tau);
					if (request.Action != null || request.Position != null)
					{
						if (!MaterialBenchmarkMode || request.Action is not (null or "all" or "only" or "exclude")
							|| (request.Action is "only" or "exclude" && (request.Filter == null || request.Filter.Length != 5
								|| !request.Filter.StartsWith("_sh",StringComparison.Ordinal) || !char.IsAsciiDigit(request.Filter[3]) || !char.IsAsciiDigit(request.Filter[4]))))
							throw new ArgumentException("Mesh isolation and fixed orbit center require benchmark mode.");
						if (request.Position != null) ValidateVector(request.Position,"orbit center",30000f);
					}
				}
				if (request.Command == "collision_ray")
				{
					ValidateVector(request.Position, "position", 30000f);
					ValidateVector(request.Direction, "direction", 1f);
					if (Vector(request.Direction).LengthSquared() < 1e-6f)
						throw new ArgumentException("The ray direction must be nonzero.");
					if (!(request.MaxDistance > 0f && request.MaxDistance <= 1000f))
						throw new ArgumentException("The ray distance must be between 0 and 1000 metres.");
				}
				if (request.Command == "pick" && (request.Point?.Length != 2
					|| Array.Exists(request.Point, coordinate => !float.IsFinite(coordinate) || coordinate < 0f || coordinate > 1f)))
					throw new ArgumentException("Use two normalized viewport coordinates between 0 and 1.");
				if (request.Command == "set_render_options" && request.DebugBuffer is not
					(null or "" or "albedo" or "normals" or "specular" or "irradiance" or "depth" or "ssao" or "ssr"))
					throw new ArgumentException("Unsupported deferred debug buffer.");
				if (request.Command == "set_render_options" && request.EnvironmentComponent is not
					(null or "all" or "diffuse" or "specular"))
					throw new ArgumentException("Unsupported environment lighting component.");
				if (request.Command == "set_render_options" && request.DebugSample is int sample
					&& (sample < 0 || sample >= 8 || request.DebugBuffer is not ("albedo" or "normals" or "specular" or "irradiance" or "depth")))
					throw new ArgumentException("Choose a G-buffer and a sample between 0 and 7.");
				Volatile.Write(ref PendingSlot, request);
				object result = await request.Completion.Task.WaitAsync(timeout.Token);
				if (result is Frame frame)
					result = new { frame.Width, frame.Height, frame.BackBufferSamples, frame.DeferredSamples, frame.DebugSample,
						frame.ScreenSpaceReflectionsApplied, frame.OceanRenderables, frame.HiddenOceanRenderables, frame.PreviewAudit,
						Png = Convert.ToBase64String(encodePng(frame)) };
				response = new { Result = result };
			}
			catch (Exception ex) when (ex is not OutOfMemoryException)
			{
				response = new { Error = ex is OperationCanceledException
					? "Vanta did not service the request in time. Check that the map is open and the window is not minimized."
					: ex.Message };
			}
			finally
			{
				if (request != null)
					Interlocked.CompareExchange(ref PendingSlot, null, request);
			}
			try { await writer.WriteLineAsync(JsonSerializer.Serialize(response)); }
			catch (IOException) { }
		}
	}

	private static void ValidateVector(float[] values, string name, float maximum)
	{
		if (values?.Length != 3 || Array.Exists(values, value => !float.IsFinite(value) || MathF.Abs(value) > maximum))
			throw new ArgumentException($"Invalid {name} vector.");
	}

	internal static void UpdateCamera(Scene scene)
	{
		if (Take("set_render_options") is { } options)
		{
			if(options.PostProcessing.HasValue)
			{
				if(!PreviewMemberAudit || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_DRAW_SURFACES")))
				{
					options.Fail(new InvalidOperationException("Requires isolated Forward draw audit."));return;
				}
				Renderer.EnablePostProcessing.Set(options.PostProcessing.Value);
			}
			if (options.Occlusion.HasValue)
				OcclusionCulling.Enabled.Set(options.Occlusion.Value);
			Volatile.Write(ref renderOverrides, new RenderOverrides(options.Ssr, options.RefractionBlur, options.EnvironmentMap,
				options.Ssao, options.DebugBuffer, options.EnvironmentComponent, options.DebugSample,
				options.Ocean, options.FreezeRefraction));
			if (options.RefreshEnvironmentMap)
				scene?.InvalidateEnvironmentMap();
			options.Complete(new { Ssr = ScreenSpaceReflectionsEnabled, RefractionBlur = RefractionBlurEnabled,
				Ocean = OceanVisible, FreezeRefraction = RefractionFrozen,
				EnvironmentMap = EnvironmentMapEnabled,
				Ssao = AmbientOcclusionEnabled, DebugBuffer = DeferredDebugSelection.Buffer, options.DebugSample, EnvironmentComponent, PostProcessing=Renderer.EnablePostProcessing.GetBool(),
				Occlusion = OcclusionCulling.Enabled.GetBool(), OccludedEntities = OcclusionCulling.LastOccludedCount });
		}
		if (scene?.DontRender != false || scene.Camera == null)
			return;
		var camera = scene.Camera;
		if (Take("preview_members") is { } member)
		{
			try
			{
				var level=camera.FollowEntity?.Level;
				var hierarchy=scene.Player?.UI?.Mainbar?.HierarchyPage?.Hierarchy;
				if(!PreviewMemberAudit || level==null || level is StreamingLevelBase || hierarchy==null)
					throw new InvalidOperationException("Expected an Explorer preview.");
				if(member.Action!="list")
				{
					var entity=level.Entities.Single(x=>x.Piece?.Name==member.Model);
					if(member.Action=="select")
					{
						if(!hierarchy.EntityPage.ObjectNodes.TryGetValue(entity,out var node)) throw new InvalidOperationException("Member missing from hierarchy.");
						hierarchy.EntityPage.Tree.SelectNodes(new[]{node},raiseevent:true);
					}
					else if(member.Action=="visibility") entity.SetEnabled(member.Steps!=0);
					else if(member.Action=="lod") entity.PieceLodOverride=member.Steps??-1;
					else if(member.Action=="orbit")
					{
						camera.FollowEntity.Position=entity.BoundingSphere.Center;
						camera.TargetDistance=camera.CurrentDistance=member.OrbitDistance??Math.Max(.05f,entity.BoundingSphere.Radius*2.5f);
						if(member.Rotation!=null)camera.TargetRotation=camera.CurrentRotation=Vector(member.Rotation);
						camera.Update(0f);
					}
				}
				member.Complete(PreviewMemberState(scene));
			}
			catch(Exception ex) when(ex is not OutOfMemoryException){member.Fail(ex);}
		}
		if (Take("material_orbit") is { } orbit)
		{
			try
			{
				var level = camera.FollowEntity?.Level;
				var entity = level?.Entities.SingleOrDefault(e => e.Piece?.Name == orbit.Model);
				if (level is StreamingLevelBase || entity?.Piece?.Lods == null || camera.IsMapView || entity.PieceLodOverride != -1)
					throw new InvalidOperationException("Expected an automatic-LOD single-prop preview.");
				if (MaterialBenchmarkMode && orbit.Action != null)
				{
					materialMeshModel = orbit.Action == "all" ? null : orbit.Model;
					materialMeshSuffix = orbit.Filter;
					materialMeshOnly = orbit.Action == "only";
				}
				if (orbit.OrbitDistance is float distance)
				{
					if (MaterialBenchmarkMode)
						camera.FollowEntity.Position = orbit.Position != null ? Vector(orbit.Position) : entity.Piece.BoundingSphere.Center * entity.Piece.MetersPerUnit;
					camera.TargetDistance = camera.CurrentDistance = distance;
				}
				if (orbit.Rotation != null)
					camera.TargetRotation = camera.CurrentRotation = Vector(orbit.Rotation);
				camera.Update(0f);
				orbit.Complete(new { Model=entity.Piece.Name, OrbitDistance=camera.CurrentDistance,
					Rotation=Coordinates(camera.CurrentRotation), Position=Coordinates(camera.Position),
					Center=Coordinates(camera.FollowEntity.Position),
					Radius=entity.Piece.BoundingSphere.Radius, EntityDistance=entity.CurrentDistance,
					Lod=entity.GetLodLevel(), LodDistances=entity.Piece.Lods.Select(l=>l?.LodDist).ToArray(),
					entity.PieceLodOverride });
			}
			catch (Exception ex) when (ex is not OutOfMemoryException) { orbit.Fail(ex); }
		}
		var request = Take("set_camera");
		if (request != null)
		{
			if (camera.IsMapView || scene.Player is not { Mode: PlayerMode.Editor } player)
			{
				request.Fail(new InvalidOperationException("Moving the camera requires the perspective editor view."));
			}
			else
			{
				var p = request.Position;
				var r = request.Rotation;
				player.TeleportTo(new Vector3(p[0], p[1], p[2]));
				camera.TargetRotation = camera.CurrentRotation = new Vector3(r[0], r[1], r[2]);
				if (request.TimeOfDay is float hour && hour % 24f != player.TimeOfDayControl)
				{
					player.UseTimeOfDay = true;
					player.TimeOfDayControl = hour % 24f;
					scene.InvalidateEnvironmentMap(immediate: false);
				}
				camera.Update(0f);
				request.Complete(CameraPose(camera));
			}
		}
		Take("camera")?.Complete(CameraPose(camera));
		if (Take("collision_ray") is { } collision)
			QueryCollision(camera.CurrentLevel, collision);
	}

	private static Vector3 Vector(float[] values) => new(values[0], values[1], values[2]);

	private static void QueryCollision(Level level, Request request)
	{
		try
		{
			if (level?.PhysicsSim is not { } simulation)
				throw new InvalidOperationException("The active level has no physics simulation.");
			var ray = new Ray(Vector(request.Position), Vector3.Normalize(Vector(request.Direction)));
			var result = simulation.RayCast(in ray, request.MaxDistance, ignoreDynamic: !request.IncludeDynamic);
			request.Complete(new
			{
				result.Hit,
				HitDynamic = result.HitEntity != null,
				Distance = result.Hit ? result.HitT : (float?)null,
				Position = result.Hit ? Coordinates(result.HitPosition) : null,
				Normal = result.Hit ? Coordinates(result.HitNormal) : null
			});
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			request.Fail(ex);
		}
	}

	private static object CameraPose(Camera camera) => new
	{
		Position = Coordinates(camera.Position),
		Rotation = Coordinates(camera.CurrentRotation),
		Direction = Coordinates(camera.ViewDirection),
		FieldOfView = camera.CurrentFieldOfView,
		camera.IsMapView,
		camera.IsOrthographic
	};

	internal static void PickSceneMesh(Scene scene)
	{
		if (Take("pick") is not { } request)
			return;
		try
		{
			var hit = Pick(scene, request.Point);
			var mesh = hit.CurrentHitMesh;
			if (mesh == null)
			{
				request.Complete(new { Hit = false, request.Point });
				return;
			}

			request.Complete(new
			{
				Hit = true,
				request.Point,
				Entity = hit.CurrentHitEntity?.Name,
				TintCoordinate = hit.CurrentHitEntity?.ColourTintValue,
				Piece = hit.CurrentHitPiece?.Name,
				Mesh = mesh.Name,
				MeshIndex = mesh.Index,
				Triangle = hit.CurrentHitMeshFaceID,
				Distance = hit.CurrentHitDist,
				Position = Coordinates(hit.GetHitPosition()),
				Shader = mesh.Shader?.Name,
				Bucket = mesh.ShaderBucket.ToString(),
				Textures = mesh.Textures?.Select(texture => texture == null ? null : new
				{
					texture.Name, texture.Width, texture.Height, texture.MipLevels,
					Format = texture.Format.ToString()
				}).ToArray()
			});
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			request.Fail(ex);
		}
	}

	private static SceneRayIntersection Pick(Scene scene, float[] point)
	{
		if (point?.Length != 2 || Array.Exists(point, value => !float.IsFinite(value) || value < 0f || value > 1f))
			throw new ArgumentException("Use two normalized viewport coordinates between 0 and 1.");
		var view = scene?.DefaultView;
		if (scene?.DontRender != false || view?.Projections.Count is not > 0)
			throw new InvalidOperationException("The main scene is not ready for mesh picking.");

		float x = point[0] * 2f - 1f;
		float y = 1f - point[1] * 2f;
		var hit = new SceneRayIntersection { MaxHitDist = 3000f };
		foreach (var projection in view.Projections)
		{
			hit.Ray = projection.Unproject(x, y);
			projection.RayIntersect(hit, dynamicOnly: false);
		}
		if (hit.CurrentHitProjection != null)
			hit.Ray = hit.CurrentHitProjection.Unproject(x, y);
		return hit;
	}

	internal static void EditMap(Scene scene, Scene editorScene)
	{
		if (Take("edit_map") is not { } request)
			return;
		try
		{
			if (scene?.DontRender != false || editorScene is not EditorScene editor
				|| editor.CurrentPlayer?.Mode != PlayerMode.Editor)
				throw new InvalidOperationException("Open the world in editor mode first.");
			var session = (editor.CurrentLevel?.Scene == scene ? editor.CurrentLevel as IMapEditSession : null)
				?? scene.AllLevels.OfType<IMapEditSession>().FirstOrDefault()
				?? scene.FixedLevels.OfType<IMapEditSession>().FirstOrDefault();
			if (session == null)
				throw new InvalidOperationException("The current world does not support map editing.");

			switch (request.Action)
			{
			case "status":
				break;
			case "curtain_preview_show":
				if (session is not IClothPreviewSession curtainPreview)
					throw new InvalidOperationException("The current map does not support a cloth preview.");
				if (request.Steps is not int curtainSteps || curtainSteps < 0 || curtainSteps > 600)
					throw new ArgumentException("Choose between 0 and 600 simulation steps.");
				request.Complete(curtainPreview.ShowCurtainPreview(curtainSteps, request.Model, request.ClothContact ?? true,
					request.ClothSurfaceContact ?? true, request.ClothConvexContact ?? true, request.ClothAuthoredMass ?? true));
				return;
			case "cloth_preview_show":
			case "cloth_preview_clear":
				if (session is not IClothPreviewSession clothPreview)
					throw new InvalidOperationException("The current map does not support a cloth preview.");
				if (request.Action == "cloth_preview_clear")
				{
					clothPreview.ClearClothPreview();
					editor.DiagnosticsClothPreview = null;
					request.Complete(new { Active = false });
					return;
				}
				ValidateVector(request.Position, "cloth preview position", 30000f);
				if (request.Steps is not int steps || steps < 0 || steps > 600)
					throw new ArgumentException("Choose between 0 and 600 simulation steps.");
				var cloth = clothPreview.ShowClothPreview(Vector(request.Position), steps, request.ShowSurface);
				editor.DiagnosticsClothPreview = clothPreview;
				request.Complete(new
				{
					Active = true, cloth.Steps, cloth.Particles, cloth.Constraints, cloth.PinnedParticles,
					cloth.SurfaceFaces, cloth.ShowSurface,
					FreeEdgePosition = Coordinates(cloth.FreeEdgePosition), cloth.MaximumRelativeError
				});
				return;
			case "physics_preview_start":
			case "physics_preview_stop":
			case "physics_preview_status":
				if (session is not IMapPhysicsPreviewSession physicsPreview)
					throw new InvalidOperationException("The current map does not support physics previews.");
				if (request.Action == "physics_preview_start")
					physicsPreview.StartPhysicsPreview(editor);
				else if (request.Action == "physics_preview_stop")
					physicsPreview.StopPhysicsPreview();
				var previewStatus = physicsPreview.PhysicsPreviewStatus;
				request.Complete(new
				{
					Active = previewStatus != null,
					PlacementKey = previewStatus?.PlacementKey,
					Position = previewStatus != null ? Coordinates(previewStatus.Position) : null,
					Velocity = previewStatus != null ? Coordinates(previewStatus.Velocity) : null,
					CollisionCenter = previewStatus != null ? Coordinates(previewStatus.CollisionCenter) : null,
					CollisionShape = previewStatus?.CollisionShape,
					CollisionSize = previewStatus != null ? Coordinates(previewStatus.CollisionSize) : null,
					CollisionRadius = previewStatus?.CollisionRadius
				});
				return;
			case "search":
				request.Complete(session.FindAssets(request.Filter));
				return;
			case "new":
			case "open":
				if (session.HasUnsavedChanges)
					throw new InvalidOperationException("Save the current map project before replacing it.");
				if (request.Action == "new") session.NewProject();
				else session.OpenProject(request.Path);
				break;
			case "save":
				session.SaveProject(request.Path ?? session.ProjectPath);
				break;
			case "interior_previews":
			case "set_interior_preview":
				if (session is not IInteriorPreviewSession interiors || editor.CurrentPlayer?.Camera is not { } interiorCamera)
					throw new InvalidOperationException("The current map does not support interior previews.");
				if (request.Action == "set_interior_preview")
				{
					if (request.InteriorId is not int id)
						throw new ArgumentException("Provide the interior preview ID.");
					if (request.EntitySets == null)
						interiors.SetInteriorPreview(id, request.EntitySet);
					else
					{
						if (request.EntitySet != null)
							throw new ArgumentException("Provide one entity set or a list of entity sets.");
						interiors.SetInteriorPreviewGroups(id, request.EntitySets);
					}
				}
				request.Complete(interiors.FindInteriorPreviews(interiorCamera.Position));
				return;
			case "export_sixm_scene":
				if (session is not ISixMMapExportSession exportSession)
					throw new InvalidOperationException("The current map does not support SixM scene export.");
				Vector3? spawn = null;
				if (request.Position != null)
				{
					ValidateVector(request.Position, "spawn position", 100000f);
					spawn = new Vector3(request.Position);
				}
				int exported = exportSession.ExportSixMScene(request.Path, request.WorldId, request.PackageVersion, spawn);
				request.Complete(new { request.Path, ExportedEntities = exported });
				return;
			case "select":
				var hit = Pick(scene, request.Point);
				if (hit.CurrentHitEntity is not { EditorLocked: false } entity)
					throw new InvalidOperationException("This point does not contain an editable entity.");
				editor.Select(EditorSelectionItem.Create(editor.CurrentLevel, entity, hit.CurrentHitEntityInst),
					add: request.AddToSelection);
				break;
			case "add":
				if (!session.Add(editor, request.Model))
					throw new InvalidOperationException("Unable to add that model.");
				break;
			case "duplicate":
				if (!session.Duplicate(editor))
					throw new InvalidOperationException("Select editable placements to duplicate.");
				break;
			case "copy":
				if (!session.CopySelection(editor))
					throw new InvalidOperationException("Select editable placements to copy.");
				break;
			case "cut":
				if (!session.CopySelection(editor) || !session.Delete(editor))
					throw new InvalidOperationException("Select editable placements to cut.");
				break;
			case "paste":
				if (!session.PasteSelection(editor))
					throw new InvalidOperationException("There are no copied placements to paste.");
				break;
			case "delete":
				if (!session.Delete(editor))
					throw new InvalidOperationException("Select an editable placement to delete.");
				break;
			case "move":
			case "rotate":
			case "scale":
				if (editor.CurrentSelection.Items is not { Length: 1 } items
					|| items[0].Type != EditorSelectionType.Entity || items[0].Entity is not { EditorLocked: false })
					throw new InvalidOperationException("Select one editable entity first.");
				if (request.Action == "move")
				{
					ValidateVector(request.Position, "position", 100000f);
					editor.SelectionTransformPosition(new Vector3(request.Position), Vector3.Zero, dragging: false);
				}
				else if (request.Action == "rotate")
				{
					var r = request.Orientation;
					if (r?.Length != 4 || Array.Exists(r, value => !float.IsFinite(value) || MathF.Abs(value) > 1f))
						throw new ArgumentException("Use a normalized orientation quaternion in XYZW order.");
					var orientation = new Quaternion(r[0], r[1], r[2], r[3]);
					if (orientation.LengthSquared() < 1e-6f)
						throw new ArgumentException("The orientation quaternion cannot be zero.");
					editor.SelectionTransformRotation(Quaternion.Normalize(orientation), dragging: false);
				}
				else
				{
					ValidateVector(request.Scale, "scale", 1000f);
					editor.SelectionTransformScale(new Vector3(request.Scale), dragging: false);
				}
				break;
			case "undo":
			case "redo":
				if (request.Action == "undo")
					editor.Undo();
				else
					editor.Redo();
				editor.Invoke(() => CompleteMapEdit(request, session, editor));
				return;
			default:
				throw new ArgumentException("Unknown map editor action.");
			}

			CompleteMapEdit(request, session, editor);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			request.Fail(ex);
		}
	}

	private static void CompleteMapEdit(Request request, IMapEditSession session, EditorScene editor)
	{
		var selection = editor.CurrentSelection.Items;
		var selected = selection?.FirstOrDefault().Entity;
		request.Complete(new
		{
			session.ProjectPath, session.HasUnsavedChanges,
			SelectionCount = selection?.Length ?? 0,
			Selection = selected == null ? null : new
			{
				selected.Name, Position = Coordinates(selected.Position), Scale = Coordinates(selected.Scale),
				Orientation = new[] { selected.Orientation.X, selected.Orientation.Y, selected.Orientation.Z, selected.Orientation.W }
			}
		});
	}
}
