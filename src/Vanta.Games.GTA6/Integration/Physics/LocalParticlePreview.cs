using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Physics;

/// <summary>Bounded, deterministic local burst preview using the existing skeletal draw path.
/// Each visible marker is actual geometry; no native particle import or shader changes.</summary>
internal static class LocalParticlePreview
{
    private sealed class Document
    {
        public int Version {get;set;}
        public string Name {get;set;}
        public int Count {get;set;}
        public float Rate {get;set;}
        public float Lifetime {get;set;}
        public float Radius {get;set;}
        public float Speed {get;set;}
        public float Spread {get;set;}
        public float Gravity {get;set;}
        public int Seed {get;set;}
        public uint Color {get;set;}
    }
    private static bool Range(float x,float a,float b)=>float.IsFinite(x)&&x>=a&&x<=b;
    internal static (PiecePack Pack,Func<Entity,Animator> Factory) Read(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".vanta-particle.json",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a local emitter JSON.");
        using var stream=File.OpenRead(path);
        if(stream.Length>16384)throw new InvalidDataException("Emitter exceeds 16 KiB.");
        var d=JsonSerializer.Deserialize<Document>(stream);
        if(d==null||d.Version!=1||string.IsNullOrWhiteSpace(d.Name)||d.Name.Length>80||d.Count is <1 or >64||
            !Range(d.Rate,1,60)||!Range(d.Lifetime,.1f,3)||!Range(d.Radius,.015f,.15f)||
            !Range(d.Speed,.1f,3)||!Range(d.Spread,0,2)||!Range(d.Gravity,-3,3))
            throw new InvalidDataException("Invalid local emitter parameters.");
        var sk=new Gta6DecodedSkeleton{Name=d.Name};
        var drawable=new Gta6DecodedDrawable{Name=d.Name,Skeleton=sk};
        var textures=new Dictionary<ulong,Texture>();
        void Add(int i,string name,Vector3 scale,uint color)
        {
            uint hash=NameHash.Joaat(name);
            sk.HashToIndex.Add(hash,i);
            sk.Bones.Add(new Gta6DecodedBone{Index=i,Name=name,Hash32=hash,ParentIndex=i==0?-1:0,
                Position=Vector3.Zero,BindPoseInv=Matrix4x4.Identity});
            Vector3[] points={Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ};
            int[] faces={0,2,4,2,1,4,1,3,4,3,0,4,2,0,5,1,2,5,3,1,5,0,3,5};
            var positions=new List<Vector3>();var normals=new List<Vector3>();
            for(int j=0;j<faces.Length;j+=3)
            {
                var a=points[faces[j]]*scale;var b=points[faces[j+1]]*scale;var c=points[faces[j+2]]*scale;
                var n=Vector3.Normalize(Vector3.Cross(b-a,c-a));
                positions.AddRange(new[]{a,b,c});normals.AddRange(new[]{n,n,n});
            }
            drawable.Geometries.Add(new Gta6DecodedGeometry{Name=name,GeomIndex=i,ShaderIndex=i,LodIndex=0,
                Positions=positions.ToArray(),Normals=normals.ToArray(),Uv0=Enumerable.Repeat(Vector2.Zero,positions.Count).ToArray(),
                Colors0=Enumerable.Repeat(0xffffffffu,positions.Count).ToArray(),Indices=Enumerable.Range(0,positions.Count).Select(x=>(ushort)x).ToArray()});
            ulong id=(ulong)i+1;textures[id]=Texture.Create(name,4,4,(x,y)=>color|0xff000000u,true);
            drawable.ShaderSamplers[i]=new(){[0]=id};
        }
        Add(0,"emitter_origin",new Vector3(.17f,.17f,.07f),0xff686058);
        for(int i=0;i<d.Count;i++)Add(i+1,"spark_"+i,new Vector3(d.Radius),d.Color);
        var piece=Gta6DrawableDecoder.BuildPiece(drawable,h=>textures.GetValueOrDefault(h))??throw new InvalidDataException("Cannot build emitter geometry.");
        var map=sk.Bones.ToDictionary(b=>b.Name,b=>b.Index);
        foreach(var mesh in piece.AllModels.SelectMany(m=>m.Meshes))
        {
            if(!map.TryGetValue(mesh.Name,out int i))throw new InvalidDataException("Invalid emitter marker binding.");
            mesh.BoneIndex=i;
        }
        piece.UpdateAllModels();piece.UpdateBounds();
        // Conservative framing for the entire authored trajectory, not just the spawn point.
        float xy=Math.Max(.2f,d.Spread*d.Lifetime+d.Radius);
        // Use the slowest authored vertical launch (80% of Speed); with negative gravity it descends farthest.
        float minZ=Math.Min(-.1f,Math.Min(0,.8f*d.Speed*d.Lifetime+.5f*d.Gravity*d.Lifetime*d.Lifetime)-d.Radius);
        float maxZ=Math.Max(.2f,d.Speed*d.Lifetime+.5f*Math.Max(0,d.Gravity)*d.Lifetime*d.Lifetime+d.Radius);
        var lo=new Vector3(-xy,-xy,minZ);var hi=new Vector3(xy,xy,maxZ);
        piece.BoundingBox=new BoundingBox(lo,hi);
        piece.BoundingSphere=new BoundingSphere((lo+hi)*.5f,Vector3.Distance(lo,hi)*.5f);
        var pack=new PiecePack{Piece=piece,Pieces=new(){[new JenkHash(piece.Name)]=piece}};
        return(pack,e=>new BurstAnimator(e,d));
    }

