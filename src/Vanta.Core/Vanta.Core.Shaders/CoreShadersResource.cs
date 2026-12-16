using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Shaders;

[GeneratedCode("System.Resources.Tools.StronglyTypedResourceBuilder", "18.0.0.0")]
[DebuggerNonUserCode]
[CompilerGenerated]
internal class CoreShadersResource
{
	private static ResourceManager resourceMan;

	private static CultureInfo resourceCulture;

	[EditorBrowsable(EditorBrowsableState.Advanced)]
	internal static ResourceManager ResourceManager
	{
		get
		{
			if (resourceMan == null)
			{
				resourceMan = new ResourceManager("Vanta.Core.Shaders.CoreShadersResource", typeof(CoreShadersResource).Assembly);
			}
			return resourceMan;
		}
	}

	[EditorBrowsable(EditorBrowsableState.Advanced)]
	internal static CultureInfo Culture
	{
		get
		{
			return resourceCulture;
		}
		set
		{
			resourceCulture = value;
		}
	}

	internal static byte[] AtmospherePS => (byte[])ResourceManager.GetObject("AtmospherePS", resourceCulture);

	internal static byte[] AtmosphereVS => (byte[])ResourceManager.GetObject("AtmosphereVS", resourceCulture);

	internal static byte[] BackgroundPS => (byte[])ResourceManager.GetObject("BackgroundPS", resourceCulture);

	internal static byte[] BackgroundVS => (byte[])ResourceManager.GetObject("BackgroundVS", resourceCulture);

	internal static byte[] BillboardPSD => (byte[])ResourceManager.GetObject("BillboardPSD", resourceCulture);

	internal static byte[] BillboardPSF => (byte[])ResourceManager.GetObject("BillboardPSF", resourceCulture);

	internal static byte[] BillboardPSS => (byte[])ResourceManager.GetObject("BillboardPSS", resourceCulture);

	internal static byte[] BillboardVSD => (byte[])ResourceManager.GetObject("BillboardVSD", resourceCulture);

	internal static byte[] BillboardVSF => (byte[])ResourceManager.GetObject("BillboardVSF", resourceCulture);

	internal static byte[] BillboardVSS => (byte[])ResourceManager.GetObject("BillboardVSS", resourceCulture);

	internal static byte[] BlendPSD => (byte[])ResourceManager.GetObject("BlendPSD", resourceCulture);

	internal static byte[] BlendPSF => (byte[])ResourceManager.GetObject("BlendPSF", resourceCulture);

	internal static byte[] BlendPSS => (byte[])ResourceManager.GetObject("BlendPSS", resourceCulture);

	internal static byte[] BlendVSD => (byte[])ResourceManager.GetObject("BlendVSD", resourceCulture);

	internal static byte[] BlendVSF => (byte[])ResourceManager.GetObject("BlendVSF", resourceCulture);

	internal static byte[] BlendVSS => (byte[])ResourceManager.GetObject("BlendVSS", resourceCulture);

	internal static byte[] CloudPS => (byte[])ResourceManager.GetObject("CloudPS", resourceCulture);

	internal static byte[] CloudVS => (byte[])ResourceManager.GetObject("CloudVS", resourceCulture);

	internal static byte[] CloudWBPS => (byte[])ResourceManager.GetObject("CloudWBPS", resourceCulture);

	internal static byte[] CloudWBVS => (byte[])ResourceManager.GetObject("CloudWBVS", resourceCulture);

	internal static byte[] CopyDebugPS => (byte[])ResourceManager.GetObject("CopyDebugPS", resourceCulture);

	internal static byte[] CopyDebugPSMS => (byte[])ResourceManager.GetObject("CopyDebugPSMS", resourceCulture);

	internal static byte[] CopyDirectPS => (byte[])ResourceManager.GetObject("CopyDirectPS", resourceCulture);

	internal static byte[] CopyDirectPSMS => (byte[])ResourceManager.GetObject("CopyDirectPSMS", resourceCulture);

	internal static byte[] DefaultPSD => (byte[])ResourceManager.GetObject("DefaultPSD", resourceCulture);

	internal static byte[] DefaultPSDEx => (byte[])ResourceManager.GetObject("DefaultPSDEx", resourceCulture);

