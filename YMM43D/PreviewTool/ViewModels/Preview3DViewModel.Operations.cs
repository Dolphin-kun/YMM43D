using System.Numerics;
using YMM43D.Graphics.Meshes;
using YMM43D.Player;
using YMM43D.Project.Shape;
using YMM43D.Project.Shape.Modifiers;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const float SpreadRatio = 0.5f;
        private const float WeldRatio = 0.25f;
        private const float InsetRatio = 0.3f;
        private const float BevelRatio = 0.2f;
        private const float SolidifyRatio = 0.5f;
        private const int SpinSteps = 12;
        private const float SmartAngle = 66f;
        private const float SmoothFactor = 0.5f;

        private IReadOnlySet<int> Vertices => meshSelection.Vertices;

        private IReadOnlySet<int> Edges => meshSelection.Edges;

        private IReadOnlySet<int> Faces => meshSelection.Faces;

        private static bool Always() => true;

        private bool HasMeshSelection() => isEditingMesh && !meshSelection.IsEmpty;

        private bool HasVertices() => Vertices.Count > 0;

        private bool HasTwoVertices() => Vertices.Count > 1;

        private bool HasEdges() => Edges.Count > 0;

        private bool HasFaces() => Faces.Count > 0;

        private bool HasTwoEnds() => Edges.Count > 1 || Faces.Count > 1;

        private bool HasActiveVertex() => meshSelection.Part is MeshPart.Vertices && meshSelection.Active >= 0;

        private Dictionary<MeshOperation, (Func<bool> CanRun, Action Run)> Operations => field ??= new()
        {
            [MeshOperation.DeleteVertices] = (HasVertices, () => Change(mesh => Bare(mesh.DeleteVertices(Vertices)))),
            [MeshOperation.DeleteEdges] = (HasEdges, () => Change(mesh => Bare(mesh.DeleteEdges(Edges)))),
            [MeshOperation.DeleteFaces] = (HasFaces, () => Change(mesh => Bare(mesh.DeleteFaces(Faces)))),
            [MeshOperation.DeleteOnlyFaces] = (HasFaces, () => Change(mesh => Bare(mesh.DeleteOnlyFaces(Faces)))),
            [MeshOperation.DeleteOnlyEdgesAndFaces] = (HasEdges, () => Change(mesh => Bare(mesh.DeleteOnlyEdgesAndFaces(Edges)))),
            [MeshOperation.DissolveVertices] = (HasVertices, () => Change(mesh => mesh.DissolveVertices(Vertices))),
            [MeshOperation.DissolveEdges] = (HasEdges, () => Change(mesh => mesh.DissolveEdges(Edges))),
            [MeshOperation.DissolveFaces] = (HasFaces, () => Change(mesh => mesh.DissolveFaces(Faces))),
            [MeshOperation.MergeCenter] = (HasVertices, () => Change(mesh => mesh.MergeAt(Vertices, mesh.Middle(Vertices)))),
            [MeshOperation.MergeCursor] = (HasVertices, MergeAtCursor),
            [MeshOperation.MergeCollapse] = (HasVertices, () => Change(mesh => mesh.Collapse(Vertices))),
            [MeshOperation.MergeActive] = (HasActiveVertex, MergeAtActive),
            [MeshOperation.MergeDistance] = (HasVertices, () => BeginAmount(edit => new AmountSpec("近い頂点を結合", AmountUnit.Length, Step(edit.Mesh) * WeldRatio), (mesh, chosen, value) => mesh.MergeByDistance(chosen.Vertices, value.Amount) is { } made ? (made.Mesh, made.Added) : null)),
            [MeshOperation.ExtrudeRegion] = (HasVertices, Extrude),
            [MeshOperation.ExtrudeEdges] = (HasEdges, () => ExtrudeThen(mesh => mesh.Extrude([], Edges, []), false)),
            [MeshOperation.ExtrudeVertices] = (HasVertices, () => ExtrudeThen(mesh => mesh.Extrude([], [], Vertices), false)),
            [MeshOperation.ExtrudeNormals] = (HasFaces, () => BeginAmount(edit => new AmountSpec("法線方向に押し出し", AmountUnit.Length, Step(edit.Mesh) * SpreadRatio, true), (mesh, chosen, value) => mesh.ExtrudeAlongNormals(chosen.Faces, value.Amount))),
            [MeshOperation.ExtrudeIndividual] = (HasFaces, () => BeginAmount(edit => new AmountSpec("面を個別に押し出し", AmountUnit.Length, Step(edit.Mesh) * SpreadRatio, true), (mesh, chosen, value) => mesh.ExtrudeIndividual(chosen.Faces, value.Amount))),
            [MeshOperation.Spin] = (HasVertices, Spin),
            [MeshOperation.Inset] = (HasFaces, () => BeginAmount(edit => new AmountSpec("差し込み", AmountUnit.Length, Step(edit.Mesh) * InsetRatio), (mesh, chosen, value) => mesh.Inset(chosen.Faces, value.Amount))),
            [MeshOperation.Bevel] = (HasFaces, () => BeginAmount(edit => new AmountSpec("ベベル", AmountUnit.Length, Step(edit.Mesh) * BevelRatio), (mesh, chosen, value) => mesh.Bevel(chosen.Faces, value.Amount))),
            [MeshOperation.Solidify] = (Always, () => BeginAmount(edit => new AmountSpec("厚み付け", AmountUnit.Length, Step(edit.Mesh) * SolidifyRatio, true), (mesh, chosen, value) => mesh.Solidify(chosen.Faces, value.Amount))),
            [MeshOperation.Subdivide] = (HasEdges, () => BeginAmount(_ => new AmountSpec("細分化", AmountUnit.Count, 0f, CountLabel: "分割数", Count: 1, LeastCount: 1), (mesh, chosen, value) => mesh.Subdivide(chosen.Edges, value.Count))),
            [MeshOperation.CutLoop] = (HasEdges, CutLoop),
            [MeshOperation.Bridge] = (HasTwoEnds, () => BeginAmount(_ => new AmountSpec("橋渡し", AmountUnit.Count, 0f, CountLabel: "中間の段数", Count: 0, LeastCount: 0), (mesh, chosen, value) => mesh.Bridge(chosen.Faces, chosen.Edges, value.Count))),
            [MeshOperation.RotateEdge] = (HasEdges, () => Change(mesh => mesh.RotateEdges(Edges, false))),
            [MeshOperation.RotateEdgeBack] = (HasEdges, () => Change(mesh => mesh.RotateEdges(Edges, true))),
            [MeshOperation.Connect] = (HasTwoVertices, () => Change(mesh => mesh.Connect(Vertices))),
            [MeshOperation.SmoothVertices] = (HasVertices, SmoothVertices),
            [MeshOperation.Knife] = (Always, StartKnife),
            [MeshOperation.Bisect] = (Always, () => StartBisect(BisectKind.Cut)),
            [MeshOperation.BisectClear] = (Always, () => StartBisect(BisectKind.Clear)),
            [MeshOperation.BisectFill] = (Always, () => StartBisect(BisectKind.Fill)),
            [MeshOperation.Fill] = (HasTwoVertices, () => Change(mesh => mesh.Fill(Vertices, Edges))),
            [MeshOperation.GridFill] = (HasEdges, () => BeginAmount(edit => new AmountSpec("グリッド充填", AmountUnit.Count, 0f, CountLabel: "幅", Count: edit.Mesh.DefaultSpan(Edges), LeastCount: 1, ShiftLabel: "オフセット"), (mesh, chosen, value) => mesh.GridFill(chosen.Edges, value.Count, value.Shift))),
            [MeshOperation.Triangulate] = (HasFaces, () => Change(mesh => mesh.Triangulate(Faces))),
            [MeshOperation.TrianglesToQuads] = (HasFaces, () => Change(mesh => mesh.TrianglesToQuads(Faces))),
            [MeshOperation.FlipNormals] = (HasFaces, () => Change(mesh => mesh.FlipNormals(Faces))),
            [MeshOperation.NormalsOutside] = (Always, () => Change(mesh => mesh.RecalculateNormals(Faces, false))),
            [MeshOperation.NormalsInside] = (Always, () => Change(mesh => mesh.RecalculateNormals(Faces, true))),
            [MeshOperation.Duplicate] = (HasVertices, () => ExtrudeThen(mesh => mesh.Duplicate(Faces, Edges, Vertices), false)),
            [MeshOperation.Separate] = (HasVertices, Separate),
            [MeshOperation.ShadeSmooth] = (Always, () => Change(mesh => mesh.Shaded(FacesOrAll(mesh, Faces), true))),
            [MeshOperation.ShadeFlat] = (Always, () => Change(mesh => mesh.Shaded(FacesOrAll(mesh, Faces), false))),
            [MeshOperation.ShadeAutoSmooth] = (Always, () => Change(mesh => mesh.Shaded(FacesOrAll(mesh, Faces), true), parameter => parameter.AutoSmooth = true)),
            [MeshOperation.MarkSharp] = (HasEdges, () => Change(mesh => mesh.Marked(Edges, mark => mark with { Sharp = true }))),
            [MeshOperation.ClearSharp] = (HasEdges, () => Change(mesh => mesh.Marked(Edges, mark => mark with { Sharp = false }))),
            [MeshOperation.Crease] = (HasEdges, () => BeginAmount(edit => new AmountSpec("クリース", AmountUnit.Factor, edit.Mesh.AverageCrease(Edges)), (mesh, chosen, value) => mesh.Marked(chosen.Edges, mark => mark with { Crease = value.Amount }))),
            [MeshOperation.MarkSeam] = (HasEdges, () => Change(mesh => mesh.Marked(Edges, mark => mark with { Seam = true }))),
            [MeshOperation.ClearSeam] = (HasEdges, () => Change(mesh => mesh.Marked(Edges, mark => mark with { Seam = false }))),
            [MeshOperation.Unwrap] = (Always, () => Change(mesh => mesh.Unwrapped(FacesOrAll(mesh, Faces)))),
            [MeshOperation.SmartProject] = (Always, () => BeginAmount(_ => new AmountSpec("スマート UV 投影", AmountUnit.Angle, float.DegreesToRadians(SmartAngle)), (mesh, chosen, value) => mesh.SmartProjected(FacesOrAll(mesh, chosen.Faces), value.Amount))),
            [MeshOperation.CubeProject] = (Always, () => Change(mesh => mesh.CubeProjected(FacesOrAll(mesh, Faces)))),
            [MeshOperation.CylinderProject] = (Always, () => Change(mesh => mesh.CylinderProjected(FacesOrAll(mesh, Faces)))),
            [MeshOperation.SphereProject] = (Always, () => Change(mesh => mesh.SphereProjected(FacesOrAll(mesh, Faces)))),
            [MeshOperation.ViewProject] = (Always, ProjectFromView),
            [MeshOperation.ResetUvs] = (Always, () => Change(mesh => mesh.ResetUvs(FacesOrAll(mesh, Faces)))),
            [MeshOperation.PackIslands] = (Always, () => Change(mesh => mesh.Packed(FacesOrAll(mesh, Faces)))),
            [MeshOperation.AddPlane] = (Always, () => AddShape(MeshShape.Plane, "平面を追加")),
            [MeshOperation.AddCube] = (Always, () => AddShape(MeshShape.Cube, "立方体を追加")),
            [MeshOperation.AddCircle] = (Always, () => AddShape(MeshShape.Circle, "円を追加")),
            [MeshOperation.AddUvSphere] = (Always, () => AddShape(MeshShape.UvSphere, "UV 球を追加")),
            [MeshOperation.AddIcoSphere] = (Always, () => AddShape(MeshShape.IcoSphere, "ICO 球を追加")),
            [MeshOperation.AddCylinder] = (Always, () => AddShape(MeshShape.Cylinder, "円柱を追加")),
            [MeshOperation.AddCone] = (Always, () => AddShape(MeshShape.Cone, "円錐を追加")),
            [MeshOperation.AddTorus] = (Always, () => AddShape(MeshShape.Torus, "ドーナツを追加")),
            [MeshOperation.AddGrid] = (Always, () => AddShape(MeshShape.Grid, "グリッドを追加")),
            [MeshOperation.Import] = (Always, ImportShape),
        };

        private bool CanRunMesh(object? parameter)
            => !isEditingMesh || OperationOf(parameter) is not { } operation || operation.CanRun();

        private (Func<bool> CanRun, Action Run)? OperationOf(object? parameter)
            => parameter is string name && Enum.TryParse<MeshOperation>(name, out var operation) && Operations.TryGetValue(operation, out var found) ? found : null;

        private void RunMesh(object? parameter)
        {
            if (OperationOf(parameter) is { } operation)
                RunMesh(operation.Run);
        }

        private void RunMesh(MeshOperation operation)
        {
            if (Operations.TryGetValue(operation, out var found))
                RunMesh(found.Run);
        }

        private void RunMesh(Action work)
        {
            if (isEditingMesh && !modal.IsActive && !amount.IsActive && !IsCutting)
                work();
        }

        private static (MeshTopology Mesh, int[] Chosen)? Bare(MeshTopology? mesh) => mesh is { } made ? (made, []) : null;

        private void MirrorMesh()
        {
            if (EditableShape() is not { } shape)
                return;

            SeparateHistory();
            shape.Modifiers = shape.Modifiers.Add(new MirrorModifier());
            Refresh();
            SeparateHistory();
        }

        private void CutLoop()
        {
            if (UnlockedMesh is not { } edit)
                return;

            meshSelection.Bind(edit.Mesh);

            foreach (var edge in meshSelection.Edges)
            {
                CutLoopAt(edge);

                return;
            }
        }

        private void CutLoopAt(int edge)
        {
            cutEdge = -1;

            Change(mesh => mesh.CutLoop(edge) is { } made ? (made.Mesh, made.Added) : null);
        }

        private void ResetMesh()
        {
            if (EditableShape() is not { } shape)
                return;

            SeparateHistory();

            shape.DropMesh();
            meshSelection.Reveal();
            meshSelection.Clear();
            ReleaseHidden();

            Refresh();
            SeparateHistory();
        }

        private void MergeAtCursor()
        {
            if (LocalCursor() is { } spot)
                Change(mesh => mesh.MergeAt(Vertices, spot));
        }

        private void MergeAtActive()
        {
            var active = meshSelection.Part is MeshPart.Vertices ? meshSelection.Active : -1;

            Change(mesh => active >= 0 && active < mesh.Points.Length ? mesh.MergeAt(Vertices, mesh.Points[active]) : null);
        }

        private void ProjectFromView()
        {
            if (renderer.MeshEdit is not { } shown)
                return;

            var view = renderer.View;
            var toScreen = shown.ToWorld * view.ViewProjection * Matrix4x4.CreateScale(view.Width, view.Height, 1f);

            Change(mesh => mesh.ViewProjected(FacesOrAll(mesh, Faces), toScreen));
        }

        private void SmoothVertices()
        {
            if (UnlockedMesh is not { } edit)
                return;

            meshSelection.Bind(edit.Parameter.ShownMesh());

            var parts = new ChosenParts([.. meshSelection.Vertices], [], []);

            RunWithRedo(edit, new AmountSpec("頂点をスムーズ化", AmountUnit.Factor, SmoothFactor, CountLabel: "繰り返し", Count: 1, LeastCount: 1, AmountLabel: "なめらかさ"), parts, (mesh, chosen, value) => mesh.Smoothed(chosen.Vertices, value.Amount, value.Count));
        }

        private void RunWithRedo(in MeshEditTarget edit, AmountSpec spec, ChosenParts parts, Func<MeshTopology, ChosenParts, AmountValue, (MeshTopology Mesh, int[] Added)?> work, Action? also = null)
        {
            var value = new AmountValue(spec.Start, spec.Count, 0);

            SeparateHistory();

            var mesh = edit.Parameter.ShownMesh();

            meshSelection.Bind(mesh);

            if (work(mesh, parts, value) is not { } made)
                return;

            var scale = MathF.Max((Vector3.TransformNormal(Vector3.UnitX, edit.ToWorld).Length() + Vector3.TransformNormal(Vector3.UnitY, edit.ToWorld).Length() + Vector3.TransformNormal(Vector3.UnitZ, edit.ToWorld).Length()) / 3f, 1e-6f);

            also?.Invoke();

            var current = edit.Parameter.StoreMesh(made.Mesh.Carry(mesh));

            meshSelection.Replace(current, made.Added);
            Refresh();
            SeparateHistory();
            SetRedo(new AmountRedo(edit.Parameter, mesh, parts, spec, scale, work, meshSelection, value, current));
        }

        private static IReadOnlyCollection<int> FacesOrAll(MeshTopology mesh, IReadOnlyCollection<int> faces)
            => faces.Count > 0 ? faces : [.. Enumerable.Range(0, mesh.Faces.Length)];

        private void Extrude()
        {
            var faces = meshSelection.Faces;

            ExtrudeThen(mesh => mesh.Extrude(faces, meshSelection.Edges, meshSelection.Vertices), faces.Count > 0);
        }

        private void ExtrudeThen(Func<MeshTopology, (MeshTopology Mesh, int[] Added)?> work, bool alongNormal)
        {
            var along = alongNormal && renderer.ResolveMeshShape() is { } start ? Normal(start) : (Vector3?)null;

            SeparateHistory();

            if (Apply(work))
                BeginTransform(TransformKind.Move, along);

            if (!modal.IsActive)
                SeparateHistory();
        }

        private Vector3? LocalCursor()
            => renderer.MeshEdit is { } edit && Matrix4x4.Invert(edit.ToWorld, out var back) ? Vector3.Transform(cursor, back) : null;

        private void Spin()
        {
            if (renderer.ResolveMeshShape() is not { } edit || !Matrix4x4.Invert(edit.ToWorld, out var back))
                return;

            var axis = Vector3.Normalize(-renderer.View.Forward);
            var center = cursor;
            var toWorld = edit.ToWorld;

            BeginAmount(
                _ => new AmountSpec("回転押し出し", AmountUnit.Angle, MathF.Tau, CountLabel: "段数", Count: SpinSteps, LeastCount: 1, Around: center),
                (mesh, chosen, value) =>
                {
                    var turn = Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateFromAxisAngle(axis, value.Amount / value.Count) * Matrix4x4.CreateTranslation(center);
                    var closes = MathF.Abs(MathF.Abs(value.Amount) - MathF.Tau) < 1e-3f;

                    return MathF.Abs(value.Amount) < 1e-4f ? null : mesh.Spin(chosen.Faces, chosen.Edges, chosen.Vertices, toWorld * turn * back, value.Count, closes);
                });
        }

        private void BeginAmount(Func<MeshEditTarget, AmountSpec> spec, Func<MeshTopology, ChosenParts, AmountValue, (MeshTopology Mesh, int[] Added)?> work)
        {
            if (!isEditingMesh || renderer.ResolveMeshShape() is not { } edit)
                return;

            SeparateHistory();

            if (amount.Begin(spec(edit), work, edit, meshSelection, lastMouse, renderer.View))
                UpdateModal();
        }

        private void Separate()
        {
            if (timeline is null || renderer.MeshEdit is not { } edit || edit.Item.IsLocked)
                return;

            SeparateHistory();

            var mesh = edit.Parameter.ShownMesh();

            meshSelection.Bind(mesh);

            if (mesh.Separate(meshSelection.Faces, meshSelection.Edges, meshSelection.Vertices) is not { } split
                || edit.Item.GetClone() is not ShapeItem { ShapeParameter: Shape3DParameter copied } clone)
            {
                return;
            }

            copied.ItemId = ItemLookup.NewId();
            copied.StoreMesh(split.Part);
            meshSelection.Replace(edit.Parameter.StoreMesh(split.Left), []);
            timeline.TryAddItems([clone], clone.Frame, clone.Layer + 1, false);

            Refresh();
            SeparateHistory();
        }

        private void Join()
        {
            if (isEditingMesh || timeline is null)
                return;

            var targets = selection
                .Where(item => !item.IsLocked)
                .Select(renderer.ResolveMeshShape)
                .OfType<MeshEditTarget>()
                .ToList();

            if (targets.Count < 2 || !Matrix4x4.Invert(targets[0].ToWorld, out var back))
                return;

            SeparateHistory();

            var into = targets[0];
            var mesh = into.Parameter.ShownMesh();

            foreach (var other in targets.Skip(1))
                mesh = mesh.Join(other.Mesh, other.ToWorld * back);

            into.Parameter.StoreMesh(mesh);
            timeline.DeleteItems([.. targets.Skip(1).Select(target => target.Item)]);
            Select([into.Item]);

            Refresh();
            SeparateHistory();
        }
    }
}
