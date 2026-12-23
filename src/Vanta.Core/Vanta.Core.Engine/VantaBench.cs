using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Core.Engine;

/// <summary>
/// Repeatable World Editor benchmark (<c>Vanta.exe --bench</c>). It drives the same in-process request
/// slot as <c>--diagnostics</c>: moves the editor camera to named views, waits for streaming and GPU
/// uploads to settle, then samples frame time, draw counts, VRAM and an image checksum per view and
/// writes one JSON report so runs can be compared (tools/bench_compare.py).
/// </summary>
public static class VantaBench
{
	public sealed record View(string Name, float[] Position, float[] Rotation)
	{
		/// <summary>Optional time of day in hours; views without one keep the editor's current time.</summary>
		public float? Time { get; init; }
	}

	public sealed class Options
	{
		public string OutputPath { get; set; }
		public string ViewsPath { get; set; }
		public string ImagesFolder { get; set; }
		public string Label { get; set; }
		public int Frames { get; set; } = 60;
		public double SettleTimeoutSeconds { get; set; } = 180;
		public double StartupTimeoutSeconds { get; set; } = 600;
		public List<(string Key, string Value)> SettingOverrides { get; } = new();
		public List<string> OnlyViews { get; } = new();
		/// <summary>Also measure each view with occlusion culling off and on in alternating blocks inside the
		/// same process, so the comparison does not depend on run-to-run noise.</summary>
		public bool AbOcclusion { get; set; }
	}

	/// <summary>Default views around the verified downtown Vice City sample area (see tools/verify_vanta_live.py).
	/// Rotation is the editor camera rotation in radians (yaw, pitch with positive looking down, roll).</summary>
	public static readonly View[] DefaultViews =
	[
		new("downtown_street", [-80f, -930f, 60f], [1.4f, -0.1f, 0f]),
		new("tower_closeup", [-95f, -945f, 90f], [1.4f, -0.15f, 0f]),
		new("grass_ground", [-58f, -945f, 10.2f], [-1.5707963f, 0.24f, 0f]),
		new("aerial_downtown", [-80f, -930f, 450f], [1.4f, 0.7f, 0f]),
		new("west_skyline", [-2780f, -943f, 91f], [MathF.PI / 2f, 0f, 0f]),
	];

	private static readonly ConcurrentDictionary<string, double> phases = new(StringComparer.Ordinal);
	private static readonly ConcurrentDictionary<string, long> counters = new(StringComparer.Ordinal);

	/// <summary>True when the process was started with <c>--bench</c>.</summary>
	public static bool Active { get; private set; }

	/// <summary>Records a start-up or streaming phase duration (milliseconds) for the report. Safe from any thread.</summary>
	public static void RecordPhase(string name, double milliseconds) => phases[name] = milliseconds;

	/// <summary>Adds to a named counter included in the report (cache hits, evictions...). Safe from any thread.</summary>
	public static void Count(string name, long delta = 1) => counters.AddOrUpdate(name, delta, (_, v) => v + delta);

	/// <summary>Timestamp for <see cref="AddTime"/>; 0 (free) when no benchmark runs.</summary>
	public static long Stamp() => Active ? Stopwatch.GetTimestamp() : 0;

	/// <summary>Adds the time since <paramref name="start"/> to counter <c>name_us</c> and one to <c>name</c>.</summary>
	public static void AddTime(string name, long start)
	{
		if (start == 0)
			return;
		Count(name + "_us", (long)Stopwatch.GetElapsedTime(start).TotalMicroseconds);
		Count(name);
	}

