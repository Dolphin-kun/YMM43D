using System.Numerics;

namespace YMM43D.Commons
{
    public static class ImageProjection
    {
        public static Matrix3x2 TangentToImage(float pixelsPerTangent, in ScreenPlacement placement)
        {
            var toScreen = Matrix3x2.CreateScale(pixelsPerTangent, -pixelsPerTangent);

            return toScreen * placement.ToImageSpace();
        }

        public static Vector2 Project(Vector3 point, in Matrix4x4 view, in Matrix3x2 tangentToImage)
        {
            var seen = Vector3.Transform(point, view);

            return Vector2.Transform(new Vector2(seen.X, seen.Y) / MathF.Max(-seen.Z, SceneProjection.NearPlane), tangentToImage);
        }

        public static Matrix4x4 Compose(in Matrix3x2 tangentToImage, in RenderArea area)
        {
            var span = area.Span;
            var toNdc = Matrix3x2.CreateTranslation(-area.Origin)
                      * Matrix3x2.CreateScale(2f / span.X, -2f / span.Y)
                      * Matrix3x2.CreateTranslation(-1f, 1f);

            return SceneProjection.GetTangentProjection() * Lift(tangentToImage * toNdc);
        }

        private static Matrix4x4 Lift(in Matrix3x2 affine) => new(
            affine.M11, affine.M12, 0f, 0f,
            affine.M21, affine.M22, 0f, 0f,
            0f, 0f, 1f, 0f,
            affine.M31, affine.M32, 0f, 1f);
    }
}