    private sealed class BurstAnimator:Animator
    {
        readonly Document d;
        readonly Skeleton skeleton;
        readonly Vector3[] velocities;
        readonly double duration;
        double lastTime=double.NaN;
        internal BurstAnimator(Entity target,Document d)
        {
            this.d=d;Target=target;
            target.CreateSkeletonInstance();skeleton=target.Skeleton;
            var random=new Random(d.Seed);velocities=new Vector3[d.Count];
            for(int i=0;i<velocities.Length;i++)
            {
                float angle=(float)(random.NextDouble()*Math.PI*2);
                float spread=d.Spread*(.35f+.65f*(float)random.NextDouble());
                velocities[i]=new Vector3(MathF.Cos(angle)*spread,MathF.Sin(angle)*spread,d.Speed*(.8f+.2f*(float)random.NextDouble()));
            }
            duration=d.Count/(double)d.Rate+d.Lifetime;Playing=false;Update(0);
        }
        public override void Update(float elapsed)
        {
            if(!double.IsFinite(CurrentTime))CurrentTime=0;
            base.Update(float.IsFinite(elapsed)?Math.Max(0,elapsed):0);
            CurrentTime=Math.Clamp(CurrentTime,0,duration);
            if(CurrentTime>=duration)Playing=false;
            if(CurrentTime==lastTime)return;
            for(int i=0;i<velocities.Length;i++)
            {
                float age=(float)(CurrentTime-(i+1)/(double)d.Rate);
                bool active=age>=0&&age<d.Lifetime;
                // Inactive markers have degenerate triangles (zero size), not stale particles.
                Vector3 pos=active?velocities[i]*age+new Vector3(0,0,.5f*d.Gravity*age*age):Vector3.Zero;
                float size=active?MathF.Max(.15f,1-age/d.Lifetime):0;
                var bone=skeleton.Bones[i+1];
                bone.AnimTransform=Matrix4x4.CreateScale(size)*Matrix4x4.CreateTranslation(pos);
                if(!Matrix4x4.Invert(bone.AnimTransform,out bone.AnimTransformInv))bone.AnimTransformInv=Matrix4x4.Identity;
                bone.SkinTransform=bone.AnimTransform;
            }
            skeleton.UpdateBoneTransforms(false);skeleton.UpdateThisFrame=true;lastTime=CurrentTime;
        }
    }
}