	internal static byte[] DefaultPSF => (byte[])ResourceManager.GetObject("DefaultPSF", resourceCulture);

	internal static byte[] DefaultPSFEx => (byte[])ResourceManager.GetObject("DefaultPSFEx", resourceCulture);

	internal static byte[] DefaultPSS => (byte[])ResourceManager.GetObject("DefaultPSS", resourceCulture);

	internal static byte[] DefaultVSD => (byte[])ResourceManager.GetObject("DefaultVSD", resourceCulture);

	internal static byte[] DefaultVSDEx => (byte[])ResourceManager.GetObject("DefaultVSDEx", resourceCulture);

	internal static byte[] DefaultVSDExSkin => (byte[])ResourceManager.GetObject("DefaultVSDExSkin", resourceCulture);

	internal static byte[] DefaultVSDSkin => (byte[])ResourceManager.GetObject("DefaultVSDSkin", resourceCulture);

	internal static byte[] DefaultVSF => (byte[])ResourceManager.GetObject("DefaultVSF", resourceCulture);

	internal static byte[] DefaultVSFEx => (byte[])ResourceManager.GetObject("DefaultVSFEx", resourceCulture);

	internal static byte[] DefaultVSFExSkin => (byte[])ResourceManager.GetObject("DefaultVSFExSkin", resourceCulture);

	internal static byte[] DefaultVSFSkin => (byte[])ResourceManager.GetObject("DefaultVSFSkin", resourceCulture);

	internal static byte[] DefaultVSS => (byte[])ResourceManager.GetObject("DefaultVSS", resourceCulture);

	internal static byte[] DefaultVSSSkin => (byte[])ResourceManager.GetObject("DefaultVSSSkin", resourceCulture);

	internal static byte[] DeferredHiZLinPS => (byte[])ResourceManager.GetObject("DeferredHiZLinPS", resourceCulture);

	internal static byte[] DeferredHiZMipPS => (byte[])ResourceManager.GetObject("DeferredHiZMipPS", resourceCulture);

	internal static byte[] DeferredSSAAPS => (byte[])ResourceManager.GetObject("DeferredSSAAPS", resourceCulture);

	internal static byte[] DeferredSSAAVS => (byte[])ResourceManager.GetObject("DeferredSSAAVS", resourceCulture);

	internal static byte[] DeferredSSAOPSBlur => (byte[])ResourceManager.GetObject("DeferredSSAOPSBlur", resourceCulture);

	internal static byte[] DeferredSSAOPSMain => (byte[])ResourceManager.GetObject("DeferredSSAOPSMain", resourceCulture);

	internal static byte[] DeferredSSAOPSMainMS => (byte[])ResourceManager.GetObject("DeferredSSAOPSMainMS", resourceCulture);

	internal static byte[] DeferredSSAOVS => (byte[])ResourceManager.GetObject("DeferredSSAOVS", resourceCulture);

	internal static byte[] DeferredSSRBlurHPS => (byte[])ResourceManager.GetObject("DeferredSSRBlurHPS", resourceCulture);

	internal static byte[] DeferredSSRBlurVPS => (byte[])ResourceManager.GetObject("DeferredSSRBlurVPS", resourceCulture);

	internal static byte[] DeferredSSRFinalPS => (byte[])ResourceManager.GetObject("DeferredSSRFinalPS", resourceCulture);

	internal static byte[] DeferredSSRMainPS => (byte[])ResourceManager.GetObject("DeferredSSRMainPS", resourceCulture);

	internal static byte[] DeferredSSRMainVS => (byte[])ResourceManager.GetObject("DeferredSSRMainVS", resourceCulture);

	internal static byte[] EmptyVS => (byte[])ResourceManager.GetObject("EmptyVS", resourceCulture);

	internal static byte[] EnvMapBRDFPS => (byte[])ResourceManager.GetObject("EnvMapBRDFPS", resourceCulture);

	internal static byte[] EnvMapBRDFVS => (byte[])ResourceManager.GetObject("EnvMapBRDFVS", resourceCulture);

	internal static byte[] EnvMapIrradiancePS => (byte[])ResourceManager.GetObject("EnvMapIrradiancePS", resourceCulture);

	internal static byte[] EnvMapIrradianceVS => (byte[])ResourceManager.GetObject("EnvMapIrradianceVS", resourceCulture);

