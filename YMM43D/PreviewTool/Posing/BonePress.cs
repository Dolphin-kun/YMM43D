using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.PreviewTool.Posing
{
    internal readonly record struct BonePress(Vector2 At, GizmoHandle Handle, TransformGizmo? Gizmo, bool Chose, bool IsMoved = false);
}
