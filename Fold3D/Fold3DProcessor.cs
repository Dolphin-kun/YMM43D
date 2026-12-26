using System.Numerics;
using YMM43D.Commons;
using YMM43D.Plugin.Deform;
using YukkuriMovieMaker.Commons;

namespace Fold3D
{
    internal sealed class Fold3DProcessor(Fold3DEffect effect, IGraphicsDevicesAndContext devices) : Deform3DProcessorBase<FoldConstants>(effect, devices)
    {
        private const int SegmentsPerFold = 4;

        private readonly Fold3DEffect effect = effect;

        protected override string ShaderName => "Fold";

        protected override bool IsUnlit => effect.IsUnlit;

        protected override SurfaceGloss GetGloss(in FrameContext time) => effect.GetGloss(time);

        protected override DeformGrid GetGrid(in FrameContext time)
        {
            var along = effect.Count * SegmentsPerFold;

            return DeformGrid.Create(along, along);
        }

        protected override FoldConstants GetConstants(in FrameContext time) => new()
        {
            HalfAngle = float.DegreesToRadians(effect.Angle.GetFloat(time)) / 2f,
            Count = effect.Count,
            AxisRadians = float.DegreesToRadians(effect.AxisAngle.GetFloat(time)),
        };

        protected override Vector3 Bend(in FoldConstants constants, Vector3 local, Vector3 piece)
        {
            var p = DeformMath.Turn(new Vector2(local.X, local.Y), -constants.AxisRadians);
            var count = MathF.Max(constants.Count, 1f);
            var span = 1f / count;
            var run = span * MathF.Cos(constants.HalfAngle);
            var rise = span * MathF.Sin(constants.HalfAngle);
            var along = (p.X + 0.5f) * count;
            var index = MathF.Floor(MathF.Min(along, count - 1e-4f));
            var within = along - index;
            var up = index % 2f < 1f;
            var x = (index + within) * run - count * run * 0.5f;
            var z = (up ? 0f : rise) + (up ? 1f : -1f) * within * rise - rise * 0.5f;
            var back = DeformMath.Turn(new Vector2(x, p.Y), constants.AxisRadians);

            return new Vector3(back.X, back.Y, local.Z + z);
        }

        protected override DeformExtent GetExtent(in FrameContext time)
        {
            var rise = MathF.Sin(float.DegreesToRadians(effect.Angle.GetFloat(time)) / 2f) / MathF.Max(effect.Count, 1);

            return new DeformExtent(0f, rise);
        }
    }
}