	internal static byte[] EnvMapSplitSumPS => (byte[])ResourceManager.GetObject("EnvMapSplitSumPS", resourceCulture);

	internal static byte[] EnvMapSplitSumVS => (byte[])ResourceManager.GetObject("EnvMapSplitSumVS", resourceCulture);

	internal static byte[] FurPSD => (byte[])ResourceManager.GetObject("FurPSD", resourceCulture);

	internal static byte[] FurPSF => (byte[])ResourceManager.GetObject("FurPSF", resourceCulture);

	internal static byte[] FurPSS => (byte[])ResourceManager.GetObject("FurPSS", resourceCulture);

	internal static byte[] FurVSD => (byte[])ResourceManager.GetObject("FurVSD", resourceCulture);

	internal static byte[] FurVSF => (byte[])ResourceManager.GetObject("FurVSF", resourceCulture);

	internal static byte[] FurVSS => (byte[])ResourceManager.GetObject("FurVSS", resourceCulture);

	internal static byte[] HDRBloomHCS => (byte[])ResourceManager.GetObject("HDRBloomHCS", resourceCulture);

	internal static byte[] HDRBloomVCS => (byte[])ResourceManager.GetObject("HDRBloomVCS", resourceCulture);

	internal static byte[] HDRCopyPS => (byte[])ResourceManager.GetObject("HDRCopyPS", resourceCulture);

	internal static byte[] HDRCopyVS => (byte[])ResourceManager.GetObject("HDRCopyVS", resourceCulture);

	internal static byte[] HDRFinalPS => (byte[])ResourceManager.GetObject("HDRFinalPS", resourceCulture);

	internal static byte[] HDRFinalVS => (byte[])ResourceManager.GetObject("HDRFinalVS", resourceCulture);

	internal static byte[] HDRLumBlendCS => (byte[])ResourceManager.GetObject("HDRLumBlendCS", resourceCulture);

	internal static byte[] HDRLumReduce0DCS => (byte[])ResourceManager.GetObject("HDRLumReduce0DCS", resourceCulture);

	internal static byte[] HDRLumReduce1DCS => (byte[])ResourceManager.GetObject("HDRLumReduce1DCS", resourceCulture);

	internal static byte[] LightAmbientPS => (byte[])ResourceManager.GetObject("LightAmbientPS", resourceCulture);

	internal static byte[] LightAmbientPSMS => (byte[])ResourceManager.GetObject("LightAmbientPSMS", resourceCulture);

	internal static byte[] LightAmbientVS => (byte[])ResourceManager.GetObject("LightAmbientVS", resourceCulture);

	internal static byte[] LightCapsulePS => (byte[])ResourceManager.GetObject("LightCapsulePS", resourceCulture);

	internal static byte[] LightCapsulePSMS => (byte[])ResourceManager.GetObject("LightCapsulePSMS", resourceCulture);

	internal static byte[] LightCapsuleVS => (byte[])ResourceManager.GetObject("LightCapsuleVS", resourceCulture);

	internal static byte[] LightDirectionalPS => (byte[])ResourceManager.GetObject("LightDirectionalPS", resourceCulture);

	internal static byte[] LightDirectionalPSMS => (byte[])ResourceManager.GetObject("LightDirectionalPSMS", resourceCulture);

	internal static byte[] LightDirectionalVS => (byte[])ResourceManager.GetObject("LightDirectionalVS", resourceCulture);

	internal static byte[] LightPointPS => (byte[])ResourceManager.GetObject("LightPointPS", resourceCulture);

	internal static byte[] LightPointPSMS => (byte[])ResourceManager.GetObject("LightPointPSMS", resourceCulture);

	internal static byte[] LightPointVS => (byte[])ResourceManager.GetObject("LightPointVS", resourceCulture);

	internal static byte[] LightSpotPS => (byte[])ResourceManager.GetObject("LightSpotPS", resourceCulture);

	internal static byte[] LightSpotPSMS => (byte[])ResourceManager.GetObject("LightSpotPSMS", resourceCulture);

	internal static byte[] LightSpotVS => (byte[])ResourceManager.GetObject("LightSpotVS", resourceCulture);

	internal static byte[] OutlineBlurPS => (byte[])ResourceManager.GetObject("OutlineBlurPS", resourceCulture);

