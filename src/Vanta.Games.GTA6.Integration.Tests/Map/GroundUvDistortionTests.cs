using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Numerics;
using System.Collections.Generic;
using Vanta.Games.GTA6.Integration.Materials;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class GroundUvDistortionTests
{
    [SkippableFact]
    public void MeasureTriangleUvJacobian()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        new MaterialsIntegration { DumpsDir=TestEnv.DumpsDir }.Register(null);
        var arc=TestEnv.OpenArchive("levels.rpf");
        var sb=new StringBuilder();
        foreach(var (name,offset) in new[]{("s11_w05_012_hd",0xf01484010L),("s11_w05_013_hd",0xf0157d010L)})
        {
            var (v,p)=arc.LoadResourceSegments(offset);
            var d=Gta6DrawableDecoder.DecodeDrawable(v,p,name);
            foreach(var g in d.Geometries.Where(g=>g.LodIndex==0 && (d.FourLayerUv.ContainsKey(g.ShaderIndex)||g.GeomIndex is 48 or 60 or 74)))
            {
                sb.AppendLine($"{name} g{g.GeomIndex} sh{g.ShaderIndex}");
                Measure("UV0",g.Positions,g.Uv0,g.Indices,sb);
                Measure("UV1",g.Positions,g.Uv1,g.Indices,sb);
                if(g.GeomIndex==28 && g.Indices.Length>829*3+2)
                {
                    foreach(var i in g.Indices.Skip(829*3).Take(3))
                        sb.AppendLine($"  tri829 {i}: position={g.Positions[i]} uv0={g.Uv0[i]} uv1={g.Uv1?[i]}");
                }
            }
        }
        var dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","key-lento-ground"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"uv-jacobian-audit.txt"),sb.ToString());
    }
    private static void Measure(string label,Vector3[] p,Vector2[] uv,ushort[] ix,StringBuilder sb)
    {
        if(uv==null) return;
        var ratios=new List<double>();
        var scales=new List<double>();
        int collapsed=0, total=0;
        for(int k=0;k+2<ix.Length;k+=3)
        {
            int a=ix[k],b=ix[k+1],c=ix[k+2];
            var e=p[b]-p[a];var f=p[c]-p[a];
            double x=e.Length();if(x<1e-5) continue;
            double u=Vector3.Dot(e,f)/x;double y=Math.Sqrt(Math.Max(0,f.LengthSquared()-u*u));if(y<1e-5)continue;
            var q=uv[b]-uv[a];var r=uv[c]-uv[a];
            double A=q.X/x,C=q.Y/x,B=(r.X-A*u)/y,D=(r.Y-C*u)/y;
            double trace=A*A+B*B+C*C+D*D,det=Math.Abs(A*D-B*C);
            double major=Math.Sqrt((trace+Math.Sqrt(Math.Max(0,trace*trace-4*det*det)))/2);
            double minor=major>0?det/major:0;
            total++;
            if(minor<1e-9){collapsed++;continue;}
            ratios.Add(major/minor);scales.Add(Math.Sqrt(det));
        }
        ratios.Sort();scales.Sort();
        double Q(List<double> a,double q)=>a.Count==0?0:a[(int)((a.Count-1)*q)];
        sb.AppendLine($"  {label} total={total} collapsed={collapsed} ratio p50={Q(ratios,.5):F3} p95={Q(ratios,.95):F3} max={Q(ratios,1):F3} uv/m median={Q(scales,.5):G5}");
    }
}
