using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Experimental pass-role interpretation of a paired native model header:
/// 0xED detailed representation, 0x82 simplified representation. In the
/// measured fragment sample all 11 such pairs contain an authored A8 cutout.
/// The masks, group bounds and isolated viewport draws support the hypothesis;
/// this is not a general RAGE render-mask specification. Preserve both groups.
/// </summary>
public static class CutoutModelPassPreview
{
    // A low LOD may omit the auxiliary model altogether (wire fence LOD3).
    // Apply the same opt-in depth rule only to the already verified shader slots
    // of a complete native ED-only LOD in a drawable with validated paired LODs.
    public static void MarkDetailedSingleGroupLods(Gta6DecodedDrawable drawable, List<PieceLod> lods)
    {
        var slots=lods.SelectMany(l=>l.Models).SelectMany(m=>m.Meshes)
            .Where(m=>m.PreviewSingleSampleCutoutDepth)
            .Select(m=>drawable.Geometries[m.Index].ShaderIndex).ToHashSet();
        if(slots.Count==0)return;
        foreach(var lod in lods.Where(l=>l.Models.Length==1))
        {
            var meshes=lod.Models[0].Meshes;
            if(meshes.Length==0)continue;
            int nativeLod=drawable.Geometries[meshes[0].Index].LodIndex;
            var native=drawable.Geometries.Where(g=>g.LodIndex==nativeLod).ToArray();
            if(native.Length!=meshes.Length || native.Any(g=>g.NativeModelMask!=0xED ||
                g.NativeModelIndex<0 || g.NativeModelGeometryCount!=native.Length) ||
                native.Select(g=>g.NativeModelIndex).Distinct().Count()!=1)continue;
            foreach(var mesh in meshes)
                if(mesh.ShaderState.PackedVal==ShaderState.Cutout.PackedVal &&
                    slots.Contains(drawable.Geometries[mesh.Index].ShaderIndex))
                    mesh.PreviewSingleSampleCutoutDepth=true;
        }
    }