	internal static byte[] OutlineBlurVS => (byte[])ResourceManager.GetObject("OutlineBlurVS", resourceCulture);

	internal static byte[] OutlineMaskPS => (byte[])ResourceManager.GetObject("OutlineMaskPS", resourceCulture);

	internal static byte[] OutlineMaskVS => (byte[])ResourceManager.GetObject("OutlineMaskVS", resourceCulture);

	internal static byte[] OverlayGS => (byte[])ResourceManager.GetObject("OverlayGS", resourceCulture);

	internal static byte[] OverlayPS => (byte[])ResourceManager.GetObject("OverlayPS", resourceCulture);

	internal static byte[] OverlayVS => (byte[])ResourceManager.GetObject("OverlayVS", resourceCulture);

	internal static byte[] PostBlendPS => (byte[])ResourceManager.GetObject("PostBlendPS", resourceCulture);

	internal static byte[] PostBlendPSMS => (byte[])ResourceManager.GetObject("PostBlendPSMS", resourceCulture);

	internal static byte[] RefractPS => (byte[])ResourceManager.GetObject("RefractPS", resourceCulture);

	internal static byte[] RefractPSS => (byte[])ResourceManager.GetObject("RefractPSS", resourceCulture);

	internal static byte[] RefractRippleGenPS => (byte[])ResourceManager.GetObject("RefractRippleGenPS", resourceCulture);

	internal static byte[] RefractRippleGenVS => (byte[])ResourceManager.GetObject("RefractRippleGenVS", resourceCulture);

	internal static byte[] RefractRippleNormPS => (byte[])ResourceManager.GetObject("RefractRippleNormPS", resourceCulture);

	internal static byte[] RefractVS => (byte[])ResourceManager.GetObject("RefractVS", resourceCulture);

	internal static byte[] RefractVSS => (byte[])ResourceManager.GetObject("RefractVSS", resourceCulture);

	internal static byte[] Text3DPSD => (byte[])ResourceManager.GetObject("Text3DPSD", resourceCulture);

	internal static byte[] Text3DPSF => (byte[])ResourceManager.GetObject("Text3DPSF", resourceCulture);

	internal static byte[] Text3DPSS => (byte[])ResourceManager.GetObject("Text3DPSS", resourceCulture);

	internal static byte[] Text3DVSD => (byte[])ResourceManager.GetObject("Text3DVSD", resourceCulture);

	internal static byte[] Text3DVSF => (byte[])ResourceManager.GetObject("Text3DVSF", resourceCulture);

	internal static byte[] Text3DVSS => (byte[])ResourceManager.GetObject("Text3DVSS", resourceCulture);

	internal static byte[] UIMainPS => (byte[])ResourceManager.GetObject("UIMainPS", resourceCulture);

	internal static byte[] UIMainVS => (byte[])ResourceManager.GetObject("UIMainVS", resourceCulture);

	internal static byte[] UITextGS => (byte[])ResourceManager.GetObject("UITextGS", resourceCulture);

	internal static byte[] UITextPS => (byte[])ResourceManager.GetObject("UITextPS", resourceCulture);

	internal static byte[] UITextVS => (byte[])ResourceManager.GetObject("UITextVS", resourceCulture);

	internal static byte[] UpscalePS => (byte[])ResourceManager.GetObject("UpscalePS", resourceCulture);

	internal static byte[] UpscaleVS => (byte[])ResourceManager.GetObject("UpscaleVS", resourceCulture);

	internal static byte[] VoxelPSD => (byte[])ResourceManager.GetObject("VoxelPSD", resourceCulture);

	internal static byte[] VoxelPSF => (byte[])ResourceManager.GetObject("VoxelPSF", resourceCulture);

	internal static byte[] VoxelPSS => (byte[])ResourceManager.GetObject("VoxelPSS", resourceCulture);

	internal static byte[] VoxelVSD => (byte[])ResourceManager.GetObject("VoxelVSD", resourceCulture);

	internal static byte[] VoxelVSF => (byte[])ResourceManager.GetObject("VoxelVSF", resourceCulture);

	internal static byte[] VoxelVSS => (byte[])ResourceManager.GetObject("VoxelVSS", resourceCulture);

	internal CoreShadersResource()
	{
	}
}
