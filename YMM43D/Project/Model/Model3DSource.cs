using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Graphics.Models;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Project.Model
{
    internal sealed class Model3DSource(IGraphicsDevicesAndContext devices, Model3DParameter parameter)
        : Shape3DSourceBase(devices), I3DVolumeSource, I3DInstancing
    {
        private readonly Model3DParameter parameter = parameter;
        private readonly ModelPainter painter = new();

        private Volume? volume;

        public override void Draw(in Render3DContext render, DrawContext3D item)
            => painter.Draw(render, item, parameter);

        public bool TryGetVolume(in FrameContext itemTime, out SurfaceGeometry geometry, out Matrix4x4 local)
        {
            geometry = new SurfaceGeometry([], [], [], 0);
            local = Matrix4x4.Identity;

            if (parameter.Model is not { } model || model.Indices.Length < 3)
                return false;

            var skin = model.HasBones && parameter.GetPose(model, itemTime) is { } pose ? ModelPose.Skin(model, pose) : null;

            if (Volatile.Read(ref volume) is not { } found || !found.Matches(model, skin))
                Volatile.Write(ref volume, found = new Volume(model, skin, Build(model, skin)));

            geometry = found.Geometry;
            local = parameter.GetLocalMatrix(model, itemTime);

            return true;
        }

        private static SurfaceGeometry Build(ModelData model, Matrix4x4[]? skin)
        {
            var source = model.Vertices;
            var vertices = new Vector3[source.Length];
            var normals = new Vector3[source.Length];

            for (var i = 0; i < source.Length; i++)
            {
                vertices[i] = skin is null ? source[i].Position : ModelData.Place(source[i].Position, model.Influences[i], skin);
                normals[i] = source[i].Normal;
            }

            var indices = model.Indices;
            var faces = new SurfaceFace[indices.Length / 3];

            for (var f = 0; f < faces.Length; f++)
                faces[f] = new SurfaceFace([(int)indices[f * 3], (int)indices[f * 3 + 1], (int)indices[f * 3 + 2]], 0, false);

            return new SurfaceGeometry(vertices, normals, faces, 1);
        }

        protected override WorldBounds GetWorldBounds(in FrameContext itemTime)
        {
            if (parameter.Model is not { } model)
                return WorldBounds.Empty;

            var bounds = model.HasBones && parameter.GetPose(model, itemTime) is { } pose
                ? model.PosedBounds(ModelPose.Skin(model, pose))
                : model.Bounds;

            return bounds.Transform(parameter.GetLocalMatrix(model, itemTime));
        }

        public override void Dispose()
        {
            painter.Dispose();
            base.Dispose();
        }

        private sealed record Volume(ModelData Model, Matrix4x4[]? Skin, SurfaceGeometry Geometry)
        {
            public bool Matches(ModelData model, Matrix4x4[]? skin)
                => ReferenceEquals(Model, model) && (Skin is null ? skin is null : skin is not null && Skin.AsSpan().SequenceEqual(skin));
        }
    }
}