	/// <summary>Parses <c>--bench</c> arguments. Returns null when the flag is absent.</summary>
	public static Options ParseArguments(string[] args)
	{
		int at = Array.IndexOf(args, "--bench");
		if (at < 0)
			return null;
		var options = new Options();
		for (int i = 0; i < args.Length; i++)
		{
			string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
			switch (args[i])
			{
			case "--bench-out": options.OutputPath = Next(); break;
			case "--bench-views": options.ViewsPath = Next(); break;
			case "--bench-images": options.ImagesFolder = Next(); break;
			case "--bench-label": options.Label = Next(); break;
			case "--bench-frames": options.Frames = Math.Clamp(int.Parse(Next()), 5, 2000); break;
			case "--bench-settle": options.SettleTimeoutSeconds = Math.Clamp(double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture), 5, 3600); break;
			case "--bench-ab-occlusion": options.AbOcclusion = true; break;
			case "--bench-only": options.OnlyViews.AddRange(Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
			case "--set":
				string kv = Next();
				int eq = kv.IndexOf('=');
				if (eq <= 0)
					throw new ArgumentException("--set expects Name=Value.");
				options.SettingOverrides.Add((kv[..eq].Trim(), kv[(eq + 1)..].Trim()));
				break;
			}
		}
		options.OutputPath ??= Path.Combine(AppContext.BaseDirectory, "bench",
			$"bench-{DateTime.Now:yyyyMMdd-HHmmss}{(options.Label != null ? "-" + Sanitize(options.Label) : "")}.json");
		return options;
	}