    public static Model[] TrySplit(Gta6DecodedDrawable drawable, int lod, List<Mesh> meshes,
        IReadOnlyDictionary<ulong,Rpf9FileEntry> index, string modelName, bool singleSampleDepth = false)
    {
        if (drawable?.LayoutKind != "fragment" || drawable.Name?.StartsWith("prop_am_",StringComparison.Ordinal)!=true ||
            index == null || meshes == null || meshes.Count == 0) return null;
        var groups = drawable.Geometries.Select((g,i)=>(Geometry:g,Index:i))
            .Where(x=>x.Geometry.LodIndex==lod).GroupBy(x=>x.Geometry.NativeModelIndex).ToArray();
        if (groups.Length!=2 || groups.Any(g=>g.Key<0 || g.Any(x=>x.Geometry.NativeModelGeometryCount!=g.Count()))) return null;
        var detailed=groups.FirstOrDefault(g=>g.All(x=>x.Geometry.NativeModelMask==0xED));
        var simplified=groups.FirstOrDefault(g=>g.All(x=>x.Geometry.NativeModelMask==0x82));
        if(detailed==null || simplified==null) return null;
        // Both source models must be completely represented in this Piece.
        var meshByIndex=meshes.ToDictionary(m=>m.Index);
        if (meshByIndex.Count!=groups.Sum(g=>g.Count()) || groups.SelectMany(g=>g).Any(x=>!meshByIndex.ContainsKey(x.Index))) return null;
        if (!detailed.Any(x=>meshByIndex[x.Index].ShaderState.PackedVal==ShaderState.Cutout.PackedVal)
            || !detailed.Any(x=>x.Geometry.RenderBucket==1)
            || !simplified.Any(x=>x.Geometry.RenderBucket==1)) return null;
        bool HasRecoveredMask(Gta6DecodedGeometry g, Mesh m)
        {
            if (m.ShaderState.PackedVal!=ShaderState.Cutout.PackedVal ||
                !drawable.ShaderRecords.TryGetValue(g.ShaderIndex,out var rec) ||
                !drawable.ShaderSamplers.TryGetValue(g.ShaderIndex,out var samplers)) return false;
            int slot=Array.IndexOf(rec.ParamHashes,AlphaCutoutPreview.PrimaryParameter);
            if(slot<0 || !samplers.TryGetValue(slot,out var hash) || !index.TryGetValue(hash,out var entry)) return false;
            return AlphaCutoutPreview.IsEligible(drawable.Name,rec.EffectHash,true,rec,samplers,hash,entry.TextureInfo)
                && AlphaCutoutPreview.ValidateExpanded(m.Textures?[0],entry.TextureInfo)!=null;
        }
        if (!simplified.Any(x=>HasRecoveredMask(x.Geometry,meshByIndex[x.Index]))) return null;
        if (detailed.Any(x=>HasRecoveredMask(x.Geometry,meshByIndex[x.Index]))) return null;
        // Require comparable spatial envelopes and a substantial reduction in
        // triangle count. This avoids applying the interpretation to arbitrary
        // disjoint models that happen to carry the same header bytes.
        var a=detailed.SelectMany(x=>x.Geometry.Positions).ToArray();
        var b=simplified.SelectMany(x=>x.Geometry.Positions).ToArray();
        if(a.Length==0 || b.Length==0) return null;
        var alo=a.Aggregate(Vector3.Min);var ahi=a.Aggregate(Vector3.Max);
        var blo=b.Aggregate(Vector3.Min);var bhi=b.Aggregate(Vector3.Max);
        // The auxiliary fence model becomes thicker at lower native LODs.
        // Compare the planar extents tightly; allow thickness growth only along
        // a demonstrably thin axis, with overlap and a stable center required.
        var span=ahi-alo;
        float largest=MathF.Max(span.X,MathF.Max(span.Y,span.Z));
        if(!float.IsFinite(largest) || largest<=0) return null;
        float Tolerance(float s)=>s<largest*.10f ? MathF.Max(.075f,largest*.05f) : MathF.Max(.025f,s*.08f);
        var tolerance=new Vector3(Tolerance(span.X),Tolerance(span.Y),Tolerance(span.Z));
        static bool Within(Vector3 v,Vector3 t)=>MathF.Abs(v.X)<=t.X && MathF.Abs(v.Y)<=t.Y && MathF.Abs(v.Z)<=t.Z;
        var centerTolerance=new Vector3(MathF.Max(.025f,largest*.02f));
        if(!Within(blo-alo,tolerance)||!Within(bhi-ahi,tolerance) ||
            !Within((blo+bhi-alo-ahi)*.5f,centerTolerance) ||
            blo.X>ahi.X || blo.Y>ahi.Y || blo.Z>ahi.Z || bhi.X<alo.X || bhi.Y<alo.Y || bhi.Z<alo.Z ||
            simplified.Sum(x=>x.Geometry.Indices.Length)>=detailed.Sum(x=>x.Geometry.Indices.Length)) return null;
        // Only after the complete native pair has been validated. The proxy
        // retains its original shadow-only role; never enable depth for a decal.
        if (singleSampleDepth)
            foreach (var x in detailed)
            {
                var mesh = meshByIndex[x.Index];
                if (mesh.ShaderState.PackedVal == ShaderState.Cutout.PackedVal)
                    mesh.PreviewSingleSampleCutoutDepth = true;
            }
        return new[]{
            new Model { Name=modelName+"_main_ED", Meshes=detailed.Select(x=>meshByIndex[x.Index]).ToArray(),
                RenderInMainView=true,RenderInShadowView=false,RenderInEnvmapView=true },
            new Model { Name=modelName+"_shadow_82", Meshes=simplified.Select(x=>meshByIndex[x.Index]).ToArray(),
                RenderInMainView=false,RenderInShadowView=true,RenderInEnvmapView=false }
        };
    }
}
