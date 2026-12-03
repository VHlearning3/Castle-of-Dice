using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The pirate's cannon shot as plain maths (2026-12-03), so it can be tested: a ball leaves the muzzle at a
    /// world yaw and an elevation and falls under gravity until it reaches the target's height. The aim decides
    /// the attack DC: within 1.5 m of the sea wall's centre DC 8, within 4 m DC 14, anything else a sure miss.
    /// </summary>
    public static class CannonBallistics
    {
        public const float Gravity = 9.81f;

        /// <summary>Impact this close to the target is "spot on".</summary>
        public const float SpotOnRadius = 1.5f;

        /// <summary>Impact this close to the target is "close".</summary>
        public const float CloseRadius = 4f;

        public const int SpotOnDc = 8;
        public const int CloseDc = 14;

        /// <summary>DC value meaning "no roll, the ball misses".</summary>
        public const int SureMiss = -1;

        /// <summary>Unit launch direction for a world yaw (degrees, clockwise from +Z) and an elevation (degrees up).</summary>
        public static Vector3 LaunchDirection(float worldYaw, float elevation)
        {
            return Quaternion.Euler(-elevation, worldYaw, 0f) * Vector3.forward;
        }

        /// <summary>Position of the ball <paramref name="t"/> seconds after leaving <paramref name="muzzle"/>.</summary>
        public static Vector3 PositionAt(Vector3 muzzle, Vector3 velocity, float t, float gravity = Gravity)
        {
            return muzzle + velocity * t + Vector3.down * (0.5f * gravity * t * t);
        }

        /// <summary>
        /// Time for the ball to come down to height <paramref name="planeY"/> (the later root). False when it never
        /// reaches that height.
        /// </summary>
        public static bool FlightTime(Vector3 muzzle, Vector3 velocity, float planeY, out float time, float gravity = Gravity)
        {
            float disc = velocity.y * velocity.y + 2f * gravity * (muzzle.y - planeY);
            if (disc < 0f || gravity <= 0f)
            {
                time = 0f;
                return false;
            }
            time = (velocity.y + Mathf.Sqrt(disc)) / gravity;
            return time > 0f;
        }

        /// <summary>
        /// Where the ball lands on the horizontal plane at <paramref name="planeY"/>. When it cannot reach that
        /// height it drops at the muzzle (a dud).
        /// </summary>
        public static Vector3 Impact(Vector3 muzzle, float worldYaw, float elevation, float speed, float planeY, float gravity = Gravity)
        {
            Vector3 velocity = LaunchDirection(worldYaw, elevation) * speed;
            if (!FlightTime(muzzle, velocity, planeY, out float t, gravity)) return new Vector3(muzzle.x, planeY, muzzle.z);
            Vector3 p = PositionAt(muzzle, velocity, t, gravity);
            p.y = planeY;
            return p;
        }

        /// <summary>
        /// Muzzle speed that puts the ball on <paramref name="target"/> at <paramref name="elevation"/> degrees,
        /// or -1 when that elevation cannot reach it.
        /// </summary>
        public static float SpeedFor(Vector3 muzzle, Vector3 target, float elevation, float gravity = Gravity)
        {
            float d = FlatDistance(muzzle, target);
            float h = target.y - muzzle.y;
            float e = elevation * Mathf.Deg2Rad;
            float cos = Mathf.Cos(e);
            float denom = 2f * cos * cos * (d * Mathf.Tan(e) - h);
            if (d < 0.01f || denom <= 0f) return -1f;
            return Mathf.Sqrt(gravity * d * d / denom);
        }

        /// <summary>World yaw (degrees, clockwise from +Z) from one point to another.</summary>
        public static float YawTo(Vector3 from, Vector3 to)
        {
            return Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        }

        /// <summary>Ground distance (height ignored).</summary>
        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Attack DC for an impact <paramref name="miss"/> metres from the target; <see cref="SureMiss"/> when too far.</summary>
        public static int DcForAim(float miss)
        {
            if (miss <= SpotOnRadius) return SpotOnDc;
            if (miss <= CloseRadius) return CloseDc;
            return SureMiss;
        }

        /// <summary>The spotter's call for a shot that falls off target: "Long!", "Short!" or "Wide!".</summary>
        public static string MissCall(Vector3 cannon, Vector3 target, Vector3 impact)
        {
            Vector3 dir = target - cannon;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return "Wide!";
            dir.Normalize();
            Vector3 off = impact - target;
            off.y = 0f;
            float along = Vector3.Dot(off, dir);
            float across = Mathf.Abs(dir.x * off.z - dir.z * off.x);
            if (across > Mathf.Abs(along)) return "Wide!";
            return along > 0f ? "Long!" : "Short!";
        }
    }
}
