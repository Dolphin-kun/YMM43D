using System.Numerics;
using Vortice.Direct3D11;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;
using YMM43D.Graphics.Models;
using YMM43D.Player;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace Scatter3D
{
    internal sealed class Scatter3DProcessor(Scatter3DEffect effect, IGraphicsDevicesAndContext devices) : VideoEffect3DProcessorBase(effect, devices)
    {
        private readonly Scatter3DEffect effect = effect;
        private readonly ScatterSurface surface = new();
        private readonly DeviceResourceCache<Resources> resources = new(device => new Resources(device));

        private I3DProvider? solidSource;
        private ScatterSpots? spots;
        private Placed? placed;

        public override bool ScalesToInputSize => false;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override void OnUpdating(EffectDescription effectDescription)
        {
            solidSource = Live3D.KeepLast(GroupMemberSolid ?? FindSolidSource(effectDescription), solidSource);
            surface.Update(effectDescription, effect.SurfaceId, effect.Count, effect.Seed, Devices);
            Volatile.Write(ref spots, surface.Spots);
        }

        protected override bool UsesInput(EffectDescription effectDescription) => FindSolidSource(effectDescription) is null;

        private I3DProvider? FindSolidSource(EffectDescription description)
        {
            if (SceneDepthCollector.FindOwner(description) is not { } owner)
                return null;

            return SceneDepthCollector.FindSources(owner, Devices).FirstOrDefault(source => !ReferenceEquals(source, this));
        }

        protected override bool TryInheritTransform(out Matrix4x4 local, out Matrix4x4 world)
        {
            if (GroupMemberProcessor is { } member && member.TryGetPlacement(out var placement))
            {
                local = Matrix4x4.Identity;
                world = placement;
                return true;
            }

            return base.TryInheritTransform(out local, out world);
        }

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            if (Volatile.Read(ref spots) is not { Count: > 0 } found || !resources.TryGet(render.Device, out var shared))
                return;

            var turn = item.World with { M41 = 0f, M42 = 0f, M43 = 0f };
            var matrices = Place(found, item.Time, render.GetCameraPosition());

            if (solidSource is { } source)
            {
                if (source is I3DBounds bounded && bounded.GetLocalBounds(item.Time) is { IsEmpty: false } bounds)
                    turn *= Matrix4x4.CreateTranslation(0f, -bounds.Transform(turn).Min.Y, 0f);

                if (source is I3DInstancing)
                {
                    source.Draw(render, Copy(item, turn, shared.Upload(render.Context, matrices), matrices.Length));
                    return;
                }

                foreach (var matrix in matrices)
                    source.Draw(render, Copy(item, turn * matrix, null, 0));

                return;
            }

            var texture = item.Texture ?? GetTexture(render.Device);

            if (texture is null || !TryGetSize(out var size, out _))
                return;

            var width = WorldScale.ToWorld(size.X);
            var height = WorldScale.ToWorld(size.Y);
            var world = Matrix4x4.CreateScale(width, height, 1f) * Matrix4x4.CreateTranslation(0f, height / 2f, 0f) * turn;
            var constants = render.CreateConstants(world, item.Opacity, effect.IsUnlit, item.AlphaCutoff);
            var settings = item.ToDrawSettings(FaceCulling.None, texture) with { Instances = shared.Upload(render.Context, matrices), InstanceCount = matrices.Length };

            shared.Pipeline.Draw(render.Context, constants, settings);
        }

        private static DrawContext3D Copy(DrawContext3D item, in Matrix4x4 world, ID3D11ShaderResourceView? instances, int count) => new()
        {
            World = world,
            Opacity = item.Opacity,
            Blend = item.Blend,
            IsAlwaysOnTop = item.IsAlwaysOnTop,
            DepthOnly = item.DepthOnly,
            Time = item.Time,
            Instances = instances,
            InstanceCount = count,
        };

        private Matrix4x4[] Place(ScatterSpots found, in FrameContext time, Vector3 camera)
        {
            var key = new PlaceKey(
                found,
                Math.Clamp(effect.Follow.GetFloat(time) / 100f, 0f, 1f),
                Math.Clamp(effect.SizeVariation.GetFloat(time) / 100f, 0f, 1f),
                float.DegreesToRadians(effect.SpinVariation.GetFloat(time)),
                float.DegreesToRadians(effect.TiltVariation.GetFloat(time)),
                effect.Seed,
                effect.FacesCamera ? camera : null);

            if (Volatile.Read(ref placed) is { } known && known.Key == key)
                return known.Matrices;

            var matrices = new Matrix4x4[found.Count];

            for (var k = 0; k < matrices.Length; k++)
                matrices[k] = PlaceOne(found, k, key);

            Volatile.Write(ref placed, new Placed(key, matrices));

            return matrices;
        }

        private static Matrix4x4 PlaceOne(ScatterSpots found, int k, in PlaceKey key)
        {
            var position = found.Positions[k];
            var normal = found.Normals[k];
            var seed = key.Seed;

            var axis = Vector3.Lerp(Vector3.UnitY, normal, key.Follow);
            axis = axis.LengthSquared() > 1e-8f ? Vector3.Normalize(axis) : normal;

            if (key.Tilt > 0f)
            {
                var lean = Vector3.Transform(Perpendicular(axis), Quaternion.CreateFromAxisAngle(axis, ScatterRandom.Unit(seed, k, 3) * MathF.Tau));
                axis = Vector3.Normalize(Vector3.Transform(axis, Quaternion.CreateFromAxisAngle(lean, key.Tilt * ScatterRandom.Unit(seed, k, 4))));
            }

            var scale = Matrix4x4.CreateScale(1f - key.Size * ScatterRandom.Unit(seed, k, 5));

            if (key.Camera is not { } camera)
                return scale * Matrix4x4.CreateRotationY(key.Spin * ScatterRandom.Signed(seed, k, 6)) * Matrix4x4.CreateFromQuaternion(Turning(axis)) * Matrix4x4.CreateTranslation(position);

            var look = camera - position;
            look -= Vector3.Dot(look, axis) * axis;

            var front = look.LengthSquared() > 1e-8f ? Vector3.Normalize(look) : Perpendicular(axis);
            var side = Vector3.Cross(axis, front);

            var facing = new Matrix4x4(
                side.X, side.Y, side.Z, 0f,
                axis.X, axis.Y, axis.Z, 0f,
                front.X, front.Y, front.Z, 0f,
                position.X, position.Y, position.Z, 1f);

            return scale * facing;
        }

        private static Quaternion Turning(Vector3 axis)
        {
            var dot = axis.Y;

            if (dot < -0.9999f)
                return Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);

            return Quaternion.Normalize(new Quaternion(Vector3.Cross(Vector3.UnitY, axis), 1f + dot));
        }

        private static Vector3 Perpendicular(Vector3 axis)
            => Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
        {
            if (Volatile.Read(ref spots) is not { Count: > 0 } found
                || !TryGetLocalMatrix(out var local)
                || !TryGetPlacement(out var placement)
                || !Matrix4x4.Invert(local * placement, out var back))
            {
                return WorldBounds.Empty;
            }

            var world = local * placement;
            var stretch = MathF.Max(new Vector3(world.M11, world.M12, world.M13).Length(), MathF.Max(new Vector3(world.M21, world.M22, world.M23).Length(), new Vector3(world.M31, world.M32, world.M33).Length()));
            var reach = new Vector3(GetReach(itemTime) * stretch);

            return new WorldBounds(found.Bounds.Min - reach, found.Bounds.Max + reach).Transform(back);
        }

        private float GetReach(in FrameContext itemTime)
        {
            if (solidSource is I3DBounds solid && solid.GetLocalBounds(itemTime) is { IsEmpty: false } bounds)
                return MathF.Max(bounds.Min.Length(), bounds.Max.Length()) * 2f;

            return TryGetSize(out var size, out _) ? WorldScale.ToWorld(new Vector2(size.X / 2f, size.Y).Length()) : 0f;
        }

        public override void Dispose()
        {
            resources.Dispose();
            base.Dispose();
        }

        private readonly record struct PlaceKey(ScatterSpots Spots, float Follow, float Size, float Spin, float Tilt, int Seed, Vector3? Camera);

        private sealed record Placed(PlaceKey Key, Matrix4x4[] Matrices);

        private sealed class Resources(ID3D11Device device) : IDisposable
        {
            private readonly ModelBoneBuffer buffer = new(device);

            private Matrix4x4[]? written;

            public RenderPipeline<TransformConstants> Pipeline { get; } = new(device, new PlaneMesh(device), new TextureMaterial(device));

            public ID3D11ShaderResourceView? Upload(ID3D11DeviceContext context, Matrix4x4[] matrices)
            {
                if (!ReferenceEquals(written, matrices))
                {
                    buffer.Write(context, matrices);
                    written = matrices;
                }

                return buffer.View;
            }

            public void Dispose()
            {
                Pipeline.Dispose();
                buffer.Dispose();
            }
        }
    }
}
