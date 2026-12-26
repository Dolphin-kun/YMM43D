using System.Numerics;
using Vortice.Direct3D11;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Models;

namespace YMM43D.Project.Model
{
    internal interface IModelLook
    {
        ModelData? Model { get; }

        Vector4 Tone { get; }

        bool IsUnlit { get; }

        ModelPaint GetPaint(in FrameContext time);

        Matrix4x4 GetLocalMatrix(ModelData model, in FrameContext time);

        IReadOnlyList<ModelImage?> GetReplacements(ModelData model);

        IReadOnlyList<(ModelBlend Blend, float Cutoff)?> GetBlends(ModelData model);

        IReadOnlyList<Matrix4x4>? GetPose(ModelData model, in FrameContext time);

        IReadOnlyList<float>? GetMorphWeights(ModelData model, in FrameContext time);
    }

    internal sealed class ModelPainter : IDisposable
    {
        private const float FullAlpha = 1f - 1f / 1024f;

        private readonly DeviceResourceCache<ModelResources> resources = new(device => new ModelResources(device));

        public void Draw(in Render3DContext render, DrawContext3D item, IModelLook look)
        {
            if (look.Model is not { } model || !resources.TryGet(render.Device, out var shared))
                return;

            var world = look.GetLocalMatrix(model, item.Time) * item.World;
            var paint = look.GetPaint(item.Time);

            var mesh = shared.GetMesh(render.Context, model, look.Tone, look.GetReplacements(model));
            var states = RenderStates.For(render.Device);

            var bones = model.HasBones ? shared.WriteBones(render.Context, model, look.GetPose(model, item.Time)) : null;
            var morphs = shared.WriteMorphs(render.Context, model, look.GetMorphWeights(model, item.Time));
            var pipeline = model.IsDeformed ? shared.SkinnedPipeline : shared.Pipeline;

            var blends = look.GetBlends(model);

            var scene = render.Lighting?.Mirror ?? SceneMirror.None;
            var wanted = scene.HasImage && (paint.Mirror > 0f || scene.Ambient > 0f);

            var (mirrorView, mirrorLevels) = wanted ? SceneImages.Get(render.Device, render.Context, scene.Path) : (null, 0f);

            foreach (var step in Plan(mesh.Parts, blends, item, render.IsShadowPass, world, render.GetCameraPosition()))
            {
                var textures = step.Textures;

                var constants = render.CreateConstants(
                    world, item.Opacity, look.IsUnlit, step.Cutoff, paint: paint);

                var surface = ModelConstants.Create(
                    step.Part.Surface,
                    paint,
                    new ModelConstants.Loaded(
                        textures.Bump is not null,
                        textures.Glow is not null,
                        textures.Feel is not null,
                        textures.Shade is not null,
                        mirrorView is not null,
                        textures.Sphere is not null),
                    mirrorLevels,
                    scene.Ambient,
                    scene.Turn,
                    scene.Strength,
                    step.Blend == ModelBlend.Mask,
                    render.GetCameraUp());

                var settings = item.ToDrawSettings(
                    FaceCulling.None, textures.Color ?? shared.GetWhite(render.Context)) with
                {
                    Sampler = states.LinearWrapSampler,
                    Bones = bones,
                    Morphs = morphs,
                    Bump = textures.Bump,
                    Glow = textures.Glow,
                    Feel = textures.Feel,
                    Shade = textures.Shade,
                    Mirror = mirrorView,
                    Sphere = textures.Sphere,

                    DepthOnly = item.DepthOnly || step.LaysDepth,
                    MatchesDepth = step.MatchesDepth,
                    SkipDepthWrite = step.Blend == ModelBlend.Blend,
                };

                pipeline.Draw(render.Context, constants, surface, settings, step.Mesh);
            }
        }

        private static (ModelBlend Blend, float Cutoff) BlendOf(
            in ModelPart part, IReadOnlyList<(ModelBlend Blend, float Cutoff)?> chosen)
            => part.Material >= 0 && part.Material < chosen.Count && chosen[part.Material] is { } set
                ? set
                : (part.Blend, part.Cutoff);

