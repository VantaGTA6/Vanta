using System;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Xunit.Abstractions;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public sealed class SixMWorldSceneTests : IDisposable
{
	private readonly ITestOutputHelper _output;
	public SixMWorldSceneTests(ITestOutputHelper output) => _output = output;
	private readonly string _directory = Directory.CreateTempSubdirectory("vanta-sixm-test-").FullName;
	private static readonly BoundingBox Bounds = new(new Vector3(-120), new Vector3(120));
	private static readonly MapEditPlacement Prop = new("new:00000000000000000000000000000001", "levels.rpf@1456",
		"nome editado no Vanta", new Vector3(-60.00001f, 59.99998f, 2.50004f), new Quaternion(0, 0, 0, 2),
		Vector3.One, false);
	private static readonly ArchetypeLod CatalogProp = new() { ModelId = "LEVELS.RPF@1456", Archetype = 0xa1b2 };

	[Fact]
	public void SavesStableSceneWithCatalogHashAndOptionalSpawn()
	{
		string first = Path.Combine(_directory, "first.sixm-scene.json");
		string second = Path.Combine(_directory, "second.sixm-scene.json");
		Vector3 spawn = new(-61, 61, 2);
		var other = Prop with { Key = "new:00000000000000000000000000000002", Position = Vector3.One };
		Assert.Equal(3, SixMWorldScene.Save(first, "cidade-rp", "1.2.0", Bounds, [Prop, other], [CatalogProp], spawn));
		Assert.Equal(3, SixMWorldScene.Save(second, "cidade-rp", "1.2.0", Bounds, [other, Prop], [CatalogProp], spawn));

		byte[] bytes = File.ReadAllBytes(first);
		Assert.Equal(bytes, File.ReadAllBytes(second));
		using var json = JsonDocument.Parse(bytes);
		var scene = json.RootElement;
		Assert.Equal("sixm.world-scene", scene.GetProperty("format").GetString());
		var entities = scene.GetProperty("entities").EnumerateArray().ToArray();
		var prop = entities[0];
		Assert.Equal("00000000-0000-0000-0000-000000000001", prop.GetProperty("guid").GetString());
		Assert.Equal("joaat:0x0000a1b2", prop.GetProperty("archetype").GetString());
		var transform = prop.GetProperty("transform");
		Assert.Equal(new double[] { -60, 60, 2.5 }, transform.GetProperty("position").EnumerateArray().Select(n => n.GetDouble()));
		Assert.Equal(1, transform.GetProperty("rotation")[3].GetDouble());
		var spawnEntity = Assert.Single(entities, e => e.GetProperty("kind").GetString() == "spawn_point");
		Assert.False(spawnEntity.TryGetProperty("archetype", out _));
		Assert.False(transform.TryGetProperty("scale", out _));
		Assert.DoesNotContain("levels.rpf", scene.GetRawText());
		Assert.DoesNotContain("nome editado", scene.GetRawText());
	}

	[Fact]
	public void RefusesLossyExportsWithoutOverwritingTheDestination()
	{
		string path = Path.Combine(_directory, "existing.sixm-scene.json");
		File.WriteAllText(path, "previous");
		Assert.Contains("mapa base", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [Prop, Prop with { Key = "levels.rpf@23#1", Deleted = true }], [CatalogProp], null)).Message);
		Assert.Contains("escala", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [Prop with { Scale = new Vector3(2) }], [CatalogProp], null)).Message);
		Assert.Contains("arquétipo único", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [Prop], [CatalogProp, new ArchetypeLod { ModelId = Prop.ModelId, Archetype = 0xabcd }], null)).Message);
		Assert.Contains("arquétipo único", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [Prop], [], null)).Message);
		Assert.Equal("previous", File.ReadAllText(path));
	}

	[Fact]
	public void LeavesOutWhatTheFormatCannotHoldWhenAsked()
	{
		string path = Path.Combine(_directory, "partial.sixm-scene.json");
		var baseChange = Prop with { Key = "levels.rpf@23#1", Deleted = true };
		var scaled = Prop with { Key = "new:00000000000000000000000000000002", Scale = new Vector3(2) };
		Assert.Equal((1, 1), SixMWorldScene.CountUnsupported([Prop, baseChange, scaled]));
		Assert.Equal((0, 0), SixMWorldScene.CountUnsupported([Prop, scaled with { Deleted = true }]));
		Assert.Equal(1, SixMWorldScene.Save(path, "mapa", "1.0.0", Bounds, [Prop, baseChange, scaled], [CatalogProp], null, leaveOutUnsupported: true));
		Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0", Bounds, [baseChange], [CatalogProp], null, leaveOutUnsupported: true));
	}

	[Fact]
	public void AcceptsFractionalBoundsAndCoordinatesRoundedTogether()
	{
		string path = Path.Combine(_directory, "boundary.sixm-scene.json");
		var bounds = new BoundingBox(new Vector3(-119.33336f), new Vector3(119.33336f));
		Assert.Equal(2, SixMWorldScene.Save(path, "mapa", "1.0.0", bounds,
			[Prop with { Position = bounds.Maximum }], [CatalogProp], bounds.Minimum));
		using var json = JsonDocument.Parse(File.ReadAllBytes(path));
		var scene = json.RootElement;
		var max = scene.GetProperty("bounds").GetProperty("max");
		var min = scene.GetProperty("bounds").GetProperty("min");
		var prop = Assert.Single(scene.GetProperty("entities").EnumerateArray(), e => e.GetProperty("kind").GetString() == "prop");
		var spawn = Assert.Single(scene.GetProperty("entities").EnumerateArray(), e => e.GetProperty("kind").GetString() == "spawn_point");
		Assert.Equal(119.3334, max[0].GetDouble());
		Assert.Equal(-119.3334, min[0].GetDouble());
		Assert.Equal(max.EnumerateArray().Select(n => n.GetDouble()), prop.GetProperty("transform").GetProperty("position").EnumerateArray().Select(n => n.GetDouble()));
		Assert.Equal(min.EnumerateArray().Select(n => n.GetDouble()), spawn.GetProperty("transform").GetProperty("position").EnumerateArray().Select(n => n.GetDouble()));
	}

	[Fact]
	public void RefusesCollapsedBoundsAndCoordinatesOutsideUnroundedWorld()
	{
		string path = Path.Combine(_directory, "existing.sixm-scene.json");
		File.WriteAllText(path, "previous");
		var collapsed = new BoundingBox(Vector3.Zero, new Vector3(.00001f, 1, 1));
		Assert.Contains("limites", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			collapsed, [], [], Vector3.Zero)).Message);
		Assert.Contains("fora dos limites", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [], [], new Vector3(-120.00001f, 0, 0))).Message);
		Assert.Equal("previous", File.ReadAllText(path));
	}

	[Theory]
	[InlineData(120f, 0f)]
	[InlineData(0f, 120f)]
	[InlineData(119.99998f, 0f)]
	[InlineData(0f, 119.99998f)]
	public void RefusesBoundaryCellsWithNoAreaInWorld(float x, float y)
	{
		string path = Path.Combine(_directory, "existing.sixm-scene.json");
		File.WriteAllText(path, "previous");
		Assert.Contains("fronteira", Assert.Throws<InvalidDataException>(() => SixMWorldScene.Save(path, "mapa", "1.0.0",
			Bounds, [], [], new Vector3(x, y, 0))).Message);
		Assert.Equal("previous", File.ReadAllText(path));
	}

	[Fact]
	public void AcceptsLowerCellEdgeAndInclusiveVerticalBound()
	{
		string path = Path.Combine(_directory, "boundary.sixm-scene.json");
		Assert.Equal(1, SixMWorldScene.Save(path, "mapa", "1.0.0", Bounds, [], [], new Vector3(-120, -120, 120)));
	}

	[SkippableFact]
	public void OfficialSixMToolsBuildValidateAndLoadTheExport()
	{
		string bin = Environment.GetEnvironmentVariable("VANTA_SIXM_TEST_BIN");
		Skip.IfNot(!string.IsNullOrWhiteSpace(bin), "Informe VANTA_SIXM_TEST_BIN com a pasta dos executáveis do SixM.");
		string worldpkg = Path.Combine(bin, "worldpkg.exe");
		string server = Path.Combine(bin, "sixm-server.exe");
		Skip.IfNot(File.Exists(worldpkg) && File.Exists(server), "Executáveis worldpkg.exe e sixm-server.exe ausentes.");
		string path = Path.Combine(_directory, "world.sixm-scene.json");
		string package = Path.Combine(_directory, "world-package");
		string config = Path.Combine(_directory, "server.json");
		string resources = Directory.CreateDirectory(Path.Combine(_directory, "resources")).FullName;
		var fractionalBounds = new BoundingBox(new Vector3(-119.33336f), new Vector3(119.33336f));
		SixMWorldScene.Save(path, "cidade-rp", "1.2.0", fractionalBounds,
			[Prop, Prop with { Key = "new:00000000000000000000000000000002", Position = fractionalBounds.Maximum }],
			[CatalogProp], fractionalBounds.Minimum);
		Run(worldpkg, "build", path, package);
		Assert.Contains("entities=3", Run(worldpkg, "validate", package));
		File.WriteAllText(config, JsonSerializer.Serialize(new
		{
			format = "sixm.server-config", world_package = package, resources_dir = resources
		}));
		Assert.Contains("check ok", Run(server, config, "--check"));
	}

	[SkippableTheory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task DedicatedHeadlessReceivesWorldAndSpawnFromVantaPackage(bool crossBoundary)
	{
		string bin = Environment.GetEnvironmentVariable("VANTA_SIXM_TEST_BIN");
		Skip.IfNot(!string.IsNullOrWhiteSpace(bin), "Informe VANTA_SIXM_TEST_BIN com os executáveis SixM.");
		string worldpkg = Path.Combine(bin, "worldpkg.exe");
		string dedicated = Path.Combine(bin, "sixm-dedicated.exe");
		string headless = Path.Combine(bin, "sixm-headless.exe");
		Skip.IfNot(File.Exists(worldpkg) && File.Exists(dedicated) && File.Exists(headless), "Executáveis dedicados/cliente headless/worldpkg ausentes.");
		string scene = Path.Combine(_directory, "authored.sixm-scene.json");
		string package = Path.Combine(_directory, "world");
		string config = Path.Combine(_directory, "server.json");
		string resources = Directory.CreateDirectory(Path.Combine(_directory, "resources")).FullName;
		var spawn = crossBoundary ? new Vector3(12.25f, 59.5f, 3.75f) : new Vector3(12.25f, -27.5f, 3.75f);
		var first = Prop with { Position = spawn + new Vector3(4,1,0) };
		var second = first with { Key = "new:00000000000000000000000000000002", Position = crossBoundary ? new Vector3(12,185,3.75f) : spawn + new Vector3(-4,2,0) };
		var worldBounds = crossBoundary ? new BoundingBox(new Vector3(-300),new Vector3(300)) : Bounds;
		Assert.Equal(3, SixMWorldScene.Save(scene, "vanta-authored-qa", "1.3.0", worldBounds, [first, second], [CatalogProp], spawn));
		_output.WriteLine(Run(worldpkg, "build", scene, package));
		Assert.Contains("entities=3", Run(worldpkg, "validate", package));
		File.WriteAllText(config, JsonSerializer.Serialize(new
		{
			format = "sixm.server-config", world_package = package, resources_dir = resources,
			tick_hz = 30, script_limits = new { max_instructions_per_tick = 1000000, max_instructions_per_tick_total = 2000000 },
			net = new { bind = "127.0.0.1:0", insecure_dev_auth = true }
		}));

		// Isolated, ephemeral loopback server and synthetic, non-game headless client.
		var info = new ProcessStartInfo(dedicated)
		{
			UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
			RedirectStandardError = true, RedirectStandardInput = true
		};
		info.ArgumentList.Add(config);
		using var process = new Process { StartInfo = info };
		var lines = new ConcurrentQueue<string>();
		var ready = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		process.OutputDataReceived += (_, e) =>
		{
			if (e.Data == null) return;
			lines.Enqueue(e.Data);
			try
			{
				using var doc = JsonDocument.Parse(e.Data);
				var root = doc.RootElement;
				if (root.TryGetProperty("event", out var ev) && ev.GetString() == "ready" &&
					root.TryGetProperty("addr", out var addr)) ready.TrySetResult(addr.GetString());
			}
			catch (JsonException) { }
		};
		Assert.True(process.Start());
		process.BeginOutputReadLine();
		var stderr = process.StandardError.ReadToEndAsync();
		try
		{
			string addr = await ready.Task.WaitAsync(TimeSpan.FromSeconds(20));
			Assert.StartsWith("127.0.0.1:", addr);
			string clientOutput = Run(headless, "join", "--addr", addr, "--name", "vanta_qa", "--duration", "3");
			_output.WriteLine(clientOutput);
			var clientEvents = clientOutput.Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries)
				.Select(line => JsonDocument.Parse(line).RootElement.Clone()).ToArray();
			var owned = Assert.Single(clientEvents, e => e.GetProperty("event").GetString() == "owned");
			var pos = owned.GetProperty("pos").EnumerateArray().Select(n => n.GetSingle()).ToArray();
			Assert.Equal(3,pos.Length);
			Assert.InRange(Math.Abs(pos[0]-spawn.X),0,.001f);
			Assert.InRange(Math.Abs(pos[1]-spawn.Y),0,.001f);
			Assert.InRange(Math.Abs(pos[2]-spawn.Z),0,.001f);
			var report = Assert.Single(clientEvents, e => e.GetProperty("event").GetString() == "report");
			Assert.Equal(1,report.GetProperty("net_events").GetProperty("sixm:world").GetInt32());
			Assert.Equal(crossBoundary ? 3 : 1, report.GetProperty("net_events").GetProperty("sixm:cell:enter").GetInt32());
			Assert.True(report.GetProperty("own_moved_m").GetDouble() > 1);
			Assert.True(owned.GetProperty("net_id").GetUInt64() > 0);
			// A package accepted by the server is not evidence of in-game realization of props.
			await process.StandardInput.WriteLineAsync("quit");
			await process.StandardInput.FlushAsync();
			await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
			Assert.Equal(0,process.ExitCode);
			Assert.Contains(lines, line => line.Contains("\"event\":\"world_loaded\"",StringComparison.Ordinal) && line.Contains("\"world_id\":\"vanta-authored-qa\"",StringComparison.Ordinal));
			Assert.Contains(lines, line => line.Contains("\"shutdown_complete\"",StringComparison.Ordinal));
		}
		finally
		{
			if (!process.HasExited)
			{
				process.Kill(entireProcessTree:true);
				await process.WaitForExitAsync();
			}
			_output.WriteLine(string.Join(Environment.NewLine,lines));
			_output.WriteLine(await stderr);
		}
	}
	private static MapEditPlacement[] DenseProps(int count,Vector3 position) =>
		Enumerable.Range(1,count).Select(i=>Prop with {Key=$"new:{i:x32}",Position=position}).ToArray();

	[Fact]
	public void CellEnterPayloadLimitCountsSpawnAndPreservesPreviousExport()
	{
		string path=Path.Combine(_directory,"dense.sixm-scene.json");
		Assert.Equal(104,SixMWorldScene.Save(path,"dense","1.0.0",Bounds,
			DenseProps(103,Vector3.One),[CatalogProp],Vector3.One));
		byte[] previous=File.ReadAllBytes(path);
		var ex=Assert.Throws<InvalidDataException>(()=>SixMWorldScene.Save(path,"dense","1.0.0",Bounds,
			DenseProps(104,Vector3.One),[CatalogProp],Vector3.One));
		Assert.Contains("sixm:cell:enter",ex.Message);
		Assert.Equal(previous,File.ReadAllBytes(path));
		// The count is per quantized cell: a large scene split across cells is still supported.
		var twoCells=DenseProps(104,Vector3.One).Concat(DenseProps(104,new Vector3(61,1,1))
			.Select((p,i)=>p with {Key=$"new:{i+105:x32}"}));
		Assert.Equal(208,SixMWorldScene.Save(path,"dense","1.0.0",Bounds,twoCells,[CatalogProp],null));
	}

	[Fact]
	public void CellEnterPayloadIncludesSignedCellCoordinatesNotOnlyCount()
	{
		string path=Path.Combine(_directory,"distant.sixm-scene.json");
		var p=new Vector3(-60000000,-60000000,1);
		var bounds=new BoundingBox(new Vector3(p.X,p.Y,-10),new Vector3(p.X+60,p.Y+60,10));
		Assert.Equal(103,SixMWorldScene.Save(path,"dense","1.0.0",bounds,DenseProps(103,p),[CatalogProp],null));
		byte[] previous=File.ReadAllBytes(path);
		Assert.Contains("sixm:cell:enter",Assert.Throws<InvalidDataException>(()=>SixMWorldScene.Save(
			path,"dense","1.0.0",bounds,DenseProps(104,p),[CatalogProp],null)).Message);
		Assert.Equal(previous,File.ReadAllBytes(path));
	}

	[SkippableTheory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task DensePackageCellEventMatchesNetworkBudgetAndGuidPayload(bool overBudget)
	{
		string bin=Environment.GetEnvironmentVariable("VANTA_SIXM_TEST_BIN");
		Skip.IfNot(!string.IsNullOrWhiteSpace(bin),"Informe VANTA_SIXM_TEST_BIN com os executáveis SixM.");
		string worldpkg=Path.Combine(bin,"worldpkg.exe"),dedicated=Path.Combine(bin,"sixm-dedicated.exe"),
			headless=Path.Combine(bin,"sixm-headless.exe");
		Skip.IfNot(File.Exists(worldpkg)&&File.Exists(dedicated)&&File.Exists(headless),"Executáveis SixM ausentes.");
		string scene=Path.Combine(_directory,"dense.sixm-scene.json");
		string package=Path.Combine(_directory,"world");
		string config=Path.Combine(_directory,"server.json");
		string resources=Directory.CreateDirectory(Path.Combine(_directory,"resources")).FullName;
		string qaResource=Directory.CreateDirectory(Path.Combine(resources,"vanta_qa")).FullName;
		File.WriteAllText(Path.Combine(qaResource,"resource.json"),JsonSerializer.Serialize(new {
			format="sixm.resource",schema_version=1,name="vanta_qa",version="1.0.0",
			server_scripts=new[]{"main.lua"},capabilities=new[]{"sixm.events.net"}
		}));
		File.WriteAllText(Path.Combine(qaResource,"main.lua"),"""
			RegisterNetEvent("vanta:qa:echo", function(x,y,first,last)
			  print("vanta-cell-payload "..tostring(x).." "..tostring(y).." "..tostring(first).." "..tostring(last))
			  TriggerClientEvent("vanta:qa:ack", source)
			end)
			""");
		string profile=Path.Combine(_directory,"profile.json");
		File.WriteAllText(profile,"""
			{"steps":[{"wait":"sixm:cell:enter","capture":{"x":"/0/x","y":"/0/y","first":"/0/entities/0","last":"/0/entities/103"}},
			{"event":"vanta:qa:echo","args":["$x","$y","$first","$last"]},{"wait":"vanta:qa:ack"}]}
			""");
		Assert.Equal(104,SixMWorldScene.Save(scene,"dense-qa","1.0.0",Bounds,
			DenseProps(103,Vector3.One),[CatalogProp],Vector3.One));
		var sceneNode=JsonNode.Parse(File.ReadAllText(scene));
		if(overBudget)
		{
			// Hand-authored reference-only control that bypasses the Vanta preflight:
			// offline schema accepts it even though current network cannot deliver this cell.
			var extra=sceneNode["entities"].AsArray()[0].DeepClone();
			extra["guid"]="00000000-0000-0000-0000-000000000068";
			sceneNode["entities"].AsArray().Add(extra);
			File.WriteAllText(scene,sceneNode.ToJsonString());
		}
		string firstGuid=sceneNode["entities"].AsArray().Select(x=>x["guid"].GetValue<string>()).Order().First();
		string lastGuid=sceneNode["entities"].AsArray().Select(x=>x["guid"].GetValue<string>()).Order().Last();
		_output.WriteLine(Run(worldpkg,"build",scene,package));
		Assert.Contains($"entities={(overBudget?105:104)}",Run(worldpkg,"validate",package));
		File.WriteAllText(config,JsonSerializer.Serialize(new {
			format="sixm.server-config",world_package=package,resources_dir=resources,
			start=new[]{"vanta_qa"},grants=new {vanta_qa=new[]{"sixm.events.net"}},
			tick_hz=30,script_limits=new {max_instructions_per_tick=1000000,max_instructions_per_tick_total=2000000},
			net=new {bind="127.0.0.1:0",insecure_dev_auth=true}
		}));

		var info=new ProcessStartInfo(dedicated) {
			UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
			RedirectStandardError=true,RedirectStandardInput=true
		};
		info.ArgumentList.Add(config);
		using var process=new Process {StartInfo=info};
		var lines=new ConcurrentQueue<string>();
		var ready=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		process.OutputDataReceived+=(_,e)=>{
			if(e.Data==null)return;
			lines.Enqueue(e.Data);
			try {
				using var doc=JsonDocument.Parse(e.Data);
				var root=doc.RootElement;
				if(root.TryGetProperty("event",out var ev)&&ev.GetString()=="ready"&&root.TryGetProperty("addr",out var addr))
					ready.TrySetResult(addr.GetString());
			}catch(JsonException){}
		};
		Assert.True(process.Start());
		process.BeginOutputReadLine();
		var stderr=process.StandardError.ReadToEndAsync();
		try
		{
			string addr=await ready.Task.WaitAsync(TimeSpan.FromSeconds(20));
			Assert.StartsWith("127.0.0.1:",addr);
			string clientOutput=Run(headless,"join","--addr",addr,"--name","vanta_dense_qa","--duration","3","--profile",profile);
			_output.WriteLine(clientOutput);
			var report=Assert.Single(clientOutput.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries)
				.Select(line=>JsonDocument.Parse(line).RootElement.Clone()),e=>e.GetProperty("event").GetString()=="report");
			var events=report.GetProperty("net_events");
			Assert.Equal(1,events.GetProperty("sixm:world").GetInt32());
			Assert.Equal(overBudget?0:1,events.TryGetProperty("sixm:cell:enter",out var cell)?cell.GetInt32():0);
			Assert.Equal(overBudget?0:1,events.TryGetProperty("vanta:qa:ack",out var ack)?ack.GetInt32():0);
			await process.StandardInput.WriteLineAsync("quit");
			await process.StandardInput.FlushAsync();
			await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
			Assert.Equal(0,process.ExitCode);
			if(!overBudget)
				Assert.Contains(lines,line=>line.Contains($"vanta-cell-payload 0 0 {firstGuid} {lastGuid}",StringComparison.Ordinal));
			else
				Assert.DoesNotContain(lines,line=>line.Contains("vanta-cell-payload",StringComparison.Ordinal));
		}
		finally
		{
			if(!process.HasExited)
			{
				process.Kill(entireProcessTree:true);await process.WaitForExitAsync();
			}
			_output.WriteLine(string.Join(Environment.NewLine,lines));
			_output.WriteLine(await stderr);
		}
	}
	private static string Run(string executable, params string[] arguments)
	{
		var start = new ProcessStartInfo(executable)
		{
			UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
		};
		foreach (string argument in arguments)
			start.ArgumentList.Add(argument);
		using var process = Process.Start(start);
		var stdout = process.StandardOutput.ReadToEndAsync();
		var stderr = process.StandardError.ReadToEndAsync();
		if (!process.WaitForExit(15000))
		{
			process.Kill(entireProcessTree: true);
			throw new TimeoutException(Path.GetFileName(executable));
		}
		Assert.True(process.ExitCode == 0, stderr.GetAwaiter().GetResult());
		return stdout.GetAwaiter().GetResult();
	}

	public void Dispose() => Directory.Delete(_directory, recursive: true);
}
