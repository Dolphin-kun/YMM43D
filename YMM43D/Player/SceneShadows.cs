using System.Numerics;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Player
{
    public static class SceneShadows
    {
        private const float MinRadius = 0.5f;
        private const float ConeMargin = 1.1f;
        private const float PointFaceScale = 1.05f;

        private static readonly (Vector3 Forward, Vector3 Up)[] PointFaces =
        [
            (Vector3.UnitX, Vector3.UnitY),
            (-Vector3.UnitX, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitZ),
            (-Vector3.UnitY, Vector3.UnitZ),
            (Vector3.UnitZ, Vector3.UnitY),
            (-Vector3.UnitZ, Vector3.UnitY),
        ];

        private static readonly DeviceResourceCache<ShadowCache> caches = new(_ => new ShadowCache());
        private static readonly DeviceResourceCache<ShadowCache> previewCaches = new(_ => new ShadowCache());

        public static SceneLighting Build(
            ID3D11Device device,
            ID3D11DeviceContext context,
            SceneLighting lighting,
            IReadOnlyList<SceneDepthCollector.Occluder> casters,
            object requester,
            in Matrix4x4 mainView,
            IGraphicsDevicesAndContext? sourceDevices = null,
            bool forPreview = false)
        {
            if (casters.Count == 0 || !WantsShadow(lighting.Lights))
                return lighting;

            var lights = lighting.Lights;
            var maps = ShadowMapArray.For(device, lighting.ShadowResolution, CountSlices(lights), forPreview);
            var cache = (forPreview ? previewCaches : caches).Get(device);

            if (cache.TryReuse(lighting, casters, maps, requester, mainView) is { } reused)
            {
                maps.Bind(context);
                return reused;
            }

            ShadowMapArray.Unbind(context);

            var bounds = Cover(casters);
            var placed = lights.ToArray();
            var slice = 0;

            var previousTargets = new ID3D11RenderTargetView[1];
            context.OMGetRenderTargets(1, previousTargets, out var previousDepth);

            var viewportCount = context.RSGetViewports();
            var previousViewports = viewportCount > 0 ? new Viewport[viewportCount] : null;
            if (previousViewports is not null)
                context.RSGetViewports(previousViewports);

            try
            {
                for (var i = 0; i < placed.Length; i++)
                {
                    var light = placed[i];

                    if (!light.Shadow.IsWanted)
                        continue;

                    var needed = light.ShadowSlices;

                    if (slice + needed > maps.SliceCount)
                        break;

                    var radius = light.Shadow.RadiusFor(maps.Size);

                    if (light.Kind == LightKind.Point)
                    {
                        if (!TryLookAround(light, out var near))
                            continue;

                        var faceProjection = Matrix4x4.CreatePerspectiveFieldOfView(2f * MathF.Atan(PointFaceScale), 1f, near, light.Reach);

                        for (var face = 0; face < PointFaces.Length; face++)
                        {
                            var (forward, up) = PointFaces[face];
                            var faceView = Matrix4x4.CreateLookAt(light.Vector, light.Vector + forward, up);

                            Draw(device, context, maps, slice + face, casters, sourceDevices, mainView, faceView, faceProjection);
                        }

                        placed[i] = light.PlacedAt(slice, radius, Matrix4x4.Identity);
                    }
                    else
                    {
                        if (!TryLookFrom(light, bounds, out var view, out var projection))
                            continue;

                        Draw(device, context, maps, slice, casters, sourceDevices, mainView, view, projection);

                        placed[i] = light.PlacedAt(slice, radius, view * projection);
                    }

                    slice += needed;
                }
            }
            finally
            {
                context.OMSetRenderTargets(previousTargets[0], previousDepth);
                previousTargets[0]?.Dispose();
                previousDepth?.Dispose();

                if (previousViewports is not null)
                    context.RSSetViewports(previousViewports);
            }

            maps.Bind(context);

            var built = new SceneLighting(placed, lighting.Ambient, lighting.Fog, lighting.ShadowResolution, lighting.Ground, lighting.Mirror, lighting.Tone, lighting.Occlusion);

            cache.Remember(lighting, casters, maps, built, requester, mainView);

            return built;
        }

        private static float NearFor(float reach) => MathF.Max(reach * 0.01f, 0.01f);

        private static bool TryLookAround(in SceneLight light, out float near)
        {
            near = NearFor(light.Reach);

            return IsFinite(light.Vector) && float.IsFinite(light.Reach) && light.Reach > near * 1.01f;
        }

        private static int CountSlices(IReadOnlyList<SceneLight> lights)
        {
            var count = 0;

            foreach (var light in lights)
            {
                if (light.Shadow.IsWanted)
                    count += light.ShadowSlices;
            }

            return Math.Min(count, ShadowMapArray.MaxSlices);
        }

        private static bool WantsShadow(IReadOnlyList<SceneLight> lights)
        {
            foreach (var light in lights)
            {
                if (light.Shadow.IsWanted)
                    return true;
            }

            return false;
        }

        private static void Draw(
            ID3D11Device device,
            ID3D11DeviceContext context,
            ShadowMapArray maps,
            int slice,
            IReadOnlyList<SceneDepthCollector.Occluder> casters,
            IGraphicsDevicesAndContext? sourceDevices,
            in Matrix4x4 mainView,
            in Matrix4x4 view,
            in Matrix4x4 projection)
        {
            var target = maps.SliceAt(slice);

            context.OMSetRenderTargets([], target);
            context.ClearDepthStencilView(target, DepthStencilClearFlags.Depth, 1f, 0);
            context.RSSetViewport(new Viewport(0, 0, maps.Size, maps.Size));

            var render = new Render3DContext(device, context, view, projection) { MainView = mainView, SourceDevices = sourceDevices };

            foreach (var caster in casters)
                caster.Draw(render, true);
        }

        private static WorldBounds Cover(IReadOnlyList<SceneDepthCollector.Occluder> casters)
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            var found = false;

            foreach (var caster in casters)
            {
                if (caster.Provider is not I3DBounds source)
                    continue;

                var world = source.GetLocalBounds(caster.Time).Transform(caster.World);

                min = Vector3.Min(min, world.Min);
                max = Vector3.Max(max, world.Max);
                found = true;
            }

            return found ? new WorldBounds(min, max) : WorldBounds.Empty;
        }

        private static bool TryLookFrom(in SceneLight light, in WorldBounds cover, out Matrix4x4 view, out Matrix4x4 projection)
        {
            view = Matrix4x4.Identity;
            projection = Matrix4x4.Identity;

            return light.Kind switch
            {
                LightKind.Directional => TryLookAlong(light, cover, out view, out projection),
                LightKind.Spot => TryLookThroughCone(light, out view, out projection),
                _ => false,
            };
        }

        private static bool TryLookAlong(in SceneLight light, in WorldBounds cover, out Matrix4x4 view, out Matrix4x4 projection)
        {
            view = Matrix4x4.Identity;
            projection = Matrix4x4.Identity;

            var toLight = light.Vector;

            if (toLight.LengthSquared() < 1e-8f)
                return false;

            toLight = Vector3.Normalize(toLight);

            var center = cover.Center;
            var radius = MathF.Max(Vector3.Distance(cover.Max, cover.Min) / 2f, MinRadius);

            if (!float.IsFinite(radius) || !IsFinite(center))
                return false;

            var eye = center + toLight * (radius * 2f);
            var span = radius * 2f * ConeMargin;

            view = Matrix4x4.CreateLookAt(eye, center, Upward(toLight));
            projection = Matrix4x4.CreateOrthographic(span, span, radius * 0.5f, radius * 4f);

            return true;
        }

        private static bool TryLookThroughCone(in SceneLight light, out Matrix4x4 view, out Matrix4x4 projection)
        {
            view = Matrix4x4.Identity;
            projection = Matrix4x4.Identity;

            var axis = light.Axis;

            if (axis.LengthSquared() < 1e-8f || !IsFinite(light.Vector))
                return false;

            axis = Vector3.Normalize(axis);

            var reach = MathF.Max(light.Reach, 0.05f);
            var angle = Math.Clamp(float.DegreesToRadians(light.OuterAngle * 2f) * ConeMargin, 0.05f, 3f);

            view = Matrix4x4.CreateLookAt(light.Vector, light.Vector + axis * reach, Upward(axis));
            projection = Matrix4x4.CreatePerspectiveFieldOfView(angle, 1f, NearFor(reach), reach);

            return true;
        }

        private static Vector3 Upward(in Vector3 forward) => MathF.Abs(forward.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;

        private static bool IsFinite(in Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

        private sealed class ShadowCache : IDisposable
        {
            private readonly HashSet<object> served = [with(ReferenceEqualityComparer.Instance)];

            private SceneLighting? source;
            private SceneDepthCollector.Occluder[] casters = [];
            private ShadowMapArray? drawnInto;
            private SceneLighting? result;
            private Matrix4x4 viewedFrom;

            public SceneLighting? TryReuse(SceneLighting lighting, IReadOnlyList<SceneDepthCollector.Occluder> current, ShadowMapArray maps, object requester, in Matrix4x4 mainView)
            {
                if (result is null
                    || !ReferenceEquals(drawnInto, maps)
                    || viewedFrom != mainView
                    || !Matches(lighting, current)
                    || !served.Add(requester))
                {
                    return null;
                }

                return result;
            }

            public void Remember(SceneLighting lighting, IReadOnlyList<SceneDepthCollector.Occluder> current, ShadowMapArray maps, SceneLighting built, object requester, in Matrix4x4 mainView)
            {
                source = lighting;
                viewedFrom = mainView;
                casters = [.. current];
                drawnInto = maps;
                result = built;
                served.Clear();
                served.Add(requester);
            }

            public void Dispose()
            {
                source = null;
                casters = [];
                drawnInto = null;
                result = null;
                served.Clear();
            }

            private bool Matches(SceneLighting lighting, IReadOnlyList<SceneDepthCollector.Occluder> current)
            {
                if (source is null || !source.NearlyEquals(lighting) || casters.Length != current.Count)
                    return false;

                for (var i = 0; i < casters.Length; i++)
                {
                    if (!ReferenceEquals(casters[i].Provider, current[i].Provider)
                        || casters[i].World != current[i].World
                        || casters[i].Time.Frame != current[i].Time.Frame
                        || casters[i].IsAwaited != current[i].IsAwaited)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
