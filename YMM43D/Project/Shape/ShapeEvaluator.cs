using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Project.Shape.Modifiers;

namespace YMM43D.Project.Shape
{
    internal sealed class ShapeEvaluator
    {
        private const int WaitMilliseconds = 30;

        private readonly Lock gate = new();
        private readonly Lock evaluating = new();
        private ShapeEvaluation? done;
        private ShapeEvaluation? bare;
        private Task? running;

        public ShapeEvaluation Evaluate(ShapeRequest request, bool waits)
        {
            if (Known(request) is { } known)
                return known;

            if (waits)
                return Finish(request);

            if (request.Steps.All(step => step.IsQuick))
                return done = ShapeEvaluation.Of(request);

            Start(request).Wait(WaitMilliseconds);

            if (done is { } finished && (finished.Request.Matches(request) || finished.Request.Steps.Length > 0))
                return finished;

            var plain = request with { Steps = [] };

            return bare is { } shown && shown.Request.Matches(plain) ? shown : bare = ShapeEvaluation.Of(plain);
        }

        private ShapeEvaluation? Known(ShapeRequest request) => done is { } known && known.Request.Matches(request) ? known : null;

        private ShapeEvaluation Finish(ShapeRequest request)
        {
            lock (evaluating)
                return Known(request) ?? (done = ShapeEvaluation.Of(request));
        }

        private Task Start(ShapeRequest request)
        {
            lock (gate)
                return running ??= Task.Run(() => Run(request));
        }

        private void Run(ShapeRequest request)
        {
            try
            {
                Finish(request);
            }
            finally
            {
                lock (gate)
                    running = null;

                SceneRevision.Advance();
            }
        }
    }

    internal sealed record ShapeRequest(MeshTopology Cage, IReadOnlySet<int>? Hidden, float? Angle, ModifierStep[] Steps)
    {
        public bool Matches(ShapeRequest other)
            => ReferenceEquals(Cage, other.Cage) && ReferenceEquals(Hidden, other.Hidden) && Angle == other.Angle && Steps.SequenceEqual(other.Steps);
    }

    internal sealed record ShapeEvaluation(ShapeRequest Request, MeshTopology Mesh, SurfaceGeometry Geometry)
    {
        public static ShapeEvaluation Of(ShapeRequest request)
        {
            var mesh = request.Hidden is { } hidden ? Trimmed(request.Cage, hidden) : request.Cage;

            foreach (var step in request.Steps)
                mesh = step.Apply(mesh);

            return new ShapeEvaluation(request, mesh, mesh.ToGeometry(request.Angle));
        }

        private static MeshTopology Trimmed(MeshTopology mesh, IReadOnlySet<int> hidden)
        {
            var kept = Enumerable.Range(0, mesh.Faces.Length).Where(face => !hidden.Contains(face)).ToArray();

            return mesh.With(mesh.Points, kept.Select(face => mesh.Faces[face]), kept.Select(face => mesh.Groups[face]), kept.Select(face => mesh.Smooth[face]))
                .WithUvs(mesh.Uvs is { } uvs ? [.. kept.Select(face => uvs[face])] : null)
                .WithWeights(mesh.Weights);
        }
    }
}