        private static IEnumerable<Step> Plan(
            IReadOnlyList<(IMesh Mesh, ModelTextures Textures, ModelPart Part)> parts,
            IReadOnlyList<(ModelBlend Blend, float Cutoff)?> chosen,
            DrawContext3D item,
            bool isShadow,
            Matrix4x4 world,
            Vector3 camera)
        {
            var steps = parts.Select(one => Step.Of(one, BlendOf(one.Part, chosen), item.AlphaCutoff)).ToArray();
            var solid = steps.Where(step => step.Blend != ModelBlend.Blend).ToArray();
            var maskLast = solid.OrderBy(step => step.Blend == ModelBlend.Mask);

            if (item.DepthOnly || isShadow)
                return maskLast;

            var clear = steps
                .Where(step => step.Blend == ModelBlend.Blend)
                .OrderByDescending(step => Vector3.DistanceSquared(Vector3.Transform(step.Part.Center, world), camera));

            var maskFirst = solid.OrderByDescending(step => step.Blend == ModelBlend.Mask);
            var isPlain = item.Opacity >= 1f && item.Blend == BlendMode.Normal;

            if (isPlain && solid.Any(step => step.Blend == ModelBlend.Mask))
                return maskLast.Select(step => step.AsDepth()).Concat(maskFirst.Select(step => step.OnDepth())).Concat(clear);

            return solid.SelectMany(step => isPlain && step.Textures.IsFaint ? step.Nearest() : [step]).Concat(clear);
        }

        public void Dispose() => resources.Dispose();

        private readonly record struct Step(IMesh Mesh, ModelTextures Textures, ModelPart Part, ModelBlend Blend, float Cutoff)
        {
            public bool LaysDepth { get; init; }

            public bool MatchesDepth { get; init; }

            public static Step Of((IMesh Mesh, ModelTextures Textures, ModelPart Part) one, (ModelBlend Blend, float Cutoff) way, float least)
                => new(one.Mesh, one.Textures, one.Part, way.Blend, MathF.Max(way.Cutoff, way.Blend == ModelBlend.Mask ? DrawContext3D.VisibleAlpha : least));

            public Step AsDepth() => this with { LaysDepth = true, Cutoff = Blend == ModelBlend.Mask ? Cutoff : FullAlpha };

            public Step[] Nearest() => [this with { LaysDepth = true }, this with { MatchesDepth = true }];

            public Step OnDepth() => this with { MatchesDepth = Blend == ModelBlend.Mask };
        }

        private sealed class ModelResources(ID3D11Device device) : IDisposable
        {
            private ModelMesh? mesh;
            private RenderPipeline<TransformConstants>? skinnedPipeline;
            private ModelBoneBuffer? boneBuffer;
            private ModelMorphBuffer? morphBuffer;

            private readonly ImageTextures images = new(device);

            public RenderPipeline<TransformConstants> Pipeline { get; } = new(device, Vertex.InputElements, new ModelMaterial(device));

            public RenderPipeline<TransformConstants> SkinnedPipeline => skinnedPipeline ??= new(device, SkinnedVertex.InputElements, new SkinnedModelMaterial(device));

            public ModelMesh GetMesh(
                ID3D11DeviceContext context, ModelData model, Vector4 tint, IReadOnlyList<ModelImage?> replacements)
            {
                if (mesh is { } existing
                    && ReferenceEquals(existing.Source, model)
                    && existing.Tint == tint
                    && existing.Replacements.SequenceEqual(replacements, ReferenceEqualityComparer.Instance))
                {
                    return existing;
                }

                mesh?.Dispose();

                return mesh = new ModelMesh(device, context, model, tint, replacements);
            }

            public ID3D11ShaderResourceView? WriteBones(
                ID3D11DeviceContext context, ModelData model, IReadOnlyList<Matrix4x4>? pose)
            {
                boneBuffer ??= new ModelBoneBuffer(device);
                boneBuffer.Write(context, ModelPose.Skin(model, pose));

                return boneBuffer.View;
            }

            public ID3D11ShaderResourceView? WriteMorphs(
                ID3D11DeviceContext context, ModelData model, IReadOnlyList<float>? weights)
            {
                if (!model.HasMorphs)
                    return null;

                morphBuffer ??= new ModelMorphBuffer(device);

                return morphBuffer.Write(context, model, weights);
            }

            public ID3D11ShaderResourceView GetWhite(ID3D11DeviceContext context) => images.White(context);

            public void Dispose()
            {
                mesh?.Dispose();
                mesh = null;
                images.Dispose();
                skinnedPipeline?.Dispose();
                skinnedPipeline = null;
                boneBuffer?.Dispose();
                boneBuffer = null;
                morphBuffer?.Dispose();
                morphBuffer = null;
                Pipeline.Dispose();
            }
        }
    }
}
