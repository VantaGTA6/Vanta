using System.IO;
using System.Numerics;

namespace Vanta.Games.GTA6;

/// <summary>Validation only for explicitly authored local JSON geometry; no native mesh changes.</summary>
internal static class LocalPreviewGeometry
{
    internal static void RequireNonDegenerateTriangles(Vector3[] positions, ushort[] indices)
    {
        if(positions==null || indices==null || indices.Length<3 || indices.Length%3!=0)
            throw new InvalidDataException("Expected complete authored triangles.");
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            if(a>=positions.Length||b>=positions.Length||c>=positions.Length||a==b||a==c||b==c)
                throw new InvalidDataException("Invalid or repeated authored triangle index.");

            // Positions are validated finite by the importer; use double intermediates
            // so very small but nonzero faces need no arbitrary area threshold.
            var p=positions[a];var q=positions[b];var r=positions[c];
            double ux=(double)q.X-p.X,uy=(double)q.Y-p.Y,uz=(double)q.Z-p.Z;
            double vx=(double)r.X-p.X,vy=(double)r.Y-p.Y,vz=(double)r.Z-p.Z;
            double nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;
            if(nx==0 && ny==0 && nz==0)
                throw new InvalidDataException("Coincident or collinear authored triangle vertices.");
        }
    }
}
