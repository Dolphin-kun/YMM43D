using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal readonly record struct ArmPose(Quaternion Upper, Quaternion Lower, Quaternion Hand, float Curl)
    {
        private static readonly Matrix4x4 hanging = Limb.Frame(-Vector3.UnitY, Vector3.UnitZ);

        public static ArmPose Swing(float forward, float outward, float twist, float bend, float roll = 0f, float flex = 0f, float aside = 0f, float curl = 18f, float open = 0f)
        {
            var upper = hanging * Limb.Turn(Vector3.UnitY, -twist) * Limb.Turn(Vector3.UnitX, -forward) * Limb.Turn(Vector3.UnitZ, outward) * Limb.Turn(Vector3.UnitY, open);
            var lower = Limb.Turn(Vector3.UnitZ, bend) * upper;
            var hand = Limb.Turn(Vector3.UnitZ, aside) * Limb.Turn(Vector3.UnitY, -flex) * Limb.Turn(Vector3.UnitX, roll) * lower;

            return Of(upper, lower, hand, curl);
        }

        public static ArmPose Of(in Matrix4x4 upper, in Matrix4x4 lower, in Matrix4x4 hand, float curl)
            => new(Quaternion.CreateFromRotationMatrix(upper), Quaternion.CreateFromRotationMatrix(lower), Quaternion.CreateFromRotationMatrix(hand), curl);

        public static ArmPose Blend(in ArmPose from, in ArmPose onto, float amount) => new(
            Quaternion.Slerp(from.Upper, onto.Upper, amount),
            Quaternion.Slerp(from.Lower, onto.Lower, amount),
            Quaternion.Slerp(from.Hand, onto.Hand, amount),
            float.Lerp(from.Curl, onto.Curl, amount));
    }
}
