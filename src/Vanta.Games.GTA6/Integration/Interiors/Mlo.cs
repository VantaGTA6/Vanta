#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Interiors;

/// <summary>An entity of an interior: base (listed by the archetype, maybe in a room or a portal) or member of an entity set.</summary>
public sealed class MloEntity
{
	/// <summary>Index of the CEntityDef among all entity objects of the file (the order map tools use).</summary>
	public int FileIndex { get; init; }
	public uint Archetype { get; init; }
	public ulong AssetId { get; init; }
	/// <summary>Interior-local, Z-up, metres.</summary>
	public Vector3 Position { get; init; }
	/// <summary>Interior-local rotation (the stored quaternion is the inverse; this is already turned around).</summary>
	public Quaternion Rotation { get; init; }
	public uint Flags { get; init; }
	/// <summary>Room index (0 = limbo, the outside); -1 when no room lists it.</summary>
	public int Room { get; set; } = -1;
	/// <summary>Portal index for doors and glass attached to a portal; -1 otherwise.</summary>
	public int Portal { get; set; } = -1;
	/// <summary>Entity set index; -1 for base entities.</summary>
	public int EntitySet { get; init; } = -1;
	/// <summary>The passes of the picture that leave this object out, and the only ones that draw it (0 = no such limit).</summary>
	public ushort LeftOutOf { get; init; }
	public ushort OnlyIn { get; init; }
	/// <summary>The pass one looks at; the others are shadows, reflections, mirrors and bounced light.</summary>
	public const ushort MainPass = 64;
	/// <summary>A simple copy of a room for shadows, reflections and bounced light, which the game's camera never shows.</summary>
	public bool Unseen => (LeftOutOf & MainPass) != 0 || (OnlyIn != 0 && (OnlyIn & MainPass) == 0);
}

public sealed class MloRoom
{
	public int Index { get; init; }
	public uint NameHash { get; init; }
	public string Name { get; init; } = "";
	public Vector3 BoundsMin { get; init; }
	public Vector3 BoundsMax { get; init; }
	public float Blend { get; init; }
	public uint Timecycle { get; init; }
	public uint SecondaryTimecycle { get; init; }
	public uint Flags { get; init; }
	public int PortalCount { get; init; }
	public int FloorId { get; init; }
	public int ExteriorVisibilityDepth { get; init; }
	/// <summary>Indices into <see cref="MloArchetype.Entities"/>.</summary>
	public int[] Entities { get; init; } = Array.Empty<int>();
	public bool IsLimbo => Index == 0;
}

public sealed class MloPortal
{
	public int Index { get; init; }
	public ulong Id { get; init; }
	public int RoomFrom { get; init; }
	public int RoomTo { get; init; }
	public uint Flags { get; init; }
	public uint MirrorPriority { get; init; }
	public uint Opacity { get; init; }
	public uint AudioOcclusion { get; init; }
	/// <summary>Interior-local polygon, usually a quad.</summary>
	public Vector3[] Corners { get; init; } = Array.Empty<Vector3>();
	/// <summary>Indices into <see cref="MloArchetype.Entities"/> (doors, glass).</summary>
	public int[] Entities { get; init; } = Array.Empty<int>();
	public bool IsMirror => (Flags & 2) != 0;
	public bool LeadsOutside => RoomFrom == 0 || RoomTo == 0;
}

public sealed class MloEntitySet
{
	public int Index { get; init; }
	public uint NameHash { get; init; }
	public string Name { get; init; } = "";
	/// <summary>Indices into <see cref="MloArchetype.Entities"/>.</summary>
	public int[] Entities { get; init; } = Array.Empty<int>();
}

/// <summary>An interior (CMloArchetypeDef): rooms, portals, entity sets and every entity with the room it belongs to.</summary>
public sealed class MloArchetype
{
	public uint NameHash { get; init; }
	public string Name { get; init; } = "";
	public uint MloFlags { get; init; }
	public Vector3 BoundsMin { get; init; }
	public Vector3 BoundsMax { get; init; }
	public List<MloEntity> Entities { get; } = new();
	public List<MloRoom> Rooms { get; } = new();
	public List<MloPortal> Portals { get; } = new();
	public List<MloEntitySet> EntitySets { get; } = new();
	/// <summary>Number of base entities: they come first in <see cref="Entities"/>; entity-set members follow.</summary>
	public int BaseEntityCount { get; set; }

	public override string ToString() => $"{Name}: {Rooms.Count} rooms, {Portals.Count} portals, {EntitySets.Count} entity sets, {Entities.Count} entities";
}

/// <summary>
/// Reads interiors from a self-describing meta resource (type 0x7a). Member offsets come from the file's own struct
/// table, looked up by hash. Arrays are a pointer and a 16-bit count; vec3 array elements are 16 bytes.
/// </summary>
public static class MloDecoder
{
	public const uint ArchetypeStruct = 0x10506455, RoomStruct = 0x0b1811f1, PortalStruct = 0x995072ca, EntitySetStruct = 0xd6a799f9,
		EntityStruct = 0xce501483, InstanceStruct = 0x09cc28be;

