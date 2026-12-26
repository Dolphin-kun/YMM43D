using System.Numerics;

namespace YMM43D.PreviewTool.Posing
{
    internal readonly record struct BoneChange(int Bone, Matrix4x4? Turn, Vector3? Move)
    {
        public static BoneChange Turning(int bone, in Matrix4x4 turn) => new(bone, turn, null);

        public static BoneChange Moving(int bone, in Vector3 move) => new(bone, null, move);
    }
}
