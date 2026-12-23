using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;

namespace Vanta.Forms.Utilities;

/// <summary>
/// A small shaded picture of a model, drawn on the CPU: no device, so it runs on any thread beside the 3D viewers.
/// Shape only; textures belong to the preview.
/// </summary>
public static class ModelThumbnail
{
	private const int EnoughTriangles = 1500;

	/// <summary>Null when the pack has nothing to draw.</summary>
	public static Bitmap Render(PiecePack pack, int size)
	{
		var points = new List<float>();
		foreach (Piece piece in pack?.Pieces?.Values.Where(p => p != null) ?? Enumerable.Empty<Piece>()) Collect(piece, points);
		return Render(CollectionsMarshal.AsSpan(points), size);
	}

	private static IEnumerable<Mesh> Meshes(IEnumerable<Model> models) =>
		(models ?? Enumerable.Empty<Model>()).Where(m => m?.Meshes != null).SelectMany(m => m.Meshes).Where(m => m?.VertexData != null && m.Indices != null && m.Topology == MeshTopology.TriangleList);

	private static void Collect(Piece piece, List<float> points)
	{
		// The smallest level of detail that still has enough triangles for a picture this size.
		Mesh[] meshes = (piece.Lods ?? Array.Empty<PieceLod>()).Select(l => Meshes(l?.Models).ToArray()).Reverse().FirstOrDefault(l => l.Sum(m => m.Indices.Length / 3) >= EnoughTriangles)
			?? Meshes(piece.Lods is { Length: > 0 } ? piece.Lods[0]?.Models : null).ToArray();
		if (meshes.Length == 0) meshes = Meshes(piece.AllModels).ToArray();
		foreach (Mesh mesh in meshes)
		{
			Bone bone = mesh.BoneIndex >= 0 ? piece.Skeleton?.GetBone(mesh.BoneIndex) : null;
			var corners = new (float X, float Y, float Z)[mesh.VertexCount];
			for (int i = 0; i < corners.Length; i++)
			{
				var p = mesh.GetVertexPosition(i);
				if (bone != null) p = System.Numerics.Vector3.Transform(p, bone.AnimTransform);
				corners[i] = (p.X, p.Y, p.Z);
			}
			for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
			{
				int a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
				if (a >= corners.Length || b >= corners.Length || c >= corners.Length) continue;
				Add(corners[a]);
				Add(corners[b]);
				Add(corners[c]);
			}
		}

		void Add((float X, float Y, float Z) p)
		{
			points.Add(p.X);
			points.Add(p.Y);
			points.Add(p.Z);
		}
	}

	/// <summary>Draws triangles given as nine numbers each (Z up), seen from the front, a little to the side and above.</summary>
	public static Bitmap Render(ReadOnlySpan<float> triangles, int size)
	{
		const float turn = 0.55f, tilt = 0.3f;
		float ct = MathF.Cos(turn), st = MathF.Sin(turn), ce = MathF.Cos(tilt), se = MathF.Sin(tilt);
		int count = triangles.Length / 3;
		var view = new float[count * 3];
		float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
		for (int i = 0; i < count; i++)
		{
			float x = triangles[i * 3], y = triangles[i * 3 + 1], z = triangles[i * 3 + 2];
			// The front of a model looks along -Y.
			float side = x * ct - y * st, near = -x * st - y * ct;
			float up = z * ce - near * se, depth = near * ce + z * se;
			view[i * 3] = side;
			view[i * 3 + 1] = up;
			view[i * 3 + 2] = depth;
			if (!float.IsFinite(side + up + depth)) continue;
			minX = Math.Min(minX, side);
			maxX = Math.Max(maxX, side);
			minY = Math.Min(minY, up);
			maxY = Math.Max(maxY, up);
		}
		float extent = Math.Max(maxX - minX, maxY - minY);
		if (count < 3 || !(extent > 0)) return null;

		// Drawn at twice the size and scaled down, which smooths the edges.
		int big = size * 2;
		float scale = big * 0.92f / extent, offX = big / 2f - (minX + maxX) / 2 * scale, offY = big / 2f + (minY + maxY) / 2 * scale;
		var pixels = new int[big * big];
		var buffer = new float[big * big];
		Array.Fill(buffer, float.MinValue);
		for (int t = 0; t + 8 < view.Length; t += 9)
		{
			float ax = view[t] * scale + offX, ay = offY - view[t + 1] * scale, az = view[t + 2] * scale;
			float bx = view[t + 3] * scale + offX, by = offY - view[t + 4] * scale, bz = view[t + 5] * scale;
			float cx = view[t + 6] * scale + offX, cy = offY - view[t + 7] * scale, cz = view[t + 8] * scale;
			float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
			if (!float.IsFinite(area + az + bz + cz) || Math.Abs(area) < 1e-6f) continue;
			float nx = (by - ay) * (cz - az) - (bz - az) * (cy - ay), ny = (bz - az) * (cx - ax) - (bx - ax) * (cz - az);
			float length = MathF.Sqrt(nx * nx + ny * ny + area * area);
			float flip = area < 0 ? -1 : 1;
			// Both sides are lit: winding is not the same across every model.
			float light = Math.Clamp((area * flip * 0.75f - nx * flip * 0.3f - ny * flip * 0.55f) / length, 0, 1);
			int shade = (int)(70 + 165 * light);
			int color = unchecked((int)0xFF000000) | (int)(shade * 0.94f) << 16 | (int)(shade * 0.97f) << 8 | Math.Min(255, shade + 6);
			int x0 = Math.Max(0, (int)MathF.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(big - 1, (int)MathF.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
			int y0 = Math.Max(0, (int)MathF.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(big - 1, (int)MathF.Ceiling(Math.Max(ay, Math.Max(by, cy))));
			for (int y = y0; y <= y1; y++)
			{
				for (int x = x0; x <= x1; x++)
				{
					float px = x + 0.5f, py = y + 0.5f;
					float wa = ((bx - px) * (cy - py) - (by - py) * (cx - px)) / area, wb = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area, wc = 1 - wa - wb;
					if (wa < 0 || wb < 0 || wc < 0) continue;
					float z = wa * az + wb * bz + wc * cz;
					int at = y * big + x;
					if (z <= buffer[at]) continue;
					buffer[at] = z;
					pixels[at] = color;
				}
			}
		}
		using var large = new Bitmap(big, big, PixelFormat.Format32bppArgb);
		var data = large.LockBits(new Rectangle(0, 0, big, big), ImageLockMode.WriteOnly, large.PixelFormat);
		try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
		finally { large.UnlockBits(data); }
		var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
		using var g = Graphics.FromImage(result);
		g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
		g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
		g.DrawImage(large, new Rectangle(0, 0, size, size));
		return result;
	}
}
