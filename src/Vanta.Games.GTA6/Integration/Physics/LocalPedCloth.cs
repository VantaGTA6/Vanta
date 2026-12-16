using System;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;

namespace Vanta.Games.GTA6.Integration.Physics;

/// <summary>Local authored 3x5 flap, driven by the existing fixed-step solver.
/// Skin palette carries particle translations; no dynamic mesh upload or renderer edits.</summary>
internal sealed class LocalPedCloth
{
    const int Cols=3,Rows=5,Count=Cols*Rows;
    readonly Skeleton skeleton;
    readonly int[] palette;
    readonly Vector3[] bind;
    readonly ClothSet source=new();
    readonly int[] pins={0,1,2};
    int steps;
    ClothPreviewSimulation simulation;
    private LocalPedCloth(Skeleton skeleton,int[] palette)
    {
        this.skeleton=skeleton;this.palette=palette;
        bind=palette.Select(i=>{
            Matrix4x4.Invert(skeleton.Bones[i].BindTransformInv,out var m);
            return m.Translation;
        }).ToArray();
        foreach(var p in bind)source.Particles.Add(new[]{p.X,p.Y,p.Z,1f});
        void Edge(int a,int b)=>source.Edges.Add(new ClothEdge{A=(ushort)a,B=(ushort)b,Rest=Vector3.Distance(bind[a],bind[b])});
        for(int y=0;y<Rows;y++)
        for(int x=0;x<Cols;x++)
        {
            int i=y*Cols+x;
            if(x+1<Cols)Edge(i,i+1);
            if(y+1<Rows)Edge(i,i+Cols);
            if(x+1<Cols&&y+1<Rows){Edge(i,i+Cols+1);Edge(i+1,i+Cols);}
        }
    }
    internal static LocalPedCloth TryCreate(Piece piece,Skeleton skeleton)
    {
        var mesh=piece.AllModels.SelectMany(m=>m.Meshes).SingleOrDefault(m=>m.Name=="__local_cloth_flap");
        if(mesh==null)return null;
        var palette=mesh.Rig?.BoneIndexes;
        if(!mesh.IsSkin||palette?.Length!=Count||palette.Any(i=>i<0||i>=skeleton.Bones.Length)||
            palette.Where((i,j)=>skeleton.Bones[i].Name!="__local_cloth_"+j).Any())
            throw new ArgumentException("Invalid local cloth palette.");
        return new LocalPedCloth(skeleton,palette);
    }
    internal void Reset(){simulation=null;steps=0;}
    internal void Apply(ClipPlayer player,float time)
    {
        // Rebuild from clip start on seek backwards/loop/restart; deterministic fixed step.
        int target=(int)Math.Floor(time/ClothPreviewSimulation.TimeStep+1e-5f);
        if(simulation==null||target<steps||time==0)
        {
            var pose=player.Evaluate(0);
            var initial=new ClothSet();
            foreach(int i in palette){var v=pose.World[i].Translation;initial.Particles.Add(new[]{v.X,v.Y,v.Z,1f});}
            initial.Edges.AddRange(source.Edges);
            simulation=new ClothPreviewSimulation(initial,pins,Enumerable.Range(0,source.Edges.Count).ToArray(),new Vector3(0,0,-9.81f));
            steps=0;
        }
        for(;steps<target;steps++)
        {
            var pose=player.Evaluate((steps+1)*ClothPreviewSimulation.TimeStep);
            foreach(int i in pins)simulation.SetPinnedPosition(i,pose.World[palette[i]].Translation);
            simulation.Step();
        }
        for(int i=Cols;i<Count;i++)
        {
            var bone=skeleton.Bones[palette[i]];
            // Keep clip-derived normal orientation; only position is simulated in this proof.
            bone.AnimTransform.Translation=simulation.Positions[i];
            Matrix4x4.Invert(bone.AnimTransform,out bone.AnimTransformInv);
            bone.SkinTransform=bone.BindTransformInv*bone.AnimTransform;
        }
    }
}
