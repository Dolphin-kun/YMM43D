using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.PreviewTool
{
    internal sealed class AxisLock
    {
        private const int Fixed = 3;

        private static readonly string[] Names = ["X", "Y", "Z"];

        private Matrix4x4 facing = Matrix4x4.Identity;
        private Vector3 fixedAxis;
        private string fixedName = string.Empty;
        private int index = -1;
        private bool isPlane;
        private bool isLocal;

        public bool IsOn => index >= 0;

        public Vector3 Direction => Of(index);

        public Matrix4x4 Space => isLocal ? facing : Matrix4x4.Identity;

        public void Begin(in Matrix4x4 local)
        {
            facing = local;
            index = -1;
            isPlane = false;
            isLocal = false;
        }

        public void Fix(in Vector3 direction, string name)
        {
            if (direction.LengthSquared() < 1e-12f)
                return;

            fixedAxis = Vector3.Normalize(direction);
            fixedName = name;
            index = Fixed;
            isPlane = false;
            isLocal = false;
        }

        public void Press(int wanted, bool asPlane)
        {
            if (index != wanted || isPlane != asPlane)
            {
                index = wanted;
                isPlane = asPlane;
                isLocal = false;
            }
            else if (isLocal)
            {
                index = -1;
                isLocal = false;
            }
            else
            {
                isLocal = true;
            }
        }

        public Vector3 Shift(in ViewSnapshot view, in Vector2 from, in Vector2 to, in Vector3 pivot)
        {
            if (view.Ray(from) is not { } first || view.Ray(to) is not { } last)
                return Vector3.Zero;

            if (IsOn && !isPlane)
            {
                return TransformGizmo.ClosestOnAxis(first, pivot, Direction) is { } begun && TransformGizmo.ClosestOnAxis(last, pivot, Direction) is { } ended
                    ? Direction * (ended - begun)
                    : Vector3.Zero;
            }

            var normal = IsOn ? Direction : -view.Forward;

            return first.IntersectPlane(pivot, normal) is { } start && last.IntersectPlane(pivot, normal) is { } end ? end - start : Vector3.Zero;
        }

        public Vector3 Typed(float pixels)
        {
            var along = !IsOn ? 0 : isPlane ? (index + 1) % 3 : index;
            var sign = !isLocal && along == 1 ? -1f : 1f;

            return Of(along) * WorldScale.ToWorld(pixels) * sign;
        }

        public Vector3 Constrain(in Vector3 shift)
        {
            if (!IsOn)
                return shift;

            var along = Direction * Vector3.Dot(shift, Direction);

            return isPlane ? shift - along : along;
        }

        public Vector3 Stretched(float ratio)
        {
            if (!IsOn)
                return new Vector3(ratio);

            var along = index switch
            {
                0 => Vector3.UnitX,
                1 => Vector3.UnitY,
                _ => Vector3.UnitZ,
            };

            return isPlane ? Vector3.One * ratio + along * (1f - ratio) : Vector3.One + along * (ratio - 1f);
        }

        public IEnumerable<(Vector3 Direction, int Axis)> Guides(bool turns)
        {
            if (!IsOn)
                yield break;

            if (!isPlane || turns)
            {
                yield return (Direction, index);
                yield break;
            }

            for (var i = 0; i < 3; i++)
            {
                if (i != index)
                    yield return (Of(i), i);
            }
        }

        public string Text(bool turns)
        {
            if (!IsOn)
                return string.Empty;

            if (index == Fixed)
                return $"（{fixedName}）";

            var space = isLocal ? "ローカル" : "グローバル";

            return isPlane && !turns ? $"（{Names[index]} 以外の面・{space}）" : $"（{Names[index]} 軸・{space}）";
        }

        private Vector3 Of(int axis)
        {
            if (axis == Fixed)
                return fixedAxis;

            var unit = axis switch
            {
                0 => Vector3.UnitX,
                1 => Vector3.UnitY,
                _ => Vector3.UnitZ,
            };

            return isLocal ? Vector3.Normalize(Vector3.TransformNormal(unit, facing)) : unit;
        }
    }
}
