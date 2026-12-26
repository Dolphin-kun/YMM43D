using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal readonly record struct Posture(
        Vector3 Shift,
        Vector3 Hips,
        Vector3 Chest,
        Vector3 Head,
        ArmPose LeftArm,
        ArmPose RightArm,
        FootPose LeftFoot,
        FootPose RightFoot);
}
