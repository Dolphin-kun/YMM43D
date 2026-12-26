using System.Numerics;
using System.Windows.Input;
using YMM43D.Graphics.Meshes;
using YMM43D.PreviewTool.Views;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private readonly KnifeTool knife = new();

        private BisectKind? bisectKind;
        private Vector2? bisectStart;

        private bool IsCutting => knife.IsActive || bisectKind is not null;

        private string? CuttingHint
        {
            get
            {
                if (knife.IsActive)
                    return knife.Status;

                return bisectKind switch
                {
                    BisectKind.Cut => "二等分　ドラッグで切る線を引く　Esc でやめる",
                    BisectKind.Clear => "二等分　ドラッグで切る線を引く（線の左側が消え、右側が残ります）　Esc でやめる",
                    BisectKind.Fill => "二等分　ドラッグで切る線を引く（線の左側が消え、切り口に面を張ります）　Esc でやめる",
                    _ => null,
                };
            }
        }

        private void StartKnife()
        {
            if (renderer.MeshEdit is null)
                return;

            bisectKind = null;
            knife.Begin(lastMouse);
            RequestRender();
        }

        private void FinishKnife(bool apply)
        {
            var cuts = knife.Cuts();

            if (apply && cuts.Count > 0)
                Change(mesh => mesh.Knife(cuts));

            knife.End();
            RequestRender();
        }

        private void StartBisect(BisectKind kind)
        {
            if (renderer.MeshEdit is null)
                return;

            knife.End();
            bisectKind = kind;
            bisectStart = null;
            RequestRender();
        }

        private void FinishBisect(bool apply)
        {
            if (apply && bisectKind is { } kind && bisectStart is { } from && Plane(from, lastMouse) is { } plane)
            {
                var faces = meshSelection.Faces;

                Change(mesh => mesh.Bisect(faces.Count > 0 ? faces : [.. Enumerable.Range(0, mesh.Faces.Length)], plane.Point, plane.Normal, kind is not BisectKind.Cut, false, kind is BisectKind.Fill));
            }

            bisectKind = null;
            bisectStart = null;
            RequestRender();
        }

        private (Vector3 Point, Vector3 Normal)? Plane(Vector2 from, Vector2 to)
        {
            var view = renderer.View;

            if (Vector2.Distance(from, to) < ClickSlop
                || renderer.MeshEdit is not { } edit
                || !Matrix4x4.Invert(edit.ToWorld, out var back)
                || view.Ray(from) is not { } first
                || view.Ray(to) is not { } second)
            {
                return null;
            }

            var normal = Vector3.Cross(first.Direction, second.Origin + second.Direction - first.Origin);
            var span = to - from;
            var right = (from + to) / 2f + Vector2.Normalize(new Vector2(-span.Y, span.X)) * 20f;

            if (normal.LengthSquared() < 1e-12f || view.Ray(right) is not { } side)
                return null;

            if (Vector3.Dot(side.Origin + side.Direction - first.Origin, normal) < 0f)
                normal = -normal;

            return (Vector3.Transform(first.Origin, back), Vector3.TransformNormal(normal, Matrix4x4.Transpose(edit.ToWorld)));
        }

        private bool HandleCuttingMouse(D3D11Host.MouseEventKind kind)
        {
            if (knife.IsActive)
            {
                switch (kind)
                {
                    case D3D11Host.MouseEventKind.Move:
                        knife.Mouse = lastMouse;
                        RequestRender();
                        return false;

                    case D3D11Host.MouseEventKind.Down when renderer.MeshPick is { } pick:
                        knife.Add(pick, meshSelection, lastMouse);
                        RequestRender();
                        return true;

                    case D3D11Host.MouseEventKind.RightDown:
                        FinishKnife(false);
                        return true;

                    default:
                        return false;
                }
            }

            switch (kind)
            {
                case D3D11Host.MouseEventKind.Move:
                    RequestRender();
                    return bisectStart is not null;

                case D3D11Host.MouseEventKind.Down:
                    bisectStart = lastMouse;
                    return true;

                case D3D11Host.MouseEventKind.Up when bisectStart is not null:
                    FinishBisect(true);
                    return true;

                case D3D11Host.MouseEventKind.RightDown:
                    FinishBisect(false);
                    return true;

                default:
                    return false;
            }
        }

        private bool HandleCuttingKey(Key key, ModifierKeys modifiers)
        {
            if (knife.IsActive)
            {
                switch (key)
                {
                    case Key.Enter or Key.Space:
                        FinishKnife(true);
                        return true;

                    case Key.Escape:
                        FinishKnife(false);
                        return true;

                    case Key.Z:
                        knife.ToggleThrough();
                        break;

                    case Key.E:
                        knife.NewLine();
                        break;

                    case Key.Back:
                        knife.Undo();
                        break;

                    default:
                        RunView(key, modifiers);
                        return true;
                }

                RequestRender();
                return true;
            }

            if (key == Key.Escape)
                FinishBisect(false);
            else
                RunView(key, modifiers);

            return true;
        }

        private (IReadOnlyList<IReadOnlyList<Vector2>> Lines, IReadOnlyList<Vector2> Marks) CuttingOverlay()
        {
            if (knife.IsActive && renderer.MeshPick is { } pick)
                return ([.. knife.Lines(renderer.View)], [.. knife.Marks(pick, meshSelection)]);

            if (bisectStart is { } from)
                return ([[from, lastMouse]], []);

            return ([], []);
        }
    }
}
