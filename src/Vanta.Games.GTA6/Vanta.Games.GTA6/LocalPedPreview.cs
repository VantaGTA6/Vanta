using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6;

/// <summary>Small local authored articulated character format, no native resources or external references.</summary>
internal static class LocalPedPreview
{
    private sealed class Document
    {
        public int Version { get; set; }
        public string Name { get; set; }
        public Part[] Parts { get; set; }
        public WeightedSurface Skin { get; set; }
        public Sleeve[] Sleeves { get; set; }
        public Flap Cloth { get; set; }
    }
    private sealed class Flap
    {
        public string Anchor { get; set; }
        public float[] TopCenter { get; set; }
        public float Width { get; set; }
        public float Length { get; set; }
        public uint Color { get; set; }
    }
    private sealed class Sleeve
    {
        public string Name { get; set; }
        public WeightedSurface Surface { get; set; }
    }
    private sealed class Part
    {
        public string Bone { get; set; }
        public int Parent { get; set; } = int.MinValue; // Omitted is invalid, not root 0.
        public float[] Offset { get; set; }
        public float[] Center { get; set; }
        public float[] Size { get; set; }
        public uint Color { get; set; }
    }
    // V2 permits one explicit, continuous surface shared by a parent/child pair.
    // Positions are in model bind space, not bone-local coordinates.
    private sealed class WeightedSurface
    {
        public string[] Bones { get; set; }
        public float[][] Positions { get; set; }
        public float[][] Normals { get; set; }
        public float[] ChildWeights { get; set; }
        public ushort[] Indices { get; set; }
        public uint Color { get; set; }
    }
    private static Vector3 Vec(float[] a, bool positive = false)
    {
        if (a?.Length != 3 || a.Any(v => !float.IsFinite(v) || Math.Abs(v) > 10 || (positive && v < .005f)))
            throw new InvalidDataException("Invalid character part vector.");
        return new Vector3(a[0], a[1], a[2]);
    }
    public static PiecePack Read(string path) => ReadWardrobe(path).Pack;