	const uint Name = 0xe6e17f14, BbMin = 0xd9ef8236, BbMax = 0xe78aa618, MloFlags = 0xd607de68,
		Entities = 0xccab9307, Rooms = 0xcd20d7a8, Portals = 0x89f7e992, EntitySets = 0x45bcb930,
		Blend = 0xea73a60b, Timecycle = 0xa261e0a9, Timecycle2 = 0xc208509c, Flags = 0x67d26872, PortalCount = 0x41e225b3,
		FloorId = 0x8264e631, ExtVisDepth = 0x20f3d23e, Attached = 0x8e05312c,
		PortalId = 0x1b60404d, RoomFrom = 0xf470d2fd, RoomTo = 0x9b649621, MirrorPriority = 0x46a92719, Opacity = 0xd9394f28,
		AudioOcclusion = 0x4131e934, Corners = 0x4f42aeb3, Locations = 0xddfc2211,
		EntPosition = 0x01166164, EntRotation = 0x77dd4010, EntArchetype = 0xa023a02c, EntAsset = 0xc8a7b90a,
		EntLeftOut = 0xd66fe9a8, EntOnly = 0xb8930b1e;

	/// <summary>True when the resource defines the interior archetype struct and holds at least one.</summary>
	public static bool HasMlo(Meta7a meta) => meta.Structs.ContainsKey(ArchetypeStruct) && meta.Objects(ArchetypeStruct).Count > 0;

