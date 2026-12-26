using System.IO;
using System.Numerics;
using System.Windows;
using Microsoft.Win32;
using YMM43D.Graphics.Meshes;
using YMM43D.Project.Shape;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private bool CanExport() => isEditingMesh || selection is [ShapeItem { ShapeParameter: Shape3DParameter }];

        private void AddShape(MeshShape shape, string label)
        {
            if (UnlockedMesh is not { } edit || LocalCursor() is not { } at)
                return;

            var (countLabel, least, start) = MeshAdd.CountOf(shape);

            AddMesh(edit, new AmountSpec(label, AmountUnit.Length, 1f, CountLabel: countLabel, Count: start, LeastCount: least), (mesh, chosen) =>
                chosen.Amount <= 1e-6f ? null : mesh.Added(MeshAdd.Make(shape, chosen.Count), Matrix4x4.CreateScale(chosen.Amount) * Matrix4x4.CreateTranslation(at)));
        }

        private void ImportShape()
        {
            if (UnlockedMesh is not { } edit || LocalCursor() is not { } at)
                return;

            var dialog = new OpenFileDialog { Filter = ShapeImport.Filter, Title = "インポート" };

            if (dialog.ShowDialog() != true)
                return;

            ShapeImport.Imported imported;

            try
            {
                imported = ShapeImport.Load(dialog.FileName);
            }
            catch (Exception error)
            {
                MessageBox.Show($"{Path.GetFileName(dialog.FileName)} を読み込めませんでした。\n{error.Message}", "YMM43D", MessageBoxButton.OK);
                return;
            }

            if (imported.Mesh.Points.Length == 0)
                return;

            var parameter = edit.Parameter;
            var takesMaterials = imported.Materials.Count > 0;
            var resets = takesMaterials && (!parameter.UsesMaterials || parameter.Materials.Count == 0);
            var first = resets ? 1 : parameter.Materials.Count;
            var (min, max) = MeshUv.Bounds(imported.Mesh.Points);
            var longest = MathF.Max(MathF.Max(max.X - min.X, max.Y - min.Y), MathF.Max(max.Z - min.Z, 1e-6f));
            var middle = (min + max) / 2f;
            var shape = takesMaterials ? imported.Mesh.With(imported.Mesh.Points, imported.Mesh.Faces, imported.Mesh.Groups.Select(group => group + first), imported.Mesh.Smooth).WithUvs(imported.Mesh.Uvs) : imported.Mesh;

            AddMesh(edit, new AmountSpec($"{Path.GetFileName(dialog.FileName)} を読み込む", AmountUnit.Length, 1f), (mesh, chosen) =>
            {
                if (chosen.Amount <= 1e-6f)
                    return null;

                var cleared = resets && mesh.Faces.Length > 0 ? mesh.Assigned([.. Enumerable.Range(0, mesh.Faces.Length)], 0)?.Mesh ?? mesh : mesh;
                var place = Matrix4x4.CreateTranslation(-middle) * Matrix4x4.CreateScale(chosen.Amount / longest) * Matrix4x4.CreateTranslation(at);

                return cleared.Added(shape, place, takesMaterials);
            }, () => parameter.TakeMaterials(imported.Materials));
        }

        private void AddMesh(in MeshEditTarget edit, AmountSpec spec, Func<MeshTopology, AmountValue, (MeshTopology Mesh, int[] Added)?> make, Action? also = null)
            => RunWithRedo(edit, spec, new ChosenParts([], [], []), (mesh, _, chosen) => make(mesh, chosen), also);

        private void ExportShape(bool binary)
        {
            var target = isEditingMesh ? renderer.MeshEdit : selection.Count == 1 ? renderer.ResolveMeshShape(selection[0]) : null;

            if (target is not { } shape)
            {
                MessageBox.Show("エクスポートする 3Dアイテムを 1 つ選んでください。", "YMM43D", MessageBoxButton.OK);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Filter = binary ? "glTF バイナリ (*.glb)|*.glb" : "Wavefront OBJ (*.obj)|*.obj",
                FileName = binary ? "shape.glb" : "shape.obj",
                Title = "エクスポート",
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                var geometry = shape.Parameter.ExportGeometry(shape.Time);
                var slots = shape.Parameter.ExportSlots(shape.Time);

                if (binary)
                    ShapeExport.WriteGlb(dialog.FileName, geometry, slots);
                else
                    ShapeExport.WriteObj(dialog.FileName, geometry, slots);
            }
            catch (Exception error)
            {
                MessageBox.Show($"エクスポートできませんでした。\n{error.Message}", "YMM43D", MessageBoxButton.OK);
            }
        }
    }
}
