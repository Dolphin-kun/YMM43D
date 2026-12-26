using System.Numerics;
using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    internal static class Parenting
    {
        private const int MaxDepth = 16;
        private const int Digits = 3;
        private const double Least = 5e-3;
        private const float Level = 1e-5f;

        public static IReadOnlyList<IVideoItem> Choices(Timeline timeline, IReadOnlyCollection<IItem> children)
            => [.. timeline.Items.OfType<IVideoItem>().Where(item => CanLead(item) && !IsUnder(timeline, item, children))];

        public static IVideoItem? ParentOf(Timeline timeline, IItem item)
            => item is ShapeItem { ShapeParameter: ShapeParameter3DBase { HasParent: true } shape } ? ItemLookup.Find(timeline, shape.ParentId, item) : null;

        public static void Attach(Timeline timeline, ShapeItem child, IVideoItem? parent, string bone)
        {
            if (child.ShapeParameter is not ShapeParameter3DBase shape)
                return;

            var fps = Math.Max(1, timeline.VideoInfo.FPS);
            var frame = FrameFor(timeline, child, parent ?? ParentOf(timeline, child));
            var groups = GroupLookup.Build(timeline, frame, fps);
            var before = groups.GetTransform(child);

            if (parent is not null && ItemLookup.IsShared(timeline.Items, parent))
                ItemLookup.Rename(timeline.Items, parent, ItemLookup.NewId());

            shape.ParentId = parent is null ? string.Empty : ItemLookup.IdOf(parent);
            shape.ParentBone = bone;

            if (Matrix4x4.Invert(groups.GetTransform(child), out var back))
                Keep(child, shape, FrameContext.ForItem(child, frame, fps), before * back);
        }

        public static void MoveToParent(Timeline timeline, ShapeItem child)
        {
            if (child.ShapeParameter is not ShapeParameter3DBase shape || ParentOf(timeline, child) is not { } parent)
                return;

            var fps = Math.Max(1, timeline.VideoInfo.FPS);
            var frame = FrameFor(timeline, child, parent);
            var time = FrameContext.ForItem(child, frame, fps);
            var shift = WorldScale.ToPixelOffset(SpotOf(shape, parent, FrameContext.ForItem(parent, frame, fps)) - PivotOf(child, shape, time));

            Move([child.X, child.Y, child.Z], time, 1f, pixels => pixels + shift);
        }

        public static (Vector3 From, Vector3 To)? LinkOf(Timeline timeline, in GroupLookup groups, IItem item, int frame, int fps)
        {
            if (item is not ShapeItem { ShapeParameter: ShapeParameter3DBase { HasParent: true } shape } child
                || ItemLookup.Find(ItemLookup.Alive(timeline.Items, frame), shape.ParentId, child) is not { } parent)
            {
                return null;
            }

            var toWorld = groups.GetTransform(child);
            var spot = SpotOf(shape, parent, FrameContext.ForItem(parent, frame, fps));

            return (Vector3.Transform(spot, toWorld), Vector3.Transform(PivotOf(child, shape, FrameContext.ForItem(child, frame, fps)), toWorld));
        }

        private static bool CanLead(IVideoItem item)
            => ItemLookup.IdOf(item).Length > 0 && item is not ShapeItem { ShapeParameter: ShapeParameter3DBase { IsPlaceable: false } };

        private static bool IsUnder(Timeline timeline, IVideoItem item, IReadOnlyCollection<IItem> above)
        {
            var at = item;

            for (var depth = 0; at is not null && depth <= MaxDepth; depth++)
            {
                if (above.Contains(at))
                    return true;

                at = ParentOf(timeline, at);
            }

            return false;
        }

        private static int FrameFor(Timeline timeline, ShapeItem child, IItem? parent)
        {
            var first = child.Frame;
            var last = child.Frame + child.Length - 1;

            if (parent is not null && parent.Frame <= last && parent.Frame + parent.Length - 1 >= first)
            {
                first = Math.Max(first, parent.Frame);
                last = Math.Min(last, parent.Frame + parent.Length - 1);
            }

            return Math.Clamp(timeline.CurrentFrame, first, last);
        }

        private static Vector3 SpotOf(ShapeParameter3DBase shape, IVideoItem parent, in FrameContext parentTime)
            => BoneSources.Of(parent)?.HeadOf(shape.ParentBone, parentTime) ?? Vector3.Zero;

        private static Vector3 PivotOf(ShapeItem child, ShapeParameter3DBase shape, in FrameContext time)
            => HeldBy(child, shape, time) + WorldScale.ToWorldPosition(child.X.GetFloat(time), child.Y.GetFloat(time), child.Z.GetFloat(time));

        private static Vector3 HeldBy(ShapeItem child, ShapeParameter3DBase shape, in FrameContext time)
            => Vector3.TransformNormal(shape.GetPivot(time) * (child.Zoom.GetFloat(time) / 100f), SpinOf(child, time));

        private static Matrix4x4 SpinOf(ShapeItem child, in FrameContext time) => Matrix4x4.CreateRotationZ(-float.DegreesToRadians(child.Rotation.GetFloat(time)));

        private static void Keep(ShapeItem child, ShapeParameter3DBase shape, in FrameContext time, Matrix4x4 move)
        {
            var ratio = MathF.Cbrt(MathF.Abs(move.GetDeterminant()));

            if (!float.IsNormal(ratio))
                return;

            var turn = Rotation3D.Of(move);
            var spin = SpinOf(child, time);
            var held = HeldBy(child, shape, time);

            Move([child.X, child.Y, child.Z], time, ratio, pixels => WorldScale.ToPixelOffset(Vector3.Transform(WorldScale.ToWorldPosition(pixels.X, pixels.Y, pixels.Z) + held, move) - held * ratio));
            Write(child.Zoom, PathOf(child.Zoom, time.Length).Select(value => value * ratio), time.Length);

            if (!IsLevel(turn) && shape is ISceneRotation3D rotation)
                Turn(rotation, time, spin * turn * Matrix4x4.Transpose(spin));
        }

        private static bool IsLevel(in Matrix4x4 turn)
            => MathF.Abs(turn.M12) + MathF.Abs(turn.M13) + MathF.Abs(turn.M23) < Level && turn.M11 > 0f && turn.M22 > 0f;

        private static void Move(Animation[] axes, in FrameContext time, float ratio, Func<Vector3, Vector3> map)
        {
            if (PointsOf(axes, time.Length) is { } points)
            {
                Write(axes, [.. points.Select(map)], time.Length);

                return;
            }

            var now = At(axes, time);
            var goal = map(now);

            for (var i = 0; i < axes.Length; i++)
            {
                var (from, to) = (now[i], goal[i]);

                Write(axes[i], PathOf(axes[i], time.Length).Select(value => to + (value - from) * ratio), time.Length);
            }
        }

        private static void Turn(ISceneRotation3D rotation, in FrameContext time, Matrix4x4 added)
        {
            Animation[] axes = [rotation.RotationX, rotation.RotationY, rotation.RotationZ];
            var goal = Turned(At(axes, time));

            if (PointsOf(axes, time.Length) is { } points)
            {
                var made = new Vector3[points.Length];

                for (var i = 0; i < points.Length; i++)
                    made[i] = Rotation3D.Nearest(Turned(points[i]), i > 0 ? made[i - 1] + points[i] - points[i - 1] : Vector3.Zero);

                Write(axes, made, time.Length);
            }

            var now = At(axes, time);
            var step = Rotation3D.Nearest(goal, now) - now;

            for (var i = 0; i < axes.Length; i++)
            {
                var more = step[i];

                Write(axes[i], PathOf(axes[i], time.Length).Select(value => value + more), time.Length);
            }

            Vector3 Turned(in Vector3 angles) => rotation.ToAngles(rotation.ToOrientation(angles.X, angles.Y, angles.Z) * added);
        }

        private static Vector3 At(Animation[] axes, in FrameContext time) => new(axes[0].GetFloat(time), axes[1].GetFloat(time), axes[2].GetFloat(time));

        private static Vector3[]? PointsOf(Animation[] axes, int length)
        {
            var paths = axes.Select(axis => PathOf(axis, length)).ToArray();
            var moving = Array.FindIndex(axes, IsMoving);

            if (moving < 0)
                return [new Vector3((float)paths[0][0], (float)paths[1][0], (float)paths[2][0])];

            var type = axes[moving].AnimationType;
            var count = paths[moving].Length;

            if (type is AnimationType.ランダム移動 || axes.Where(IsMoving).Any(axis => axis.AnimationType != type || axis.Values.Count != count))
                return null;

            return [.. Enumerable.Range(0, count).Select(i => new Vector3(ValueAt(0, i), ValueAt(1, i), ValueAt(2, i)))];

            float ValueAt(int axis, int i) => (float)paths[axis][IsMoving(axes[axis]) ? i : 0];
        }

        private static bool IsMoving(Animation animation) => animation.AnimationType is not AnimationType.なし;

        private static double[] PathOf(Animation animation, int length)
        {
            var values = animation.Values.Select(value => value.Value).ToArray();

            if (animation.AnimationType is AnimationType.移動量指定 && values.Length > 1)
                values[1] = values[0] + values[1] * length;

            return values;
        }

        private static void Write(Animation[] axes, Vector3[] points, int length)
        {
            var moving = Array.Find(axes, IsMoving);

            for (var i = 0; i < axes.Length; i++)
            {
                var axis = axes[i];
                var path = points.Select(point => (double)point[i]).ToArray();

                if (moving is not null && !IsMoving(axis) && path.Any(value => Math.Abs(value - path[0]) >= Least))
                    axis.CopyFrom(moving);

                Write(axis, IsMoving(axis) ? path : path.Take(1), length);
            }
        }

        private static void Write(Animation animation, IEnumerable<double> values, int length)
        {
            var path = values.ToArray();

            if (path.Zip(PathOf(animation, length)).All(pair => Math.Abs(pair.First - pair.Second) < Least))
                return;

            for (var i = 0; i < path.Length; i++)
                path[i] = Math.Clamp(Rounded(path[i]), animation.MinValue, animation.MaxValue);

            for (var i = 0; i < path.Length; i++)
                animation.Values[i].Value = animation.AnimationType is AnimationType.移動量指定 && i > 0 ? (path[i] - path[0]) / length : path[i];
        }

        private static double Rounded(double value)
        {
            var rounded = Math.Round(value, Digits);

            return rounded == 0d ? 0d : rounded;
        }
    }
}
