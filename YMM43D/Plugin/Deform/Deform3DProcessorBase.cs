using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Plugin.Deform
{
    public abstract class Deform3DProcessorBase<TConstants> : VideoEffect3DProcessorBase, I3DGeometrySource where TConstants : unmanaged
    {
        private const float NormalStep = 1f / 512f;

        private static readonly Color4 Plain = new(1f, 1f, 1f, 1f);
        private readonly DeviceResourceCache<DeformResources> resources;
        private Bending? latest;

        protected Deform3DProcessorBase(VideoEffect3DBase owner, IGraphicsDevicesAndContext devices) : base(owner, devices)
        {
            var assembly = GetType().Assembly;

            resources = new DeviceResourceCache<DeformResources>(device => new DeformResources(device, assembly, ShaderName));
        }

        protected abstract string ShaderName { get; }

        protected abstract bool IsUnlit { get; }

        protected abstract DeformGrid GetGrid(in FrameContext time);

        protected abstract TConstants GetConstants(in FrameContext time);

        protected abstract DeformExtent GetExtent(in FrameContext time);

        protected abstract Vector3 Bend(in TConstants constants, Vector3 local, Vector3 piece);

        public bool TryGetGeometry(in FrameContext itemTime, out SurfaceGeometry geometry, out IReadOnlyList<Color4> colors, out Matrix4x4 local)
        {
            var time = itemTime;
            var constants = GetConstants(time);
            var grid = GetGrid(time);

            if (GroupMemberSolid is I3DGeometrySource source && source.TryGetGeometry(time, out var original, out var originalColors, out var originalLocal))
            {
                geometry = Bent(original, constants, grid);
                colors = originalColors;
                local = originalLocal;

                return geometry.Faces.Length > 0;
            }

            if (GroupMemberSolid is I3DFlatSource flat && flat.GetFlatLocal(time) is { } flatLocal)
            {
                local = Bent(flatLocal);
            }
            else if (GroupMemberSolid is null)
            {
                local = Matrix4x4.CreateScale(1f, 1f, DepthScale);
            }
            else
            {
                geometry = new SurfaceGeometry([], [], [], 0);
                colors = [];
                local = Matrix4x4.Identity;

                return false;
            }

            geometry = Bent(null, constants, grid);
            colors = [Plain];

            return true;
        }

        private SurfaceGeometry Bent(SurfaceGeometry? original, in TConstants constants, in DeformGrid grid)
        {
            if (latest is { } known
                && ReferenceEquals(known.Original, original)
                && known.Grid == grid
                && MemoryMarshal.AsBytes([known.Constants]).SequenceEqual(MemoryMarshal.AsBytes([constants])))
            {
                return known.Geometry;
            }

            var geometry = original is null ? BentSheet(constants, grid) : BentSolid(original, constants, grid);

            latest = new Bending(original, constants, grid, geometry);

            return geometry;
        }

        private sealed record Bending(SurfaceGeometry? Original, TConstants Constants, DeformGrid Grid, SurfaceGeometry Geometry);

        private SurfaceGeometry BentSolid(SurfaceGeometry original, in TConstants constants, in DeformGrid grid)
        {
            var (center, span) = DeformSolidMesh.Measure(original.Vertices);
            var cells = new Vector3(Math.Max(grid.X, 1), Math.Max(grid.Y, 1), Math.Max(Math.Min(grid.X, grid.Y), 1));
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<SurfaceFace>();

            foreach (var face in original.Faces)
            {
                var indices = face.Indices;
                var uvs = face.Uvs is { } found && found.Length == indices.Length ? found : null;

                for (var i = 1; i + 1 < indices.Length; i++)
                {
                    ReadOnlySpan<int> slots = [0, i, i + 1];
                    var fitted = new Vector3[3];

                    for (var k = 0; k < 3; k++)
                        fitted[k] = (original.Vertices[indices[slots[k]]] - center) / span;

                    var piece = DeformSolidMesh.Cell((fitted[0] + fitted[1] + fitted[2]) / 3f, cells);
                    var flat = Vector3.Cross(fitted[1] - fitted[0], fitted[2] - fitted[0]);
                    var corners = new int[3];

                    for (var k = 0; k < 3; k++)
                    {
                        var corner = indices[slots[k]];
                        var given = face.IsSmooth && corner < original.Normals.Length ? original.Normals[corner] : Vector3.Zero;
                        var normal = DeformMath.SafeNormalize(given, DeformMath.SafeNormalize(-flat, Vector3.UnitZ));
                        var here = Bend(constants, fitted[k], piece);
                        var tip = Bend(constants, fitted[k] + normal * NormalStep, piece);

                        corners[k] = vertices.Count;
                        vertices.Add(here * span + center);
                        normals.Add(DeformMath.SafeNormalize(tip - here, normal));
                    }

                    faces.Add(new SurfaceFace(corners, face.Group, true, uvs is null ? null : [uvs[slots[0]], uvs[slots[1]], uvs[slots[2]]]));
                }
            }

            return new SurfaceGeometry([.. vertices], [.. normals], [.. faces], original.GroupCount);
        }

        private SurfaceGeometry BentSheet(in TConstants constants, in DeformGrid grid)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<SurfaceFace>();

            for (var y = 0; y < grid.Y; y++)
            {
                for (var x = 0; x < grid.X; x++)
                {
                    ReadOnlySpan<Vector2> uvs =
                    [
                        new((float)x / grid.X, (float)y / grid.Y),
                        new((float)(x + 1) / grid.X, (float)y / grid.Y),
                        new((float)(x + 1) / grid.X, (float)(y + 1) / grid.Y),
                        new((float)x / grid.X, (float)(y + 1) / grid.Y),
                    ];

                    var middle = (uvs[0] + uvs[2]) / 2f;
                    var corners = new int[4];

                    for (var k = 0; k < 4; k++)
                    {
                        var plane = new Vector3(uvs[k].X - 0.5f, 0.5f - uvs[k].Y, 0f);
                        var piece = grid.Separated ? new Vector3(middle.X - 0.5f, 0.5f - middle.Y, 0f) : plane;
                        var here = Bend(constants, plane, piece);
                        var alongX = Bend(constants, plane + new Vector3(NormalStep, 0f, 0f), piece);
                        var alongY = Bend(constants, plane + new Vector3(0f, NormalStep, 0f), piece);

                        corners[k] = vertices.Count;
                        vertices.Add(here);
                        normals.Add(DeformMath.SafeNormalize(Vector3.Cross(alongY - here, alongX - here), -Vector3.UnitZ));
                    }

                    faces.Add(new SurfaceFace(corners, 0, true, [.. uvs]));
                }
            }

            return new SurfaceGeometry([.. vertices], [.. normals], [.. faces], 1);
        }

        protected virtual SurfaceGloss GetGloss(in FrameContext time) => SurfaceGloss.None;

        private float DepthScale => TryGetSize(out var size, out _) ? WorldScale.ToWorld(size.X) : 1f;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override bool AcceptsOwnSolid(I3DProvider solid, in FrameContext itemTime)
            => solid is I3DGeometrySource source && source.TryGetGeometry(itemTime, out _, out _, out _);

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            var time = item.Time;

            if (resources.TryGet(render.Device, out var ready)
                && GroupMemberSolid is I3DGeometrySource provider
                && provider.TryGetGeometry(time, out var geometry, out var colors, out var local))
            {
                var image = provider is I3DTextureProvider textured ? textured.GetTexture(render.Device) : null;
                var mesh = ready.GetSolidMesh(geometry, colors, GetGrid(time), image is not null);
                var solidWorld = mesh.Fit * local * item.World;

                ready.SolidPipeline.Draw(
                    render.Context,
                    render.CreateConstants(solidWorld, item, IsUnlit, GetGloss(time)),
                    GetConstants(time),
                    item.ToDrawSettings(FaceCulling.None, image),
                    mesh);

                return;
            }

            if (GroupMemberSolid is I3DFlatSource flat
                && flat.TryGetFlat(time, render.Device, out var flatLocal, out var flatTexture)
                && resources.TryGet(render.Device, out var flatReady))
            {
                flatReady.Pipeline.Draw(
                    render.Context,
                    render.CreateConstants(Bent(flatLocal) * item.World, item, IsUnlit, GetGloss(time)),
                    GetConstants(time),
                    item.ToDrawSettings(FaceCulling.None, flatTexture),
                    flatReady.GetMesh(GetGrid(time)));

                return;
            }

            if (TryDrawGroupMemberSolid(render, item))
                return;

            var texture = item.Texture ?? GetTexture(render.Device);
            if (texture is null || !resources.TryGet(render.Device, out var shared))
                return;

            var world = Matrix4x4.CreateScale(1f, 1f, DepthScale) * item.World;

            var scene = render.CreateConstants(world, item, IsUnlit, GetGloss(time));
            var constants = GetConstants(time);
            var settings = item.ToDrawSettings(FaceCulling.None, texture);

            shared.Pipeline.Draw(render.Context, scene, constants, settings, shared.GetMesh(GetGrid(time)));
        }

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
        {
            var extent = GetExtent(itemTime);

            var half = 0.5f + MathF.Max(extent.Margin, 0f);

            if (GroupMemberSolid is I3DGeometrySource provider
                && provider.TryGetGeometry(itemTime, out var geometry, out _, out var local))
            {
                var (center, span) = DeformSolidMesh.Measure(geometry.Vertices);

                return new WorldBounds(new Vector3(-half), new Vector3(half)).Transform(Matrix4x4.CreateScale(span) * Matrix4x4.CreateTranslation(center) * local);
            }

            if (GroupMemberSolid is I3DFlatSource flat && flat.GetFlatLocal(itemTime) is { } flatLocal)
            {
                var reach = MathF.Max(extent.Depth, 0f);

                return new WorldBounds(new Vector3(-half, -half, -reach), new Vector3(half, half, reach)).Transform(Bent(flatLocal));
            }

            if (GroupMemberSolid is I3DBounds bounded)
                return bounded.GetLocalBounds(itemTime);

            var depth = MathF.Max(extent.Depth, 0f) * DepthScale;

            return new WorldBounds(new Vector3(-half, -half, -depth), new Vector3(half, half, depth));
        }

        private static Matrix4x4 Bent(in Matrix4x4 flatLocal)
            => Matrix4x4.CreateScale(1f, 1f, new Vector3(flatLocal.M11, flatLocal.M12, flatLocal.M13).Length()) * flatLocal;

        public override void Dispose()
        {
            resources.Dispose();
            base.Dispose();
            GC.SuppressFinalize(this);
        }

        private sealed class DeformResources(ID3D11Device device, Assembly assembly, string shader) : IDisposable
        {
            private DeformMesh? mesh;
            private DeformSolidMesh? solid;
            private SurfaceGeometry? builtGeometry;
            private Color4[] builtColors = [];
            private DeformGrid builtGrid;
            private bool builtUsesImage;

            public RenderPipeline<TransformConstants> Pipeline { get; } = new(device, DeformVertex.InputElements, new ShaderMaterial(device, assembly, shader + "Vertex", "DeformPixel", "DeformDepth"));

            public RenderPipeline<TransformConstants> SolidPipeline { get; } = new(device, DeformSolidVertex.InputElements, new ShaderMaterial(device, assembly, shader + "SolidVertex", "DeformSolidPixel", "DeformSolidDepth"));

            public DeformSolidMesh GetSolidMesh(SurfaceGeometry geometry, IReadOnlyList<Color4> colors, in DeformGrid grid, bool usesImage)
            {
                if (solid is { } existing
                    && ReferenceEquals(builtGeometry, geometry)
                    && builtGrid == grid
                    && builtUsesImage == usesImage
                    && builtColors.AsSpan().SequenceEqual([.. colors]))
                {
                    return existing;
                }

                solid?.Dispose();

                builtGeometry = geometry;
                builtColors = [.. colors];
                builtGrid = grid;
                builtUsesImage = usesImage;

                return solid = new DeformSolidMesh(device, geometry, colors, grid, usesImage);
            }

            public DeformMesh GetMesh(in DeformGrid grid)
            {
                if (mesh is { } existing && existing.Grid == grid)
                    return existing;

                mesh?.Dispose();

                return mesh = new DeformMesh(device, grid);
            }

            public void Dispose()
            {
                mesh?.Dispose();
                mesh = null;
                solid?.Dispose();
                solid = null;
                SolidPipeline.Dispose();
                Pipeline.Dispose();
            }
        }
    }
}
