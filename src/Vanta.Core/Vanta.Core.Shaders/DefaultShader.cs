using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class DefaultShader : Shader
{
	public enum ParamsMapConfig : uint
	{
		Standard = 0u,
		RSmoothnessGMetal = Standard,
		RRoughnessGMetal = 1u,
		SmoothnessMaskedMult = 4u,
		SmoothnessMult = 5u,
		RMetalGRoughness = 10u,
		RRoughness = 11u,
		GSmoothness = 12u,
		PushDownZ = 41u,
		NMAlphaSmoothness = 50u,
		DirectSmoothnessMetalAO = 51u
	}

	public enum NormalMapConfig : uint
	{
		Standard = 0u,
		Direct = 1u,
		DirectXZY = 2u,
		DirectWY = 3u,
		NormalmapYW = 30u,
		SwapTangentBitangent = 50u,
		DetailNormSpec = 100u,
		WorldZXY = 7701u
	}

	public enum TextureModeConfig : uint
	{
		Standard = 0u,
		TwoLayerAlbedo = 2u,
		TwoLayerFullBlend = 3u
	}

	public enum TextureSlot : uint
	{
		Albedo,
		Normal,
		Params,
		Noise,
		Tint,
		Albedo2,
		Normal2,
		Params2
	}

	public ShaderCodeVS VSForward = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSF");

	public ShaderCodeVS VSForwardEx = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSFEx");

	public ShaderCodeVS VSForwardSkin = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSFSkin");

	public ShaderCodeVS VSForwardExSkin = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSFExSkin");

	public ShaderCodeVS VSDeferred = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSD");

	public ShaderCodeVS VSDeferredEx = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSDEx");

	public ShaderCodeVS VSDeferredSkin = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSDSkin");

	public ShaderCodeVS VSDeferredExSkin = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSDExSkin");

	public ShaderCodeVS VSShadow = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSS");

	public ShaderCodeVS VSShadowSkin = CoreShaders.GetCode<ShaderCodeVS>("DefaultVSSSkin");

	public ShaderCodePS PSForward = CoreShaders.GetCode<ShaderCodePS>("DefaultPSF");

	public ShaderCodePS PSForwardEx = CoreShaders.GetCode<ShaderCodePS>("DefaultPSFEx");

	public ShaderCodePS PSDeferred = CoreShaders.GetCode<ShaderCodePS>("DefaultPSD");

	public ShaderCodePS PSDeferredEx = CoreShaders.GetCode<ShaderCodePS>("DefaultPSDEx");

	public ShaderCodePS PSShadow = CoreShaders.GetCode<ShaderCodePS>("DefaultPSS");

	public ShaderTexture AlbedoMap = new ShaderTexture("AlbedoMap");

	public ShaderTexture NormalMap = new ShaderTexture("NormalMap");

	public ShaderTexture ParamsMap = new ShaderTexture("ParamsMap");

	public ShaderTexture NoiseMap = new ShaderTexture("NoiseMap");

	public ShaderTexture Shadowmap = new ShaderTexture("Shadowmap");

	public ShaderTexture TintMap = new ShaderTexture("TintMap");

	public ShaderTexture AlbedoMap2 = new ShaderTexture("AlbedoMap2");

	public ShaderTexture NormalMap2 = new ShaderTexture("NormalMap2");

	public ShaderTexture ParamsMap2 = new ShaderTexture("ParamsMap2");

	public ShaderTexture Instances1 = new ShaderTexture("Instances1");

	public ShaderTexture Instances2 = new ShaderTexture("Instances2");

	public ShaderTexture InstanceRotations = new ShaderTexture("InstanceRotations");

	public ShaderTechnique Forward = new ShaderTechnique("Forward");

	public ShaderTechnique ForwardEx = new ShaderTechnique("ForwardEx");

	public ShaderTechnique ForwardSkin = new ShaderTechnique("ForwardSkin");

	public ShaderTechnique ForwardExSkin = new ShaderTechnique("ForwardExSkin");

	public ShaderTechnique Deferred = new ShaderTechnique("Deferred");

	public ShaderTechnique DeferredEx = new ShaderTechnique("DeferredEx");

	public ShaderTechnique DeferredSkin = new ShaderTechnique("DeferredSkin");

	public ShaderTechnique DeferredExSkin = new ShaderTechnique("DeferredExSkin");

	public ShaderTechnique VantaTwoLayerDeferred;
	public ShaderTechnique VantaFourLayerDeferred;
	public ShaderTechnique VantaStandardDirtDeferred;
	public ShaderTechnique VantaGroundDecalTintDeferred;
	public ShaderTechnique VantaCutoutClipDeferred;
	public ShaderTechnique VantaCutoutClipForward;

	public const uint GroundDecalTintMarker = 0x4744544Eu;
	private readonly ShaderTexture[] GroundNormals = [new("GroundNormal0"), new("GroundNormal1"), new("GroundNormal2"), new("GroundNormal3")];
	private readonly ShaderTexture[] GroundMaterial = [new("GroundData0"), new("GroundData1"), new("GroundData2"), new("GroundData3"),
		new("GroundHeightConstants"), new("GroundTintMap"), new("GroundTintConstants"), new("GroundPageTable"), new("GroundPageAtlas")];

	public ShaderTechnique Shadow = new ShaderTechnique("Shadow");

	public ShaderTechnique ShadowSkin = new ShaderTechnique("ShadowSkin");

	public DefaultShaderInstVars InstVars = new DefaultShaderInstVars();

	public DefaultShaderBoneVars BoneVars = new DefaultShaderBoneVars();

	public DefaultShaderClothVars ClothVars = new DefaultShaderClothVars();

	public DefaultShaderSceneVars SceneVars = new DefaultShaderSceneVars();

	public DefaultShaderMeshVars MeshVars = new DefaultShaderMeshVars();

	public DefaultShaderShadowmapVars ShadowmapVars = new DefaultShaderShadowmapVars();

	public GpuSBuffer<Matrix3x4> InstanceRotationMatrices;

	public DataBag2 MeshVarsDefault;

	public DefaultShader()
	{
		Name = "Default";
		VarBuffers[InstVars.Name] = InstVars;
		VarBuffers[BoneVars.Name] = BoneVars;
		VarBuffers[ClothVars.Name] = ClothVars;
		VarBuffers[SceneVars.Name] = SceneVars;
		VarBuffers[MeshVars.Name] = MeshVars;
		VarBuffers[ShadowmapVars.Name] = ShadowmapVars;
		AllCode = new ShaderCode[15]
		{
			VSForward, VSForwardEx, VSForwardSkin, VSForwardExSkin, VSDeferred, VSDeferredEx, VSDeferredSkin, VSDeferredExSkin, VSShadow, VSShadowSkin,
			PSForward, PSForwardEx, PSDeferred, PSDeferredEx, PSShadow
		};
		VSForward.RequiredVertexLayout = new VertexLayout("PNCTX");
		VSForwardEx.RequiredVertexLayout = new VertexLayout("PNCCCTTTX");
		VSForwardSkin.RequiredVertexLayout = new VertexLayout("PWWIINCTX");
		VSForwardExSkin.RequiredVertexLayout = new VertexLayout("PWWIINCCCTTTX");
		VSDeferred.RequiredVertexLayout = VSForward.RequiredVertexLayout;
		VSDeferredEx.RequiredVertexLayout = VSForwardEx.RequiredVertexLayout;
		VSDeferredSkin.RequiredVertexLayout = VSForwardSkin.RequiredVertexLayout;
		VSDeferredExSkin.RequiredVertexLayout = VSForwardExSkin.RequiredVertexLayout;
		VSShadow.RequiredVertexLayout = new VertexLayout("PCCT");
		VSShadowSkin.RequiredVertexLayout = new VertexLayout("PWWIIT");
		VSForward.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars, ShadowmapVars);
		VSForwardEx.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars, ShadowmapVars);
		VSForwardSkin.InitVars(InstVars, BoneVars, ClothVars, SceneVars, MeshVars, ShadowmapVars);
		VSForwardExSkin.InitVars(InstVars, BoneVars, ClothVars, SceneVars, MeshVars, ShadowmapVars);
		VSDeferred.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		VSDeferredEx.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		VSDeferredSkin.InitVars(InstVars, BoneVars, ClothVars, SceneVars, MeshVars);
		VSDeferredExSkin.InitVars(InstVars, BoneVars, ClothVars, SceneVars, MeshVars);
		VSShadow.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		VSShadowSkin.InitVars(InstVars, BoneVars, ClothVars, SceneVars, MeshVars);
		PSForward.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars, ShadowmapVars);
		PSForwardEx.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars, ShadowmapVars);
		PSDeferred.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		PSDeferredEx.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		PSShadow.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
		VSForward.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSForwardEx.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSForwardSkin.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSForwardExSkin.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSDeferred.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSDeferredEx.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSDeferredSkin.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSDeferredExSkin.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap, null, TintMap);
		VSShadow.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap);
		VSShadowSkin.InitTextures(Instances1, Instances2, InstanceRotations, NoiseMap);
		PSForward.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, Shadowmap, TintMap);
		PSForwardEx.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, Shadowmap, TintMap, AlbedoMap2, NormalMap2, ParamsMap2);
		PSDeferred.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, null, TintMap);
		PSDeferredEx.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, null, TintMap, AlbedoMap2, NormalMap2, ParamsMap2);
		PSShadow.InitTextures(AlbedoMap);
		Forward.Init(new ShaderPass(VSForward, PSForward));
		ForwardEx.Init(new ShaderPass(VSForwardEx, PSForwardEx));
		ForwardSkin.Init(new ShaderPass(VSForwardSkin, PSForward));
		ForwardExSkin.Init(new ShaderPass(VSForwardExSkin, PSForwardEx));
		Deferred.Init(new ShaderPass(VSDeferred, PSDeferred));
		DeferredEx.Init(new ShaderPass(VSDeferredEx, PSDeferredEx));
		DeferredSkin.Init(new ShaderPass(VSDeferredSkin, PSDeferred));
		DeferredExSkin.Init(new ShaderPass(VSDeferredExSkin, PSDeferredEx));
		Shadow.Init(new ShaderPass(VSShadow, PSShadow));
		ShadowSkin.Init(new ShaderPass(VSShadowSkin, PSShadow));
		Techniques[Forward.Name] = Forward;
		Techniques[ForwardEx.Name] = ForwardEx;
		Techniques[ForwardSkin.Name] = ForwardSkin;
		Techniques[ForwardExSkin.Name] = ForwardExSkin;
		Techniques[Deferred.Name] = Deferred;
		Techniques[DeferredEx.Name] = DeferredEx;
		Techniques[DeferredSkin.Name] = DeferredSkin;
		Techniques[DeferredExSkin.Name] = DeferredExSkin;
		Techniques[Shadow.Name] = Shadow;
		Techniques[ShadowSkin.Name] = ShadowSkin;
		if (VantaTwoLayerShader.Bytecode is { } code)
		{
			var ps = new ShaderCodePS { Name = "VantaTwoLayerDeferredPS", Bytecode = code };
			ps.InitVars(null, null, null, null, MeshVars);
			ps.InitTextures(AlbedoMap, NormalMap, null, NoiseMap, null, null, AlbedoMap2, NormalMap2);
			VantaTwoLayerDeferred = new ShaderTechnique("VantaTwoLayerDeferred");
			VantaTwoLayerDeferred.Init(new ShaderPass(VSDeferredEx, ps));
			Techniques[VantaTwoLayerDeferred.Name] = VantaTwoLayerDeferred;
			AllCode = [.. AllCode, ps];
		}
		if (VantaFourLayerShader.Bytecode is { } groundCode)
		{
			var ps = new ShaderCodePS { Name = "VantaFourLayerDeferredPS", Bytecode = groundCode };
			ps.InitVars(null, null, null, null, MeshVars);
			ps.InitTextures(AlbedoMap, GroundMaterial[0], GroundMaterial[1], NoiseMap, GroundMaterial[2], GroundMaterial[3],
				AlbedoMap2, NormalMap2, ParamsMap2, GroundNormals[0], GroundNormals[1], GroundNormals[2], GroundNormals[3],
				GroundMaterial[4], GroundMaterial[5], GroundMaterial[6], GroundMaterial[7], GroundMaterial[8]);
			VantaFourLayerDeferred = new ShaderTechnique("VantaFourLayerDeferred");
			VantaFourLayerDeferred.Init(new ShaderPass(VSDeferredEx, ps));
			Techniques[VantaFourLayerDeferred.Name] = VantaFourLayerDeferred;
			AllCode = [.. AllCode, ps];
		}
		if (VantaStandardDirtShader.Bytecode is { } dirtCode)
		{
			var ps = new ShaderCodePS { Name = "VantaStandardDirtDeferredPS", Bytecode = dirtCode };
			ps.InitVars(null, null, null, null, MeshVars);
			ps.InitTextures(AlbedoMap, NormalMap, null, null, null, null, AlbedoMap2, NormalMap2, ParamsMap2);
			VantaStandardDirtDeferred = new ShaderTechnique("VantaStandardDirtDeferred");
			VantaStandardDirtDeferred.Init(new ShaderPass(VSDeferredEx, ps));
			Techniques[VantaStandardDirtDeferred.Name] = VantaStandardDirtDeferred;
			AllCode = [.. AllCode, ps];
		}
		using (var stream = typeof(DefaultShader).Assembly.GetManifestResourceStream("VantaGroundDecalTint.cso"))
		{
			using var bytecode = new System.IO.MemoryStream();
			stream.CopyTo(bytecode);
			var ps = new ShaderCodePS { Name = "VantaGroundDecalTintPS", Bytecode = bytecode.ToArray() };
			ps.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars);
			ps.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, null, TintMap);
			VantaGroundDecalTintDeferred = new ShaderTechnique("VantaGroundDecalTintDeferred");
			VantaGroundDecalTintDeferred.Init(new ShaderPass(VSDeferred, ps));
			Techniques[VantaGroundDecalTintDeferred.Name] = VantaGroundDecalTintDeferred;
			AllCode = [.. AllCode, ps];
		}
		ShaderTechnique AddClip(string name, ShaderCodeVS vs, bool forward)
		{
			var ps = new ShaderCodePS { Name = name + "PS", Bytecode = ReadCutoutClipBytecode(name) };
			ps.InitVars(InstVars, BoneVars, null, SceneVars, MeshVars, forward ? ShadowmapVars : null);
			ps.InitTextures(AlbedoMap, NormalMap, ParamsMap, NoiseMap, forward ? Shadowmap : null, TintMap);
			var technique = new ShaderTechnique(name);
			technique.Init(new ShaderPass(vs, ps));
			Techniques[name] = technique;
			AllCode = [.. AllCode, ps];
			return technique;
		}
		VantaCutoutClipDeferred = AddClip("VantaCutoutClipDeferred", VSDeferred, false);
		VantaCutoutClipForward = AddClip("VantaCutoutClipForward", VSForward, true);
		MeshVarsDefault = CreateShaderInputs();
		MeshVarsDefault.SetUInt32(25750760u, 0u);
		MeshVarsDefault.SetFloat(3750856789u, 1f);
		MeshVarsDefault.SetFloat(1297270271u, 1f);
		MeshVarsDefault.SetFloat4(472392941u, Vector4.One);
		MeshVarsDefault.SetUInt32(614040573u, 0u);
		MeshVarsDefault.SetUInt32(3772097924u, 0u);
		MeshVarsDefault.SetUInt32(652801723u, 0u);
		MeshVarsDefault.SetUInt32(688242391u, 0u);
		MeshVarsDefault.SetFloat(2212361363u, 0f);
		MeshVarsDefault.SetFloat(2451008282u, 0f);
		MeshVarsDefault.SetFloat(3667329705u, 0f);
		MeshVarsDefault.SetFloat(1472343621u, 0f);
		MeshVarsDefault.SetFloat4(1547351785u, Vector4.One);
		MeshVarsDefault.SetFloat4(3112963981u, Vector4.One);
		MeshVarsDefault.SetUInt32(29364752u, 0u);
		MeshVarsDefault.SetUInt32(346772203u, 0u);
		MeshVarsDefault.SetUInt32(3563889113u, 0u);
	}

	public override void Load(Device d)
	{
		base.Load(d);
		Matrix3x4[] array = new Matrix3x4[72];
		for (int i = 0; i < 72; i++)
		{
			Matrix3x3 matrix3x = Matrix3x3.RotationZ((float)i / 36f * (float)Math.PI);
			array[i] = new Matrix3x4(new Vector4(matrix3x.Row1, 0f), new Vector4(matrix3x.Row2, 0f), new Vector4(matrix3x.Row3, 0f));
		}
		InstanceRotationMatrices = new GpuSBuffer<Matrix3x4>(d, array);
	}

	private static readonly bool DiagnosticDistantA8 =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_A8_DISTANT_MIP0") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");
	private static readonly bool DiagnosticA8Coverage =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_A8_MIP_COVERAGE") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");
	private static readonly bool DiagnosticA8Reconstruct =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_A8_MIP_RECONSTRUCT") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics");
	private RenderableTexture DiagnosticA8CoverageResource;
	private Texture DiagnosticA8CoverageSource;
	private SamplerState DiagnosticA8Sampler;
	private readonly System.Collections.Generic.HashSet<int> DiagnosticA8TraceCascades = new();

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		if ((!DiagnosticDistantA8 && !DiagnosticA8Coverage && !DiagnosticA8Reconstruct) || view.Type != SceneViewType.ShadowMap ||
			view.Shading != SceneViewShading.DepthOnly ||
			inst.Mesh?.Mesh?.Name != "prop_am_fence_wire_01a_g01_sh06")
			return base.Render(context, view, ref inst);
		// The 0x82 shadow-only proxy deliberately lacks the visible 0xED clip flag.
		var texture = inst.Mesh.Mesh.Textures?[0];
		var mode = inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("DecalMode"));
		bool eligible = view.Params.Cascade >= 1 && !inst.Mesh.IsSkin && inst.GetInstanceBuffer() == null
			&& inst.Mesh.Mesh.ShaderState.PackedVal == ShaderState.Cutout.PackedVal
			&& mode == 1u && texture?.Name == "0xC7645DF8D09CC7C9";
		bool trace = DiagnosticA8TraceCascades.Add(view.Params.Cascade);
		if (trace && Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE") is {Length: >0} path)
			System.IO.File.AppendAllText(path, $"A8_PROXY cascade={view.Params.Cascade} eligible={eligible} clip={inst.Mesh.Mesh.PreviewSingleSampleCutoutClip} decal={mode} texture={texture?.Name} state={inst.Mesh.Mesh.ShaderState.PackedVal}"+Environment.NewLine);
		if (!eligible) return base.Render(context, view, ref inst);
		if (DiagnosticA8Coverage || DiagnosticA8Reconstruct)
		{
			// Conflicting experiment flags never silently select a new behavior.
			if (DiagnosticDistantA8 || (DiagnosticA8Coverage && DiagnosticA8Reconstruct)) return base.Render(context, view, ref inst);
			if (texture != DiagnosticA8CoverageSource)
			{
				DiagnosticA8CoverageResource?.Unload();
				DiagnosticA8CoverageResource = null;
				DiagnosticA8CoverageSource = texture;
				Texture corrected;
				string report;
				bool created = DiagnosticA8Reconstruct
					? ShadowA8MipReconstruction.TryCreate(texture, out corrected, out report)
					: ShadowA8MipCoverage.TryCreate(texture, out corrected, out report);
				if (created)
				{
					var resource = new RenderableTexture();
					resource.Init(corrected); resource.Load(Device);
					if (resource.ShaderResourceView != null) DiagnosticA8CoverageResource = resource;
					else resource.Unload();
					if (Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE") is {Length: >0} coveragePath)
						System.IO.File.AppendAllText(coveragePath, $"A8_COVERAGE_CREATE reconstruct={DiagnosticA8Reconstruct} uploaded={DiagnosticA8CoverageResource != null} {report}" + Environment.NewLine);
				}
			}
			if (DiagnosticA8CoverageResource?.ShaderResourceView == null || AlbedoMap.ShaderResourceView == null)
				return base.Render(context, view, ref inst);
			var originalResource = AlbedoMap.ShaderResourceView;
			AlbedoMap.ShaderResourceView = DiagnosticA8CoverageResource.ShaderResourceView;
			try
			{
				bool result = base.Render(context, view, ref inst);
				if (trace && Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE") is {Length: >0} boundPath)
				{
					using var actual = context.PixelShader.GetShaderResources(0, 1)[0];
					using var sampler = context.PixelShader.GetSamplers(0, 1)[0];
					System.IO.File.AppendAllText(boundPath, $"A8_COVERAGE_BOUND cascade={view.Params.Cascade} same={actual?.NativePointer == DiagnosticA8CoverageResource.ShaderResourceView.NativePointer} filter={sampler?.Description.Filter} maxlod={sampler?.Description.MaximumLod}" + Environment.NewLine);
				}
				return result;
			}
			finally { AlbedoMap.ShaderResourceView = originalResource; }
		}
		DiagnosticA8Sampler ??= new SamplerState(Device, new SamplerStateDescription {
			Filter = Filter.MinMagMipPoint, AddressU = TextureAddressMode.Wrap,
			AddressV = TextureAddressMode.Wrap, AddressW = TextureAddressMode.Wrap,
			MaximumLod = 0, MaximumAnisotropy = 1, ComparisonFunction = Comparison.Never });
		var old = AlbedoMap.SamplerState;
		AlbedoMap.SamplerState = DiagnosticA8Sampler;
		try
		{
			bool result = base.Render(context, view, ref inst);
			if (trace && Environment.GetEnvironmentVariable("VANTA_MATERIAL_RC_TRACE") is {Length: >0} path2)
			{
				using var actual = context.PixelShader.GetSamplers(0, 1)[0];
				System.IO.File.AppendAllText(path2, $"A8_PROXY_BOUND cascade={view.Params.Cascade} same={actual?.NativePointer == DiagnosticA8Sampler.NativePointer} filter={actual?.Description.Filter} maxlod={actual?.Description.MaximumLod}"+Environment.NewLine);
			}
			return result;
		}
		finally { AlbedoMap.SamplerState = old; }
	}

	public override void Unload()
	{
		DiagnosticA8CoverageResource?.Unload();
		DiagnosticA8CoverageResource = null;
		DiagnosticA8CoverageSource = null;
		DiagnosticA8Sampler?.Dispose();
		DiagnosticA8Sampler = null;
		base.Unload();
		if (InstanceRotationMatrices != null)
		{
			InstanceRotationMatrices.Dispose();
			InstanceRotationMatrices = null;
		}
	}

	public override Shader Create()
	{
		return new DefaultShader();
	}

	public static byte[] ReadCutoutClipBytecode(string name)
	{
		if (name is not ("VantaCutoutClipDeferred" or "VantaCutoutClipForward"))
			throw new ArgumentException(nameof(name));
		using var stream = typeof(DefaultShader).Assembly.GetManifestResourceStream(name + ".cso");
		using var bytes = new System.IO.MemoryStream();
		stream.CopyTo(bytes);
		return bytes.ToArray();
	}

	// Keep shader selection and depth-state selection on the same eligibility rule.
	public static bool UsesSingleSampleCutoutClip(RenderableSceneView view, ref RenderableMeshInst inst, int samples)
	{
		if (samples > 1 || inst.Mesh?.Mesh?.PreviewSingleSampleCutoutClip != true
			|| inst.Mesh.IsSkin || inst.Mesh.TextureCount > 5
			|| view.Shading is not (SceneViewShading.Deferred or SceneViewShading.Forward or SceneViewShading.LDR))
			return false;
		var marker = inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1"));
		return marker != VantaTwoLayerShader.Marker && marker != VantaFourLayerShader.Marker
			&& marker != VantaStandardDirtShader.Marker && inst.GetInstanceBuffer() == null;
	}

	public override ShaderTechnique GetTechnique(RenderableSceneView view, ref RenderableMeshInst inst, out int pass)
	{
		pass = 0;
		bool isSkin = inst.Mesh.IsSkin;
		bool layered = inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1")) == VantaTwoLayerShader.Marker;
		bool ground = inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1")) == VantaFourLayerShader.Marker;
		bool dirt = inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1")) == VantaStandardDirtShader.Marker;
		bool flag = inst.Mesh.TextureCount > 5 && !layered && !ground && !dirt;
		int samples = view.DeferredScene?.MSAASampleCount ?? view.HDRScene?.SampleCount
			?? (view.Type == SceneViewType.Screen ? Renderer.MultiSampleCount.GetInt() : view.SampleCount);
		bool clip = UsesSingleSampleCutoutClip(view, ref inst, samples);
		if (clip && view.Shading == SceneViewShading.Deferred) return VantaCutoutClipDeferred;
		if (clip && (view.Shading == SceneViewShading.Forward || view.Shading == SceneViewShading.LDR)) return VantaCutoutClipForward;
		switch (view.Shading)
		{
		case SceneViewShading.LDR:
		case SceneViewShading.Forward:
			if (!flag)
			{
				if (!isSkin)
				{
					return Forward;
				}
				return ForwardSkin;
			}
			if (!isSkin)
			{
				return ForwardEx;
			}
			return ForwardExSkin;
		case SceneViewShading.Deferred:
			if (!flag && !isSkin && inst.GetInstanceBuffer() == null
				&& inst.Mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1")) == GroundDecalTintMarker)
				return VantaGroundDecalTintDeferred;
			if (dirt && !isSkin && VantaStandardDirtDeferred != null && inst.GetInstanceBuffer() == null)
				return VantaStandardDirtDeferred;
			if (ground && !isSkin && VantaFourLayerDeferred != null && inst.GetInstanceBuffer() == null)
				return VantaFourLayerDeferred;
			if (layered && !isSkin && VantaTwoLayerDeferred != null && inst.GetInstanceBuffer() == null)
				return VantaTwoLayerDeferred;
			if (!flag)
			{
				if (!isSkin)
				{
					return Deferred;
				}
				return DeferredSkin;
			}
			if (!isSkin)
			{
				return DeferredEx;
			}
			return DeferredExSkin;
		case SceneViewShading.DepthOnly:
			if (!isSkin)
			{
				return Shadow;
			}
			return ShadowSkin;
		default:
			return null;
		}
	}

	public override bool UpdateSceneVars(RenderableSceneView view)
	{
		Scene scene = view.Item.Scene;
		Weather weather = scene.Weather;
		if (weather != null)
		{
			SceneVars.WindTime.Set(weather.WindTime);
			SceneVars.WindAnimX.Set(weather.WindAnimX);
			SceneVars.WindAnimY.Set(weather.WindAnimY);
			SceneVars.WindAngle.Set(weather.WindAngle);
			SceneVars.WindStrength.Set(weather.WindStrength);
			SceneVars.WindEnabled.Set(weather.WindEnabled ? 1u : 0u);
		}
		if (view.Shading == SceneViewShading.LDR || view.Shading == SceneViewShading.Forward)
		{
			Light defaultDirectionalLight = scene.DefaultDirectionalLight;
			Light defaultAmbientLight = scene.DefaultAmbientLight;
			Vector4 f = defaultAmbientLight.Params.AmbientBasisX;
			Shadowmap defaultCSMShadowmap = view.DefaultCSMShadowmap;
			SceneVars.LightDir.Set(ref defaultDirectionalLight.Params.Direction);
			SceneVars.LightDirColour.Set(ref defaultDirectionalLight.Params.Colour1);
			SceneVars.LightDirAmbient.Set(ref defaultDirectionalLight.Params.Colour2);
			SceneVars.LightAmbColour1.Set(ref defaultAmbientLight.Params.Colour1);
			SceneVars.LightAmbColour2.Set(ref defaultAmbientLight.Params.Colour2);
			SceneVars.LightAmbColour3.Set(ref defaultAmbientLight.Params.Colour3);
			SceneVars.LightAmbColour4.Set(ref defaultAmbientLight.Params.Colour4);
			SceneVars.LightAmbBasisX.Set(ref f);
			SceneVars.LightAmbBasisY.Set(ref defaultAmbientLight.Params.TangentY);
			SceneVars.LightAmbBasisZ.Set(ref defaultAmbientLight.Params.Direction);
			SceneVars.EnableShadows.Set((defaultCSMShadowmap != null) ? 1u : 0u);
			if (defaultCSMShadowmap != null)
			{
				Shadowmap.ShaderResourceView = defaultCSMShadowmap.DepthTextureSRV;
				Shadowmap.SamplerState = defaultCSMShadowmap.DepthTextureSS;
				defaultCSMShadowmap.UpdateRenderVars(ShadowmapVars);
			}
		}
		SceneVars.RenderMode.Set(0u);
		SceneVars.RenderModeIndex.Set(0u);
		SceneVars.RenderTexCoord.Set(0u);
		return true;
	}

	public override bool UpdateMeshVars(RenderableMesh mesh)
	{
		uint num = 0u;
		// Slots omitted by a shorter texture array must not inherit another mesh's resources.
		AlbedoMap.Update(null, null);
		NormalMap.Update(null, null);
		ParamsMap.Update(null, null);
		NoiseMap.Update(null, null);
		TintMap.Update(null, null);
		AlbedoMap2.Update(null, null);
		NormalMap2.Update(null, null);
		ParamsMap2.Update(null, null);
		if (mesh.TextureCount > 0)
		{
			switch (AlbedoMap.Update(mesh.GetTexture(0)))
			{
			case ShaderTextureStatus.Loaded:
				num++;
				break;
			case ShaderTextureStatus.NotLoaded:
				return false;
			}
			switch (NormalMap.Update(mesh.GetTexture(1)))
			{
			case ShaderTextureStatus.Loaded:
				num += 2;
				break;
			case ShaderTextureStatus.NotLoaded:
				return false;
			}
			switch (ParamsMap.Update(mesh.GetTexture(2)))
			{
			case ShaderTextureStatus.Loaded:
				num += 4;
				break;
			case ShaderTextureStatus.NotLoaded:
				return false;
			}
			if (mesh.TextureCount > 3)
			{
				switch (NoiseMap.Update(mesh.GetTexture(3)))
				{
				case ShaderTextureStatus.Loaded:
					num += 8;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
				switch (TintMap.Update(mesh.GetTexture(4)))
				{
				case ShaderTextureStatus.Loaded:
					num += 16;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
			if (mesh.TextureCount > 5)
			{
				switch (AlbedoMap2.Update(mesh.GetTexture(5)))
				{
				case ShaderTextureStatus.Loaded:
					num += 32;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
				switch (NormalMap2.Update(mesh.GetTexture(6)))
				{
				case ShaderTextureStatus.Loaded:
					num += 64;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
				switch (ParamsMap2.Update(mesh.GetTexture(7)))
				{
				case ShaderTextureStatus.Loaded:
					num += 128;
					break;
				case ShaderTextureStatus.NotLoaded:
					return false;
				}
			}
		}
		if (mesh.ShaderInputs?.GetUInt32(Vanta.Core.Utilities.JenkHash.GenHash("MeshPadding1")) == VantaFourLayerShader.Marker)
		{
			for (int i = 0; i < GroundNormals.Length; i++)
			{
				GroundNormals[i].Update(null, null);
				if (mesh.TextureCount <= 8 + i) continue;
				var status = GroundNormals[i].Update(mesh.GetTexture(8+i));
				// Optional normals: use geometric normal while a map streams in.
				if (status == ShaderTextureStatus.Loaded) num |= 256u << i;
			}
			for (int i = 0; i < GroundMaterial.Length; i++)
			{
				GroundMaterial[i].Update(null, null);
				if (mesh.TextureCount <= 12 + i) continue;
				if (GroundMaterial[i].Update(mesh.GetTexture(12+i)) == ShaderTextureStatus.Loaded) num |= 4096u << i;
			}
		}
		if (mesh.ShaderInputs != null)
		{
			System.Buffer.BlockCopy(mesh.ShaderInputs.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
		}
		else
		{
			System.Buffer.BlockCopy(MeshVarsDefault.Data, 0, MeshVars.Data, 0, MeshVars.Data.Length);
		}
		if (mesh.MeshTransformMode != 0)
		{
			MeshVars.MeshTransformMode.Set(mesh.MeshTransformMode);
			MeshVars.MeshTransform.Set(ref mesh.MeshTransform);
		}
		MeshVars.TextureStatus.Set(num);
		MeshVars.RescaleNormals.Set(mesh.RescaleNormals ? 1u : 0u);
		return true;
	}

	public override bool UpdateInstVars(ref RenderableMeshInst inst)
	{
		RenderableSkeleton skeleton = inst.GetSkeleton();
		BoneVars.Buffer = skeleton?.Buffer;
		ClothVars.Buffer = skeleton?.ClothBuffer;
		RenderableBatch instanceBuffer = inst.GetInstanceBuffer();
		if (instanceBuffer != null)
		{
			int structLayout = instanceBuffer.StructLayout;
			bool flag = structLayout == 1 || structLayout == 101;
			bool flag2 = structLayout == 2;
			Instances1.Update((!flag) ? null : instanceBuffer.Buffer?.SRV);
			Instances2.Update((!flag2) ? null : instanceBuffer.Buffer?.SRV);
			InstanceRotations.Update(InstanceRotationMatrices?.SRV);
			InstVars.UseInstanceBuffer.Set((uint)structLayout);
			if (flag2)
			{
				EntityBatch batch = instanceBuffer.Batch;
				InstVars.InstanceBatchMin.Set(ref batch.InstanceBatchMin);
				InstVars.InstanceBatchSize.Set(ref batch.InstanceBatchSize);
				InstVars.InstanceScaleParams.Set(ref batch.InstanceScaleParams);
			}
		}
		else
		{
			Instances1.ShaderResourceView = null;
			Instances2.ShaderResourceView = null;
			InstanceRotations.ShaderResourceView = null;
			InstVars.UseInstanceBuffer.Set(0);
		}
		Matrix3x4 m = Matrix3x4.Identity;
		Matrix3x4[] array = inst.Inst.Entity?.AnimateUVW;
		int animateUVWIndex = inst.Mesh.AnimateUVWIndex;
		if (array != null && animateUVWIndex >= 0 && animateUVWIndex < array.Length)
		{
			m = array[animateUVWIndex];
		}
		InstVars.InstColourTint.Set(inst.Inst.EntityRef.ColourTintValue);
		InstVars.UseSkeleton.Set((BoneVars.Buffer != null) ? 1u : 0u);
		InstVars.UseBone.Set((uint)inst.Mesh.BoneIndex);
		InstVars.UVWTransform.Set(ref m);
		InstVars.WorldViewProj.Set(ref inst.Inst.WorldViewProjMatrix);
		InstVars.WorldView.Set(ref inst.Inst.WorldViewMatrix);
		InstVars.World.Set(ref inst.Inst.WorldMatrix);
		InstVars.RelInv.Set(ref inst.Inst.RelInvMatrix);
		return true;
	}

	public override DataBag2 CreateShaderInputs()
	{
		return MeshVars.GetDataBag();
	}
}
