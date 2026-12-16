using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class EntityAnimator : Animator
{
	public Entity Entity;

	public EntityAnimDef AnimDef;

	public float AnimTime;

	public float AnimElapsed;

	public Dictionary<string, float> AnimParams = new Dictionary<string, float>();

	public Vector3 StartPos;

	public Vector3 StartRot;

	public EntityAnimator(Entity ent, EntityAnimDef animDef)
	{
		Entity = ent;
		AnimDef = animDef;
		StartPos = ent.Position;
		StartRot = QuaternionExt.GetEulerAnglesDeg(ent.Orientation);
	}

	public override void Update(float elapsed)
	{
		base.Update(elapsed);
		Entity entity = Entity;
		if (entity == null)
		{
			return;
		}
		EntityAnimDef animDef = AnimDef;
		if (animDef == null)
		{
			return;
		}
		EntityAnimTrackDef rotation = animDef.Rotation;
		EntityAnimTrackDef position = animDef.Position;
		float duration = animDef.Duration;
		if (Playing)
		{
			AnimTime += elapsed;
			if (duration > 0f && AnimTime > duration)
			{
				if (animDef.Loop)
				{
					AnimTime %= duration;
				}
				else
				{
					AnimTime = MathF.Min(AnimTime, duration);
				}
			}
		}
		float timeDelta = ((duration > 0f) ? AnimTime : AnimElapsed);
		AnimElapsed = (Playing ? elapsed : 0f);
		AnimParams["t"] = AnimTime;
		AnimParams["elapsed"] = AnimElapsed;
		bool flag = false;
		if (rotation != null)
		{
			Vector3 e = EvalTrack(rotation, timeDelta);
			Quaternion q = entity.Orientation;
			if (rotation.Local)
			{
				q = QuaternionExt.CreateFromEulerAnglesDeg(((duration > 0f) ? StartRot : QuaternionExt.GetEulerAnglesDeg(in q)) + e);
			}
			else
			{
				Quaternion quaternion = QuaternionExt.CreateFromEulerAnglesDeg(in e);
				q = ((!(duration > 0f)) ? Quaternion.Normalize(quaternion * q) : quaternion);
			}
			if (q != entity.Orientation)
			{
				entity.SetOrientation(in q, updateBounds: false);
				flag = true;
			}
		}
		if (position != null)
		{
			Vector3 b = EvalTrack(position, timeDelta);
			Vector3 position2 = entity.Position;
			if (position.Local)
			{
				Quaternion orientation = entity.Orientation;
				position2 = ((duration > 0f) ? StartPos : position2) + orientation.Multiply(in b);
			}
			else if (duration > 0f)
			{
				position2 = b;
			}
			else
			{
				position2 += b;
			}
			if (position2 != entity.Position)
			{
				Vector3 velocity = (position2 - entity.Position) / MathF.Max(elapsed, 0.001f);
				entity.SetPosition(in position2, updateBounds: false);
				entity.Velocity = velocity;
				flag = true;
			}
		}
		if (flag)
		{
			entity.UpdateBounds();
		}
	}

	private Vector3 EvalTrack(EntityAnimTrackDef track, float timeDelta)
	{
		if (track == null)
		{
			return Vector3.Zero;
		}
		Vector3 zero = Vector3.Zero;
		zero.X = track.EvalX?.EvalFloat(AnimParams) ?? 0f;
		zero.Y = track.EvalY?.EvalFloat(AnimParams) ?? 0f;
		zero.Z = track.EvalZ?.EvalFloat(AnimParams) ?? 0f;
		return track.Velocity * timeDelta + track.Offset + zero;
	}
}
