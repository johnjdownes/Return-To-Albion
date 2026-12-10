using System;
using Godot;

namespace Refii.Core;

public static class Engine_FreeCamera
{
    public static Transform3D Step(ref Vector3 position, ref float yaw, ref float pitch,
        Vector3 movement, Vector2 turn, Vector2 mouse, float seconds, float speed, float roll = 0)
    {
        seconds = float.IsFinite(seconds) ? Math.Clamp(seconds, 0, 0.05f) : 0;
        yaw -= turn.X * seconds * 1.8f + mouse.X * 0.0025f;
        pitch = Math.Clamp(pitch - turn.Y * seconds * 1.8f - mouse.Y * 0.0025f, -1.55f, 1.55f);
        Basis basis = Basis.FromEuler(new Vector3(pitch, yaw, roll));
        if (movement.LengthSquared() > 1) movement = movement.Normalized();
        position += (basis.X * movement.X + Vector3.Up * movement.Y + basis.Z * movement.Z) * speed * seconds;
        return new Transform3D(basis, position);
    }

    /// <summary>
    /// The yaw and pitch of a camera at <paramref name="from"/> looking at <paramref name="at"/>, in
    /// <see cref="Step"/>'s terms (a camera looks down its basis's -Z).
    /// </summary>
    public static (float Yaw, float Pitch) AnglesFacing(Vector3 from, Vector3 at)
    {
        Vector3 back = from - at;
        if (back.LengthSquared() < 1e-8f)
            return (0, 0);
        back = back.Normalized();
        return (MathF.Atan2(back.X, back.Z), Math.Clamp(-MathF.Asin(Math.Clamp(back.Y, -1f, 1f)), -1.55f, 1.55f));
    }

    /// <summary>
    /// One frame of a camera orbiting <paramref name="pivot"/>: the sticks and mouse turn it round
    /// the pivot as <see cref="Step"/> turns a free camera, <paramref name="zoom"/> (forward
    /// negative) brings it in or out, and it always looks at the pivot.
    /// </summary>
    public static Transform3D Orbit(Vector3 pivot, ref float yaw, ref float pitch, ref float distance,
        Vector2 turn, Vector2 mouse, float zoom, float seconds, float speed, float roll = 0)
    {
        seconds = float.IsFinite(seconds) ? Math.Clamp(seconds, 0, 0.05f) : 0;
        yaw -= turn.X * seconds * 1.8f + mouse.X * 0.0025f;
        pitch = Math.Clamp(pitch - turn.Y * seconds * 1.8f - mouse.Y * 0.0025f, -1.55f, 1.55f);
        distance = Math.Clamp(distance + zoom * speed * seconds, MinOrbit, MaxOrbit);
        Basis basis = Basis.FromEuler(new Vector3(pitch, yaw, roll));
        return new Transform3D(basis, pivot + basis.Z * distance);
    }

    /// <summary>How near and how far an orbiting camera may be from its pivot, in metres.</summary>
    public const float MinOrbit = 0.6f, MaxOrbit = 40f;
}