	private static string Sanitize(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));

	/// <summary>Applies setting overrides for this process only (they are not saved unless a menu saves settings).</summary>
	public static void ApplySettingOverrides(Options options)
	{
		// Overrides are for this run only: never write them to the settings file.
		Settings.SaveDisabled = true;
		// Keep the window rendering at full rate when it is not focused.
		var all = new List<(string Key, string Value)> { ("Render.InactiveSleepTime", "0") };
		all.AddRange(options.SettingOverrides);
		foreach (var (key, value) in all)
			Settings.Override(key, value);
	}

	/// <summary>Starts the benchmark driver. <paramref name="encodePng"/> may be null (no images saved);
	/// <paramref name="exit"/> closes the application with the given exit code.</summary>
	public static void Start(Options options, Func<VantaDiagnostics.Frame, byte[]> encodePng, Action<int> exit)
	{
		Active = true;
		_ = Task.Run(async () =>
		{
			int code = 0;
			try
			{
				await Run(options, encodePng);
			}
			catch (Exception ex)
			{
				code = 2;
				Console.Write("Bench", $"Benchmark failed: {ex}");
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.OutputPath)));
					File.WriteAllText(Path.ChangeExtension(options.OutputPath, ".error.txt"), ex.ToString());
				}
				catch { }
			}
			exit?.Invoke(code);
		});
	}

	private static async Task<object> Send(VantaDiagnostics.Request request, TimeSpan timeout)
	{
		var deadline = Stopwatch.StartNew();
		while (Interlocked.CompareExchange(ref VantaDiagnostics.PendingSlot, request, null) != null)
		{
			if (deadline.Elapsed > timeout)
				throw new TimeoutException($"Request slot busy ({request.Command}).");
			await Task.Delay(5);
		}
		try
		{
			return await request.Completion.Task.WaitAsync(timeout);
		}
		finally
		{
			Interlocked.CompareExchange(ref VantaDiagnostics.PendingSlot, null, request);
		}
	}

	private static async Task<JsonElement> SendJson(VantaDiagnostics.Request request, double seconds = 20)
	{
		object result = await Send(request, TimeSpan.FromSeconds(seconds));
		return JsonSerializer.SerializeToElement(result);
	}

	private static async Task Run(Options options, Func<VantaDiagnostics.Frame, byte[]> encodePng)
	{
		var views = LoadViews(options);
		DateTime processStart;
		using (var self = Process.GetCurrentProcess())
			processStart = self.StartTime;

		// 1. Wait for the World Editor perspective camera (map loaded, editor mode).
		var startup = Stopwatch.StartNew();
		JsonElement camera = default;
		Exception last = null;
		while (startup.Elapsed.TotalSeconds < options.StartupTimeoutSeconds)
		{
			try
			{
				camera = await SendJson(new VantaDiagnostics.Request { Command = "camera" }, 10);
				if (!camera.GetProperty("IsMapView").GetBoolean())
					break;
			}
			catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
			{
				last = ex;
			}
			await Task.Delay(500);
		}
		if (camera.ValueKind != JsonValueKind.Object)
			throw new TimeoutException("The World Editor camera never became available.", last);
		double mapReadyMs = (DateTime.Now - processStart).TotalMilliseconds;
		RecordPhase("process_start_to_editor_camera", mapReadyMs);

		var adapter = VantaDiagnostics.AdapterInfoProvider?.Invoke();
		var report = new Dictionary<string, object>
		{
			["format"] = "vanta-bench/1",
			["label"] = options.Label,
			["started"] = DateTime.Now.ToString("O"),
			["machine"] = new { Gpu = adapter?.Name, DedicatedVramBytes = adapter?.DedicatedBytes, Environment.ProcessorCount, Os = Environment.OSVersion.VersionString },
			["frames_per_view"] = options.Frames,
			["settings"] = Settings.Snapshot(["Render.", "GTA6Map.", "Bench."]),
			["overrides"] = options.SettingOverrides.Select(o => $"{o.Key}={o.Value}").ToArray(),
		};

		var results = new List<object>();
		bool first = true;
		foreach (var view in views)
		{
			Console.Write("Bench", $"View {view.Name}...");
			results.Add(await MeasureView(view, options, encodePng, first));
			first = false;
		}
		report["views"] = results;
		report["phases_ms"] = new SortedDictionary<string, double>(phases);
		report["counters"] = new SortedDictionary<string, long>(counters);
		report["total_seconds"] = startup.Elapsed.TotalSeconds + mapReadyMs / 1000.0;

		string path = Path.GetFullPath(options.OutputPath);
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions
		{
			WriteIndented = true,
			DefaultIgnoreCondition = JsonIgnoreCondition.Never,
			NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
		}));
		Console.Write("Bench", $"Benchmark written to {path}");
	}

	private static View[] LoadViews(Options options)
	{
		View[] views = DefaultViews;
		if (!string.IsNullOrEmpty(options.ViewsPath))
		{
			views = JsonSerializer.Deserialize<View[]>(File.ReadAllText(options.ViewsPath),
				new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
			if (views == null || views.Length == 0)
				throw new ArgumentException("The views file has no views.");
			foreach (var v in views)
				if (string.IsNullOrWhiteSpace(v.Name) || v.Position?.Length != 3 || v.Rotation?.Length != 3)
					throw new ArgumentException("Each view needs name, position[3] and rotation[3].");
		}
		if (options.OnlyViews.Count > 0)
			views = views.Where(v => options.OnlyViews.Contains(v.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
		return views;
	}

	private static async Task<object> MeasureView(View view, Options options, Func<VantaDiagnostics.Frame, byte[]> encodePng, bool first)
	{
		await SendJson(new VantaDiagnostics.Request { Command = "set_camera", Position = view.Position, Rotation = view.Rotation, TimeOfDay = view.Time ?? 14f });

		// 2. Settle: no streaming pass pending, no model candidates left, no GPU upload queued, three polls in a row.
		var settle = Stopwatch.StartNew();
		int quiet = 0;
		bool settled = false;
		JsonElement lod = default;
		int polls = 0;
		while (settle.Elapsed.TotalSeconds < options.SettleTimeoutSeconds)
		{
			polls++;
			try
			{
				lod = await SendJson(new VantaDiagnostics.Request { Command = "inspect_lod", Filter = "\u0001" }, 30);
			}
			catch (TimeoutException)
			{
				continue;
			}
			catch (InvalidOperationException)
			{
				lod = default; // Not a streamed GTA VI world: only GPU uploads gate settling.
			}
			bool streaming = lod.ValueKind == JsonValueKind.Object && (lod.TryGetProperty("AnotherPassRequested", out var again) && again.GetBoolean()
				|| lod.TryGetProperty("RemainingCandidates", out var remaining) && remaining.GetInt32() > 0);
			int uploads = VantaDiagnostics.GpuUploadQueueProvider?.Invoke() ?? 0;
			quiet = !streaming && uploads == 0 ? quiet + 1 : 0;
			if (quiet >= 3)
			{
				settled = true;
				break;
			}
			await Task.Delay(250);
		}
		double settleMs = settle.Elapsed.TotalMilliseconds;
		if (first)
			RecordPhase("first_view_settle", settleMs);
		// Let LOD dissolves that started during the settle finish, so images compare steady state.
		for (var fades = Stopwatch.StartNew(); fades.Elapsed.TotalSeconds < 5; )
		{
			await SendJson(new VantaDiagnostics.Request { Command = "frame_stats" });
			if (LodFade.LastFrameFading == 0)
				break;
		}
		// A few frames for temporal effects and residency to converge.
		for (int i = 0; i < 10; i++)
			await SendJson(new VantaDiagnostics.Request { Command = "frame_stats" });

		// 3. Sample frames (CPU render-thread time, GPU timestamp time, counts, VRAM).
		var samples = new List<VantaDiagnostics.FrameStats>(options.Frames);
		for (int i = 0; i < options.Frames; i++)
		{
			object result = await Send(new VantaDiagnostics.Request { Command = "frame_stats", IncludeGpu = true }, TimeSpan.FromSeconds(20));
			if (result is VantaDiagnostics.FrameStats stats)
				samples.Add(stats);
		}
		var lastFrame = samples.LastOrDefault();
		object ab = options.AbOcclusion ? await MeasureOcclusionAb(options.Frames) : null;

		// 4. Image checksum: exact SHA-256 plus a 32x18 luminance signature for tolerant comparison.
		string sha = null;
		int[] signature = null;
		string png = null;
		if (await Send(new VantaDiagnostics.Request { Command = "capture" }, TimeSpan.FromSeconds(20)) is VantaDiagnostics.Frame frame)
		{
			sha = Convert.ToHexString(SHA256.HashData(frame.Rgba));
			signature = LuminanceSignature(frame, 32, 18);
			if (!string.IsNullOrEmpty(options.ImagesFolder) && encodePng != null)
			{
				Directory.CreateDirectory(options.ImagesFolder);
				png = Path.Combine(Path.GetFullPath(options.ImagesFolder), Sanitize(view.Name) + ".png");
				File.WriteAllBytes(png, encodePng(frame));
			}
		}

		return new
		{
			view.Name,
			view.Position,
			view.Rotation,
			Time = view.Time ?? 14f,
			Settled = settled,
			SettleMs = settleMs,
			SettlePolls = polls,
			Streaming = lod.ValueKind == JsonValueKind.Object ? new
			{
				SelectedEntities = Get(lod, "SelectedEntities"),
				CachedPieces = Get(lod, "CachedPieces"),
				CachedTextures = Get(lod, "CachedTextures"),
				MapFiles = Get(lod, "MapFiles"),
				PropInstances = Get(lod, "PropInstancesSubmitted"),
				GrassInstances = Get(lod, "GrassInstancesSubmitted"),
				ImpostorInstances = Get(lod, "ImpostorInstancesSubmitted"),
				ImpostorsCached = Get(lod, "ImpostorsCached"),
				PassMs = lod.TryGetProperty("PassMs", out var pass) ? pass.GetDouble() : (double?)null,
			} : null,
			Width = lastFrame?.Width,
			Height = lastFrame?.Height,
			CpuMs = Summary(samples.Select(s => s.CpuRenderMilliseconds)),
			GpuMs = Summary(samples.Where(s => s.GpuRenderMilliseconds.HasValue).Select(s => s.GpuRenderMilliseconds.Value)),
			MeshDraws = Summary(samples.Select(s => (double)s.MeshDraws)),
			Entities = Summary(samples.Select(s => (double)s.Entities)),
			Lights = Summary(samples.Select(s => (double)s.Lights)),
			OccludedEntities = Summary(samples.Select(s => (double)s.OccludedEntities)),
			OcclusionTested = Vanta.Core.Rendering.OcclusionCulling.LastTestedCount,
			OcclusionState = Vanta.Core.Rendering.OcclusionCulling.CaptureState,
			OcclusionDroppedReadbacks = Vanta.Core.Rendering.OcclusionCulling.DroppedReadbacks,
			LodFading = LodFade.LastFrameFading,
			Views = lastFrame?.Views,
			VramLocalBytes = lastFrame?.VramLocalBytes,
			VramEstimateBytes = lastFrame?.VramEstimateBytes,
			ManagedBytes = GC.GetTotalMemory(false),
			GpuCaches = VantaDiagnostics.GpuCacheStatsProvider?.Invoke(),
			OcclusionAb = ab,
			ImageSha256 = sha,
			ImageSignature = signature,
			Image = png,
		};
	}

	private static long? Get(JsonElement e, string name) =>
		e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;

	/// <summary>Alternates occlusion culling off/on in four blocks of frames and summarises each side.</summary>
	private static async Task<object> MeasureOcclusionAb(int frames)
	{
		bool original = Vanta.Core.Rendering.OcclusionCulling.Enabled.GetBool();
		var on = new List<VantaDiagnostics.FrameStats>();
		var off = new List<VantaDiagnostics.FrameStats>();
		int block = Math.Max(5, frames / 2);
		try
		{
			for (int b = 0; b < 4; b++)
			{
				bool enable = b % 2 == 1;
				await SendJson(new VantaDiagnostics.Request { Command = "set_render_options", Occlusion = enable });
				// Re-enabling needs a few frames before a depth grid is published again.
				for (int i = 0; i < 8; i++)
					await SendJson(new VantaDiagnostics.Request { Command = "frame_stats" });
				for (int i = 0; i < block; i++)
				{
					if (await Send(new VantaDiagnostics.Request { Command = "frame_stats", IncludeGpu = true }, TimeSpan.FromSeconds(20)) is VantaDiagnostics.FrameStats stats)
						(enable ? on : off).Add(stats);
				}
			}
		}
		finally
		{
			await SendJson(new VantaDiagnostics.Request { Command = "set_render_options", Occlusion = original });
		}
		object Side(List<VantaDiagnostics.FrameStats> list) => new
		{
			CpuMs = Summary(list.Select(s => s.CpuRenderMilliseconds)),
			GpuMs = Summary(list.Where(s => s.GpuRenderMilliseconds.HasValue).Select(s => s.GpuRenderMilliseconds.Value)),
			MeshDraws = Summary(list.Select(s => (double)s.MeshDraws)),
			OccludedEntities = Summary(list.Select(s => (double)s.OccludedEntities)),
		};
		return new { On = Side(on), Off = Side(off) };
	}

	private static object Summary(IEnumerable<double> values)
	{
		var sorted = values.Where(double.IsFinite).OrderBy(v => v).ToArray();
		if (sorted.Length == 0)
			return null;
		double P(double q) => sorted[Math.Clamp((int)Math.Ceiling(q * sorted.Length) - 1, 0, sorted.Length - 1)];
		return new { Mean = sorted.Average(), P50 = P(0.5), P95 = P(0.95), Min = sorted[0], Max = sorted[^1], Count = sorted.Length };
	}

	/// <summary>Average 8-bit luma per cell of a grid; used to compare images with a tolerance.</summary>
	public static int[] LuminanceSignature(VantaDiagnostics.Frame frame, int cols, int rows)
	{
		var sums = new long[cols * rows];
		var counts = new int[cols * rows];
		for (int y = 0; y < frame.Height; y++)
		{
			int cy = Math.Min(rows - 1, y * rows / frame.Height);
			int row = y * frame.Width * 4;
			for (int x = 0; x < frame.Width; x++)
			{
				int i = row + x * 4;
				int cell = cy * cols + Math.Min(cols - 1, x * cols / frame.Width);
				sums[cell] += (frame.Rgba[i] * 54 + frame.Rgba[i + 1] * 183 + frame.Rgba[i + 2] * 19) >> 8;
				counts[cell]++;
			}
		}
		var result = new int[cols * rows];
		for (int i = 0; i < result.Length; i++)
			result[i] = counts[i] == 0 ? 0 : (int)(sums[i] / counts[i]);
		return result;
	}
}
