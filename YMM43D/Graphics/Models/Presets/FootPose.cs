using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal readonly record struct FootPose(Vector3 Shift, float Pitch = 0f, float ToeBend = 0f);
}
