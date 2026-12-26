using System.Numerics;
using YMM43D.Commons;
using YMM43D.Plugin.Deform;
using YukkuriMovieMaker.Commons;

namespace Curve3D
{
    internal sealed class Curve3DProcessor(Curve3DEffect effect, IGraphicsDevicesAndContext devices) : Deform3DProcessorBase<CurveConstants>(effect, devices)
    {
        private readonly Curve3DEffect effect = effect;

        protected override string ShaderName => "Curve";

        protected override bool IsUnlit => effect.IsUnlit;

        protected override SurfaceGloss GetGloss(in FrameContext time) => effect.GetGloss(time);

        protected override DeformGrid GetGrid(in FrameContext time) => DeformGrid.Create(effect.Segments, effect.Segments);

        protected override CurveConstants GetConstants(in FrameContext time) => new()
        {
            BendRadians = float.DegreesToRadians(effect.BendAngle.GetFloat(time)),
            TwistRadians = float.DegreesToRadians(effect.TwistAngle.GetFloat(time)),
            AxisRadians = float.DegreesToRadians(effect.AxisAngle.GetFloat(time)),
            Anchor = effect.Anchor.GetFloat(time) / 100f - 0.5f,
        };

        protected override Vector3 Bend(in CurveConstants constants, Vector3 local, Vector3 piece)
        {
            var turned = DeformMath.Turn(new Vector2(local.X, local.Y), -constants.AxisRadians);
            var p = new Vector3(turned.X - constants.Anchor, turned.Y, local.Z);

            if (MathF.Abs(constants.BendRadians) > 1e-4f)
            {
                var radius = 1f / constants.BendRadians;
                var angle = p.X * constants.BendRadians;

                p = new Vector3(radius * MathF.Sin(angle), p.Y, p.Z + radius * (1f - MathF.Cos(angle)));
            }

            if (MathF.Abs(constants.TwistRadians) > 1e-4f)
            {
                var twisted = DeformMath.Turn(new Vector2(p.X, p.Z), p.Y * constants.TwistRadians);

                p = new Vector3(twisted.X, p.Y, twisted.Y);
            }

            var back = DeformMath.Turn(new Vector2(p.X + constants.Anchor, p.Y), constants.AxisRadians);

            return new Vector3(back.X, back.Y, p.Z);
        }

        protected override DeformExtent GetExtent(in FrameContext time)
        {
            var bend = MathF.Abs(float.DegreesToRadians(effect.BendAngle.GetFloat(time)));
            var reach = bend > 1e-4f ? MathF.Min(2f / bend, 1.5f) : 0.75f;

            return new DeformExtent(reach, reach);
        }
    }
}