    public static (PiecePack Pack, LocalPedClothingVariant[] Variants) ReadWardrobe(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".vanta-ped.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a local .vanta-ped.json character.");
        using var stream = File.OpenRead(path);
        if (stream.Length > 256 * 1024) throw new InvalidDataException("Character exceeds 256 KiB.");
        var doc = JsonSerializer.Deserialize<Document>(stream);
        if (doc == null || (doc.Version != 1 && doc.Version != 2 && doc.Version != 3 && doc.Version != 4) || string.IsNullOrWhiteSpace(doc.Name) || doc.Name.Length > 80 ||
            doc.Parts is not { Length: >= 2 and <= 64 })
            throw new InvalidDataException("Unsupported local character document.");
        if ((doc.Version == 1 && doc.Skin != null) || (doc.Version >= 2 && doc.Skin == null))
            throw new InvalidDataException("Version 2/3 requires one weighted body surface.");
        if (doc.Version < 3 && doc.Sleeves != null)
            throw new InvalidDataException("Clothing requires version 3.");
        if (doc.Version >= 3 && (doc.Sleeves is not { Length: 2 } ||
            doc.Sleeves.Any(s => s == null || string.IsNullOrWhiteSpace(s.Name) || s.Name.Length > 40 ||
                s.Surface?.Bones == null || doc.Skin.Bones == null || !s.Surface.Bones.SequenceEqual(doc.Skin.Bones)) ||
            doc.Sleeves.Select(s=>s.Name).Distinct(StringComparer.Ordinal).Count() != 2))
            throw new InvalidDataException("Expected two named sleeve variants for the same explicit bone pair.");
        if ((doc.Version == 4) != (doc.Cloth != null))
            throw new InvalidDataException("Version 4 requires an explicit cloth flap.");
        var bare = Build(doc, null);
        var variants = (doc.Sleeves ?? Array.Empty<Sleeve>()).Select(s =>
            new LocalPedClothingVariant(s.Name, Build(doc, s.Surface))).ToArray();
        return (bare, variants);
    }

    private static PiecePack Build(Document doc, WeightedSurface garment)
    {
        var surface = doc.Skin;
        const string surfaceName = "__local_weighted_surface";
        const string garmentName = "__local_sleeve";
        if (doc.Parts.Any(x => x?.Bone == surfaceName || x?.Bone == garmentName))
            throw new InvalidDataException("Reserved segment name.");
        int[] palette = null;
        if (surface != null)
        {
            if (surface.Bones?.Length != 2 || surface.Bones.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Select two explicit surface bones.");
            palette = surface.Bones.Select(name => Array.FindIndex(doc.Parts, part => part?.Bone == name)).ToArray();
            if (palette[0] < 0 || palette[1] < 0 || doc.Parts[palette[1]].Parent != palette[0])
                throw new InvalidDataException("Surface bones must be a parent and its child.");
        }
        const string clothName = "__local_cloth_flap";
        const string clothBonePrefix = "__local_cloth_";
        if (doc.Parts.Any(x=>x?.Bone?.StartsWith(clothBonePrefix,StringComparison.Ordinal)==true))
            throw new InvalidDataException("Reserved cloth bone name.");
        var sk = new Gta6DecodedSkeleton { Name = doc.Name };
        var drawable = new Gta6DecodedDrawable { Name = doc.Name, Skeleton = sk };
        var rest = new Vector3[doc.Parts.Length];
        var textures = new Dictionary<ulong, Texture>();
        for (int i = 0; i < doc.Parts.Length; i++)
        {
            var part = doc.Parts[i];
            if (part == null || string.IsNullOrWhiteSpace(part.Bone) || part.Bone.Length > 64 ||
                (i == 0 ? part.Parent != -1 : part.Parent < 0 || part.Parent >= i))
                throw new InvalidDataException("Character bones must be unique and parent-first with one root.");
            var offset = Vec(part.Offset);
            var center = Vec(part.Center);
            var size = Vec(part.Size, true);
            rest[i] = offset + (part.Parent < 0 ? Vector3.Zero : rest[part.Parent]);
            uint hash = NameHash.Joaat(part.Bone);
            if (hash == 0 || !sk.HashToIndex.TryAdd(hash, i)) throw new InvalidDataException("Duplicate character bone.");
            sk.Bones.Add(new Gta6DecodedBone { Index = i, Name = part.Bone, Hash32 = hash,
                ParentIndex = part.Parent, Position = offset, BindPoseInv = Matrix4x4.CreateTranslation(-rest[i]) });
            if (palette != null && palette.Contains(i)) continue;
            // Local coordinates on each rigid segment; explicit bone mapping, not mesh order.
            var positions = new List<Vector3>(); var normals = new List<Vector3>();
            var uv = new List<Vector2>(); var indices = new List<ushort>();
            void Face(Vector3 normal, Vector3 u, Vector3 v)
            {
                ushort start = (ushort)positions.Count;
                Vector3 Scale(Vector3 q) => center + q * size * .5f;
                positions.Add(Scale(normal-u-v)); positions.Add(Scale(normal+u-v));
                positions.Add(Scale(normal-u+v)); positions.Add(Scale(normal+u+v));
                for (int j=0;j<4;j++) normals.Add(normal);
                uv.AddRange(new[]{Vector2.Zero,Vector2.UnitX,Vector2.UnitY,Vector2.One});
                indices.AddRange(new ushort[]{start,(ushort)(start+1),(ushort)(start+2),(ushort)(start+1),(ushort)(start+3),(ushort)(start+2)});
            }
            Face(Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ);
            Face(-Vector3.UnitX,-Vector3.UnitY,Vector3.UnitZ);
            Face(Vector3.UnitY,-Vector3.UnitX,Vector3.UnitZ);
            Face(-Vector3.UnitY,Vector3.UnitX,Vector3.UnitZ);
            Face(Vector3.UnitZ,Vector3.UnitX,Vector3.UnitY);
            Face(-Vector3.UnitZ,Vector3.UnitX,-Vector3.UnitY);
            drawable.Geometries.Add(new Gta6DecodedGeometry { Name = part.Bone, GeomIndex = i, ShaderIndex = i, LodIndex = 0,
                Positions = positions.ToArray(), Normals = normals.ToArray(), Uv0 = uv.ToArray(),
                Colors0 = Enumerable.Repeat(0xffffffffu, positions.Count).ToArray(), Indices = indices.ToArray() });
            ulong texId = (ulong)i + 1;
            uint color = part.Color | 0xff000000u;
            textures[texId] = Texture.Create("local-ped-" + i, 4, 4, (x,y) => color, true);
            drawable.ShaderSamplers[i] = new() { [0] = texId };
        }
        void AddSurface(WeightedSurface input, string name, int id)
        {
            int count = input.Positions?.Length ?? 0;
            if (count is < 3 or > 2048 || input.Normals?.Length != count || input.ChildWeights?.Length != count ||
                input.Indices == null || input.Indices.Length < 3 || input.Indices.Length > 12288 ||
                input.Indices.Length % 3 != 0 || input.Indices.Any(i => i >= count) ||
                input.ChildWeights.Any(w => !float.IsFinite(w) || w < 0 || w > 1) ||
                !input.ChildWeights.Any(w => w > 0 && w < 1))
                throw new InvalidDataException("Invalid weighted surface geometry or weights.");
            var positions = input.Positions.Select(a => Vec(a)).ToArray();
            LocalPreviewGeometry.RequireNonDegenerateTriangles(positions,input.Indices);
            var normals = input.Normals.Select(a => Vec(a)).ToArray();
            if (normals.Any(n => n.LengthSquared() < .01f)) throw new InvalidDataException("Invalid weighted surface normal.");
            drawable.Geometries.Add(new Gta6DecodedGeometry { Name = name, GeomIndex = id, ShaderIndex = id, LodIndex = 0,
                Positions = positions, Normals = normals.Select(Vector3.Normalize).ToArray(),
                Uv0 = positions.Select(v => new Vector2(v.X, v.Z)).ToArray(),
                Colors0 = Enumerable.Repeat(0xffffffffu,count).ToArray(), Indices = input.Indices });
            ulong texId = (ulong)id + 1;
            textures[texId] = Texture.Create(name,4,4,(x,y)=>input.Color | 0xff000000u,true);
            drawable.ShaderSamplers[id] = new() { [0] = texId };
        }
        if (surface != null) AddSurface(surface, surfaceName, doc.Parts.Length);
        if (garment != null) AddSurface(garment, garmentName, doc.Parts.Length + 1);
        Vector3[] clothPositions = null;
        int[] clothPalette = null;
        if (doc.Cloth is { } flap)
        {
            int anchor = Array.FindIndex(doc.Parts, part=>part.Bone==flap.Anchor);
            var top = Vec(flap.TopCenter);
            if (anchor < 0 || !float.IsFinite(flap.Width) || !float.IsFinite(flap.Length) ||
                flap.Width is < .05f or > .5f || flap.Length is < .1f or > .8f)
                throw new InvalidDataException("Invalid local cloth dimensions or anchor.");
            const int cols=3, rows=5;
            clothPositions=new Vector3[cols*rows]; clothPalette=new int[cols*rows];
            var faces=new List<ushort>();
            for(int y=0;y<rows;y++)
            for(int x=0;x<cols;x++)
            {
                int i=y*cols+x, bi=sk.Bones.Count;
                float u=flap.Width*(x/(float)(cols-1)-.5f); var pos=top+new Vector3(.5f*u,.8660254f*u,-flap.Length*y/(rows-1));
                clothPositions[i]=pos;clothPalette[i]=bi;
                string name=clothBonePrefix+i;
                uint hash=NameHash.Joaat(name);
                if (!sk.HashToIndex.TryAdd(hash,bi)) throw new InvalidDataException("Cloth bone hash collision.");
                sk.Bones.Add(new Gta6DecodedBone {Index=bi,Name=name,Hash32=hash,ParentIndex=anchor,
                    Position=pos-rest[anchor],BindPoseInv=Matrix4x4.CreateTranslation(-pos)});
                if(x<cols-1&&y<rows-1)
                {
                    ushort a=(ushort)i,b=(ushort)(i+1),c=(ushort)(i+cols),d=(ushort)(i+cols+1);
                    faces.AddRange(new ushort[]{a,c,b,b,c,d,a,b,c,b,d,c});
                }
            }
            int id=doc.Parts.Length+2;
            drawable.Geometries.Add(new Gta6DecodedGeometry{Name=clothName,GeomIndex=id,ShaderIndex=id,LodIndex=0,
                Positions=clothPositions,Normals=Enumerable.Repeat(new Vector3(.8660254f,-.5f,0),clothPositions.Length).ToArray(),
                Uv0=clothPositions.Select(v=>new Vector2(v.X,v.Z)).ToArray(),
                Colors0=Enumerable.Repeat(0xffffffffu,clothPositions.Length).ToArray(),Indices=faces.ToArray()});
            ulong texId=(ulong)id+1;
            textures[texId]=Texture.Create(clothName,4,4,(x,y)=>flap.Color|0xff000000u,true);
            drawable.ShaderSamplers[id]=new(){[0]=texId};
        }
        var piece = Gta6DrawableDecoder.BuildPiece(drawable, h => textures.GetValueOrDefault(h))
            ?? throw new InvalidDataException("Cannot build character geometry.");
        var names = doc.Parts.Select((part,i)=>(part.Bone,i)).ToDictionary(x=>x.Bone,x=>x.i);
        foreach (var mesh in piece.AllModels.SelectMany(m=>m.Meshes))
        {
            if (mesh.Name == clothName && clothPositions != null)
            {
                int stride=mesh.VertexStride,count=clothPositions.Length;
                var source=mesh.VertexData;
                if (mesh.VertexLayout.SemanticsString!="PNCTX" || stride!=56 || source.Length!=count*stride)
                    throw new InvalidDataException("Unexpected cloth vertex layout.");
                var layout=new VertexLayout("PWWIINCTX","444553524");
                using var bytes=new MemoryStream();using var writer=new BinaryWriter(bytes);
                for(int i=0;i<count;i++)
                {
                    var v=clothPositions[i];
                    if (Vector3.Distance(v,new Vector3(BitConverter.ToSingle(source,i*stride),BitConverter.ToSingle(source,i*stride+4),BitConverter.ToSingle(source,i*stride+8)))>1e-6f)
                        throw new InvalidDataException("Cloth vertex order changed.");
                    writer.Write(source,i*stride,16);
                    foreach(float w in new[]{1f,0f,0f,0f,0f,0f,0f,0f})writer.Write(w);
                    writer.Write(new byte[]{(byte)i,0,0,0,0,0,0,0});
                    writer.Write(source,i*stride+16,stride-16);
                }
                mesh.VertexLayout=layout;mesh.VertexStride=layout.Stride;mesh.VertexData=bytes.ToArray();
                if(mesh.VertexData.Length!=count*layout.Stride)throw new InvalidDataException("Invalid cloth vertex stride.");
                mesh.IsSkin=true;mesh.BoneIndex=-1;mesh.RigMode=MeshRigMode.MeshRig;
                mesh.Rig=new SkeletonRig(piece.Skeleton,true,clothPalette);
                mesh.UpdateVertexLayoutDependencies();mesh.UpdateBounds();
                continue;
            }
            var weighted = mesh.Name == surfaceName ? surface : mesh.Name == garmentName ? garment : null;
            if (weighted != null)
            {
                // Exact vertex declaration and two-entry mesh palette proven in 31.4.
                var source = mesh.VertexData;
                int stride = mesh.VertexStride, count = weighted.Positions.Length;
                if (mesh.VertexLayout.SemanticsString != "PNCTX" || stride != 56 || source.Length != count * stride)
                    throw new InvalidDataException("Unexpected local surface vertex layout.");
                var layout = new VertexLayout("PWWIINCTX","444553524");
                using var bytes = new MemoryStream();
                using var writer = new BinaryWriter(bytes);
                for (int i=0;i<count;i++)
                {
                    // Ensure vertex order was retained by BuildPiece before assigning authored weights.
                    var pos = weighted.Positions[i];
                    for (int j=0;j<3;j++)
                        if (Math.Abs(BitConverter.ToSingle(source,i*stride+j*4)-pos[j]) > 1e-6f)
                            throw new InvalidDataException("Weighted vertex order changed.");
                    writer.Write(source,i*stride,16);
                    float w = weighted.ChildWeights[i];
                    foreach (float x in new[]{1-w,w,0f,0f,0f,0f,0f,0f}) writer.Write(x);
                    writer.Write(new byte[]{0,1,0,0,0,0,0,0});
                    writer.Write(source,i*stride+16,stride-16);
                }
                mesh.VertexLayout=layout;mesh.VertexStride=layout.Stride;mesh.VertexData=bytes.ToArray();
                if (mesh.VertexData.Length != count * layout.Stride) throw new InvalidDataException("Invalid skin vertex stride.");
                mesh.IsSkin=true;mesh.BoneIndex=-1;mesh.RigMode=MeshRigMode.MeshRig;
                mesh.Rig=new SkeletonRig(piece.Skeleton,true,palette);
                mesh.UpdateVertexLayoutDependencies();mesh.UpdateBounds();
                continue;
            }
            if (!names.TryGetValue(mesh.Name, out int index)) throw new InvalidDataException("Missing explicit segment binding.");
            mesh.BoneIndex = index;
        }
        piece.UpdateAllModels(); piece.UpdateBounds();
        return new PiecePack { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
    }
}
