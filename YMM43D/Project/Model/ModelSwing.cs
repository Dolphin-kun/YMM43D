using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Models;

namespace YMM43D.Project.Model
{
    internal sealed class ModelSwing
    {
        private readonly Lock gate = new();
        private readonly ModelSpringState springs = new();

        private ModelData? ownSpringsFor;
        private string[] ownSpringNames = [];
        private IReadOnlyList<ModelSpring> ownSprings = [];

        public static bool Moves(ModelData model, IReadOnlyList<ModelBonePose> bones) => model.Springs.Length > 0 || bones.Any(Chosen);

        public void Forget()
        {
            lock (gate)
                springs.Forget();
        }

        public Matrix4x4[]? Apply(
            ModelData model,
            IReadOnlyList<ModelBonePose> bones,
            Matrix4x4[]? pose,
            in FrameContext time,
            Matrix4x4? world,
            float softness,
            float sway)
        {
            lock (gate)
            {
                var swinging = SpringsOf(model, bones);

                if (swinging.Count == 0)
                    return pose;

                if (world is not { } place)
                    return springs.Last(model, swinging, pose) ?? pose;

                return springs.Apply(model, swinging, pose, time.Frame, 1f / Math.Max(1, time.Fps), place, softness, sway);
            }
        }

        private IReadOnlyList<ModelSpring> SpringsOf(ModelData model, IReadOnlyList<ModelBonePose> bones)
        {
            var count = 0;

            foreach (var bone in bones)
            {
                if (Chosen(bone))
                    count++;
            }

            if (count == 0)
                return model.Springs;

            if (ReferenceEquals(ownSpringsFor, model) && SameNames(bones, count))
                return ownSprings;

            var chosen = new string[count];
            var at = 0;

            foreach (var bone in bones)
            {
                if (Chosen(bone))
                    chosen[at++] = bone.Name;
            }

            var made = new List<ModelSpring>();
            var taken = model.Springs.SelectMany(spring => spring.Joints).Select(joint => joint.Bone).ToHashSet();
            var unit = MathF.Max(model.Root.X.AsVector3().Length(), 1e-6f);

            foreach (var bone in chosen.SelectMany(model.Rig.Named))
            {
                var spring = ModelSpring.From(
                    model.Bones,
                    bone,
                    hitRadius: ModelSpring.DefaultHitRadius,
                    colliders: model.Colliders,
                    unit: unit,
                    except: taken);

                if (spring is null)
                    continue;

                made.Add(spring);
                taken.UnionWith(spring.Joints.Select(joint => joint.Bone));
            }

            made.AddRange(model.Springs);

            ownSpringsFor = model;
            ownSpringNames = chosen;

            return ownSprings = made;
        }

        private static bool Chosen(ModelBonePose bone) => bone.Swings && bone.Name.Length > 0;

        private bool SameNames(IReadOnlyList<ModelBonePose> bones, int count)
        {
            if (ownSpringNames.Length != count)
                return false;

            var at = 0;

            foreach (var bone in bones)
            {
                if (Chosen(bone) && ownSpringNames[at++] != bone.Name)
                    return false;
            }

            return true;
        }
    }
}