	public static List<MloArchetype> Decode(Meta7a meta)
	{
		var result = new List<MloArchetype>();
		if (!meta.Structs.ContainsKey(ArchetypeStruct)) return result;
		var r = meta.Raw;
		var entityObjects = meta.Objects(EntityStruct);
		var fileIndex = new Dictionary<int, int>();
		for (int i = 0; i < entityObjects.Count; i++) fileIndex[entityObjects[i]] = i;

		int Off(uint st, uint member) =>
			meta.Structs.TryGetValue(st, out var sd) && sd.Members.FirstOrDefault(m => m.Hash == member) is { } mm ? (int)mm.Off : -1;
		int Size(uint st) => meta.Structs.TryGetValue(st, out var sd) ? (int)sd.Size : 0;
		Vector3 V3(int p) => new(r.F32(p), r.F32(p + 4), r.F32(p + 8));
		uint U32(int o, uint st, uint m) => Off(st, m) is var x and >= 0 ? r.U32(o + x) : 0;
		ushort U16(int o, uint m) => Off(EntityStruct, m) is var x and >= 0 ? r.U16(o + x) : (ushort)0;
		float F32(int o, uint st, uint m) => Off(st, m) is var x and >= 0 ? r.F32(o + x) : 0;
		Vector3 Vec(int o, uint st, uint m) => Off(st, m) is var x and >= 0 ? V3(o + x) : Vector3.Zero;
		(int Base, int Count) Arr(int o, uint st, uint m)
		{
			int x = Off(st, m);
			if (x < 0) return (0, 0);
			int n = r.U16(o + x + 8);
			return n > 0 && meta.Pointer(r.U64(o + x)) is int b ? (b, Math.Min(n, 100_000)) : (0, 0);
		}
		uint[] U32Arr(int o, uint st, uint m)
		{
			var (b, n) = Arr(o, st, m);
			var v = new uint[n];
			for (int i = 0; i < n; i++) v[i] = r.U32(b + 4 * i);
			return v;
		}

		MloEntity ReadEntity(int eo, int set)
		{
			var q = Off(EntityStruct, EntRotation) is var ro and >= 0 ? new Quaternion(r.F32(eo + ro), r.F32(eo + ro + 4), r.F32(eo + ro + 8), r.F32(eo + ro + 12)) : Quaternion.Identity;
			float len = q.LengthSquared();
			q = float.IsFinite(len) && len > 1e-6f ? Quaternion.Conjugate(Quaternion.Normalize(q)) : Quaternion.Identity;
			int ao = Off(EntityStruct, EntAsset);
			return new MloEntity
			{
				FileIndex = fileIndex.TryGetValue(eo, out int fi) ? fi : -1,
				Archetype = U32(eo, EntityStruct, EntArchetype),
				AssetId = ao >= 0 ? r.U64(eo + ao) : 0,
				Position = Vec(eo, EntityStruct, EntPosition),
				Rotation = q,
				Flags = U32(eo, EntityStruct, Flags),
				EntitySet = set,
				LeftOutOf = U16(eo, EntLeftOut),
				OnlyIn = U16(eo, EntOnly),
			};
		}

		List<MloEntity> PointerEntities(int o, uint st, int set)
		{
			var (b, n) = Arr(o, st, Entities);
			var list = new List<MloEntity>(n);
			for (int i = 0; i < n; i++)
			{
				if (meta.Pointer(r.U64(b + 8 * i)) is not int eo) { list.Add(new MloEntity { FileIndex = -1, EntitySet = set }); continue; }
				list.Add(ReadEntity(eo, set));
			}
			return list;
		}

		foreach (int o in meta.Objects(ArchetypeStruct))
		{
			uint nameHash = U32(o, ArchetypeStruct, Name);
			var mlo = new MloArchetype
			{
				NameHash = nameHash,
				Name = Meta7a.LookupName(nameHash) ?? nameHash.ToString("x8"),
				MloFlags = U32(o, ArchetypeStruct, MloFlags),
				BoundsMin = Vec(o, ArchetypeStruct, BbMin),
				BoundsMax = Vec(o, ArchetypeStruct, BbMax),
			};
			mlo.Entities.AddRange(PointerEntities(o, ArchetypeStruct, -1));
			mlo.BaseEntityCount = mlo.Entities.Count;

			var (rb, rn) = Arr(o, ArchetypeStruct, Rooms);
			int rs = Size(RoomStruct);
			for (int k = 0; k < rn && rs > 0; k++)
			{
				int ro = rb + k * rs;
				uint rh = U32(ro, RoomStruct, Name);
				var attached = U32Arr(ro, RoomStruct, Attached).Where(i => i < mlo.BaseEntityCount).Select(i => (int)i).ToArray();
				foreach (int i in attached) if (mlo.Entities[i].Room < 0) mlo.Entities[i].Room = k;
				mlo.Rooms.Add(new MloRoom
				{
					Index = k,
					NameHash = rh,
					Name = Meta7a.LookupName(rh) ?? (k == 0 ? "limbo" : rh.ToString("x8")),
					BoundsMin = Vec(ro, RoomStruct, BbMin),
					BoundsMax = Vec(ro, RoomStruct, BbMax),
					Blend = F32(ro, RoomStruct, Blend),
					Timecycle = U32(ro, RoomStruct, Timecycle),
					SecondaryTimecycle = U32(ro, RoomStruct, Timecycle2),
					Flags = U32(ro, RoomStruct, Flags),
					PortalCount = (int)U32(ro, RoomStruct, PortalCount),
					FloorId = (int)U32(ro, RoomStruct, FloorId),
					ExteriorVisibilityDepth = (int)U32(ro, RoomStruct, ExtVisDepth),
					Entities = attached,
				});
			}

			var (pb, pn) = Arr(o, ArchetypeStruct, Portals);
			int ps = Size(PortalStruct);
			for (int k = 0; k < pn && ps > 0; k++)
			{
				int po = pb + k * ps;
				var (cb, cn) = Arr(po, PortalStruct, Corners);
				var corners = new Vector3[cn];
				for (int i = 0; i < cn; i++) corners[i] = V3(cb + 16 * i);
				var attached = U32Arr(po, PortalStruct, Attached).Where(i => i < mlo.BaseEntityCount).Select(i => (int)i).ToArray();
				foreach (int i in attached) if (mlo.Entities[i].Portal < 0) mlo.Entities[i].Portal = k;
				int idOff = Off(PortalStruct, PortalId);
				mlo.Portals.Add(new MloPortal
				{
					Index = k,
					Id = idOff >= 0 ? r.U64(po + idOff) : 0,
					RoomFrom = (int)U32(po, PortalStruct, RoomFrom),
					RoomTo = (int)U32(po, PortalStruct, RoomTo),
					Flags = U32(po, PortalStruct, Flags),
					MirrorPriority = U32(po, PortalStruct, MirrorPriority),
					Opacity = U32(po, PortalStruct, Opacity),
					AudioOcclusion = U32(po, PortalStruct, AudioOcclusion),
					Corners = corners,
					Entities = attached,
				});
			}
			// Portal entities (doors, glass) belong to the room the portal leads into when no room lists them.
			foreach (var p in mlo.Portals)
				foreach (int i in p.Entities)
					if (mlo.Entities[i].Room < 0) mlo.Entities[i].Room = p.RoomFrom != 0 ? p.RoomFrom : p.RoomTo;

			var (sb, sn) = Arr(o, ArchetypeStruct, EntitySets);
			int ss = Size(EntitySetStruct);
			for (int k = 0; k < sn && ss > 0; k++)
			{
				int so = sb + k * ss;
				uint sh = U32(so, EntitySetStruct, Name);
				var members = PointerEntities(so, EntitySetStruct, k);
				var locations = U32Arr(so, EntitySetStruct, Locations);
				int first = mlo.Entities.Count;
				for (int i = 0; i < members.Count; i++)
					if (i < locations.Length && locations[i] < (uint)Math.Max(1, mlo.Rooms.Count)) members[i].Room = (int)locations[i];
				mlo.Entities.AddRange(members);
				mlo.EntitySets.Add(new MloEntitySet
				{
					Index = k,
					NameHash = sh,
					Name = Meta7a.LookupName(sh) ?? sh.ToString("x8"),
					Entities = Enumerable.Range(first, members.Count).ToArray(),
				});
			}
			result.Add(mlo);
		}
		return result;
	}

	/// <summary>Interior-local point to world: position + rotation applied to the local point (interior instances store the quaternion as is).</summary>
	public static Vector3 ToWorld(Vector3 local, Vector3 instancePosition, Quaternion instanceRotation) =>
		instancePosition + Vector3.Transform(local, instanceRotation);
}
