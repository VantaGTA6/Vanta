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

/// <summary>Experimental local rigid geometry with explicit bone bindings; not a native resource importer.</summary>
internal static class LocalPropPreview
{
    private sealed class Document
    {
        public int Version { get; set; }
        public string Name { get; set; }
        public Bone[] Bones { get; set; }
        public Part[] Meshes { get; set; }
    }
    private sealed class Bone
    {
        public string Name { get; set; }
        public int Parent { get; set; } = int.MinValue; // Omitted is invalid, not root 0.
        public float[] Offset { get; set; }
    }
    private sealed class Part
    {
        public string Name { get; set; }
        public int Bone { get; set; } = int.MinValue; // Binding 0 or -1 must be explicit.
        public float[][] Positions { get; set; }
        public float[][] Normals { get; set; }
        public float[][] Uv { get; set; }
        public ushort[] Indices { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public uint[] Pixels { get; set; }
    }
    private static bool ValidName(string s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 80;
    private static bool ValidVec(float[] v,int count) => v?.Length == count && v.All(x => float.IsFinite(x) && Math.Abs(x) <= 1000);
    private static Vector3 Vec(float[] v) => new(v[0],v[1],v[2]);
    public static PiecePack Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".vanta-prop.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a local .vanta-prop.json model.");
        using var stream = File.OpenRead(path);
        if (stream.Length > 4 * 1024 * 1024) throw new InvalidDataException("Local prop exceeds 4 MiB.");
        var doc = JsonSerializer.Deserialize<Document>(stream);
        if (doc?.Version != 1 || !ValidName(doc.Name) || doc.Bones is not {Length: >=1 and <=64} || doc.Meshes is not {Length: >=1 and <=64})
            throw new InvalidDataException("Unsupported local prop document.");
        var sk = new Gta6DecodedSkeleton { Name=doc.Name };
        var rest = new Vector3[doc.Bones.Length];
        for(int i=0;i<doc.Bones.Length;i++)
        {
            var b=doc.Bones[i];
            if (b==null || !ValidName(b.Name) || !ValidVec(b.Offset,3) || (i==0 ? b.Parent!=-1 : b.Parent<0 || b.Parent>=i))
                throw new InvalidDataException("Expected a single parent-first rigid skeleton.");
            uint hash=NameHash.Joaat(b.Name);
            if (hash==0 || !sk.HashToIndex.TryAdd(hash,i)) throw new InvalidDataException("Duplicate bone name.");
            var offset=Vec(b.Offset);
            rest[i]=offset+(b.Parent<0?Vector3.Zero:rest[b.Parent]);
            sk.Bones.Add(new Gta6DecodedBone { Index=i, Name=b.Name, Hash32=hash, ParentIndex=b.Parent, Position=offset, BindPoseInv=Matrix4x4.CreateTranslation(-rest[i]) });
        }
        var bindings=new Dictionary<string,int>(StringComparer.Ordinal);
        var textures=new Dictionary<ulong,Texture>();
        var d=new Gta6DecodedDrawable { Name=doc.Name,Skeleton=sk };
        for(int i=0;i<doc.Meshes.Length;i++)
        {
            var m=doc.Meshes[i];
            if (m==null || !ValidName(m.Name) || m.Bone < -1 || m.Bone >= doc.Bones.Length ||
                !bindings.TryAdd(m.Name,m.Bone) || m.Positions is not {Length: >=3 and <=4096} ||
                m.Normals?.Length != m.Positions.Length || m.Uv?.Length != m.Positions.Length ||
                m.Positions.Any(v=>!ValidVec(v,3)) || m.Normals.Any(v=>!ValidVec(v,3) || Vec(v).LengthSquared()<1e-12f) ||
                m.Uv.Any(v=>!ValidVec(v,2)) || m.Indices is not {Length: >=3 and <=12288} ||
                m.Indices.Length%3!=0 || m.Indices.Any(v=>v>=m.Positions.Length) ||
                m.Width<1 || m.Width>128 || m.Height<1 || m.Height>128 || m.Pixels?.Length!=m.Width*m.Height)
                throw new InvalidDataException("Invalid explicit local mesh.");
            var positions=m.Positions.Select(Vec).ToArray();
            LocalPreviewGeometry.RequireNonDegenerateTriangles(positions,m.Indices);
            ulong texId=(ulong)i+1;
            textures[texId]=Texture.Create("local-prop-"+i,(ushort)m.Width,(ushort)m.Height,(x,y)=>m.Pixels[(int)y*m.Width+(int)x],true);
            d.ShaderSamplers[i]=new(){[0]=texId};
            d.Geometries.Add(new Gta6DecodedGeometry { Name=m.Name,LodIndex=0,GeomIndex=i,ShaderIndex=i,RenderBucket=1,
                Positions=positions,Normals=m.Normals.Select(v=>Vector3.Normalize(Vec(v))).ToArray(),
                Uv0=m.Uv.Select(v=>new Vector2(v[0],v[1])).ToArray(),Colors0=Enumerable.Repeat(0xffffffffu,m.Positions.Length).ToArray(),Indices=m.Indices });
        }
        var piece=Gta6DrawableDecoder.BuildPiece(d,h=>textures.GetValueOrDefault(h)) ?? throw new InvalidDataException("Local prop geometry could not be built.");
        foreach(var mesh in piece.AllModels.SelectMany(m=>m.Meshes))
        {
            if(!bindings.TryGetValue(mesh.Name,out var bone)) throw new InvalidDataException("Missing explicit mesh binding.");
            mesh.BoneIndex=bone;
            if(bone==-1){mesh.RigMode=MeshRigMode.MeshRig;mesh.Rig=null;}
        }
        piece.UpdateAllModels();piece.UpdateBounds();
        var pack=new PiecePack { Piece=piece,Pieces=new(){[new JenkHash(piece.Name)]=piece} };
        piece.SetFilePack(pack);
        return pack;
    }
}
