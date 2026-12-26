using System.Numerics;
using System.Windows;
using System.Windows.Input;
using YMM43D.PreviewTool.Views;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private Point? contextClickAt;

        public ICommand ToggleEditCommand => field ??= new ActionCommand(_ => isEditingMesh || CanEditMesh, _ => IsEditingMesh = !isEditingMesh);

        private void TrackContextClick(Point position, D3D11Host.MouseEventKind kind)
        {
            switch (kind)
            {
                case D3D11Host.MouseEventKind.RightDown:
                    contextClickAt = position;
                    break;

                case D3D11Host.MouseEventKind.Move when contextClickAt is { } at && (position - at).Length > ClickSlop:
                    contextClickAt = null;
                    break;

                case D3D11Host.MouseEventKind.RightUp when contextClickAt is not null:
                    contextClickAt = null;
                    OpenContextMenu(position);
                    break;
            }
        }

        private void OpenContextMenu(Point position)
        {
            if (parentChoices is not null)
            {
                StopParenting();
                return;
            }

            if (isPosing)
                ChooseBoneUnder(ToVector(position));
            else if (!isEditingMesh)
                ChooseUnder(position);

            MenuRequested?.Invoke(Context switch
            {
                PreviewContext.Edit => MeshContextEntries(),
                PreviewContext.Pose => BoneContextEntries(),
                _ => ItemContextEntries(),
            });
        }

        private void ChooseUnder(Point position)
        {
            if (TargetUnder(ToVector(position)) is { } picked && !selection.Contains(picked.Item))
                Select([picked.Item]);
        }

        private void ChooseBoneUnder(Vector2 screen)
        {
            if (BonesAt(screen) is { Count: > 0 } under && (SelectedBone() is not { } chosen || !under.Contains(chosen.Index)))
                ChooseBone(under[0]);

            RefreshCommands();
        }

        private IReadOnlyList<MeshMenuEntry> BoneContextEntries() =>
        [
            Run("回転を戻す", ResetBoneTurnCommand, PreviewAction.ResetBoneTurn, "選んだボーンの回転を 0 に戻します。"),
            Run("移動を戻す", ResetBoneMoveCommand, PreviewAction.ResetBoneMove, "選んだボーンの移動を 0 に戻します。"),
            Run("すべてのボーンを戻す", ResetBonesCommand, null, "このアイテムのボーンの回転と移動を、すべて 0 に戻します。"),
            MeshMenuItems.Separator,
            Run("親のボーンを選択", ParentBoneCommand, PreviewAction.ParentBone, "1 つ根元のほうのボーンを選びます。"),
            Run("子のボーンを選択", ChildBoneCommand, PreviewAction.ChildBone, "1 つ先のほうのボーンを選びます。"),
            Run("選択範囲を注目", FocusSelectedCommand, PreviewAction.FocusSelected, "選んだボーンが大きく見えるまで寄ります。"),
            MeshMenuItems.Separator,
            Run(ShowsAllBones ? "主なボーンのみ表示" : "全ボーン表示", ToggleAllBonesCommand, PreviewAction.ToggleAllBones, "髪やスカートなど、ふだんは隠しているボーンも出します。"),
            Run("ポーズモードを終了", TogglePoseCommand, PreviewAction.ToggleEditMode, "アイテムごと動かす操作に戻します。"),
        ];

        private IReadOnlyList<MeshMenuEntry> ItemContextEntries() =>
        [
            Run("編集モードを開始", ToggleEditCommand, PreviewAction.ToggleEditMode, "3Dアイテムを1つだけ選んでいるとき、その形そのものを編集します。"),
            Run("ポーズモードを開始", TogglePoseCommand, PreviewAction.TogglePoseMode, "ボーンのあるアイテムを1つだけ選んでいるとき、ボーンを回したり、手足を引っぱって曲げたりします。"),
            Run("選択範囲を注目", FocusSelectedCommand, PreviewAction.FocusSelected, "選んでいるアイテムが画面に収まるまで寄り、以後の回り込みもそのアイテムを中心に効きます。"),
            MeshMenuItems.Separator,
            Run("親を設定", ChooseParentCommand, PreviewAction.ChooseParent, "次にクリックしたアイテムかボーンの、移動と回転についていくようにします。"),
            Run("親を解除", ClearParentCommand, PreviewAction.ClearParent, "見た目はそのままで、親についていくのをやめます。"),
            Run("親の位置へ移動", MoveToParentCommand, null, "親にしたアイテムの中心か、ボーンの付け根へ動かします。"),
            MeshMenuItems.Separator,
            Run("アイテムを結合", JoinCommand, PreviewAction.Join, "選んでいる 3D アイテムの形を最初に選んだアイテムへまとめて 1 つにし、ほかのアイテムは消えます。"),
            MeshMenuItems.Separator,
            Run("エクスポート", null, null, null,
            [
                Run("OBJ（.obj ＋ .mtl）…", ExportObjCommand, null, "選んでいる 3Dアイテムの形を、Blender などで読める OBJ と材質の MTL にエクスポートします。"),
                Run("glTF バイナリ（.glb）…", ExportGlbCommand, null, "選んでいる 3Dアイテムの形を、Blender などで読める 1 つのファイルに材質と画像ごとエクスポートします。"),
            ]),
        ];

        private IReadOnlyList<MeshMenuEntry> MeshContextEntries()
        {
            var menus = MeshMenus;
            var separator = MeshMenuItems.Separator;
            var separate = menus.Entry("別アイテムに分離", MeshOperation.Separate, PreviewAction.Separate, "選んだところを切り取り、同じ設定の新しい 3D アイテムにします。");

            if (EditsBones)
                return [Run("ボーンの編集を終了", ToggleBoneEditCommand, null, "形の頂点・辺・面を選ぶ操作に戻します。")];

            IReadOnlyList<MeshMenuEntry> entries = meshSelection.Part switch
            {
                MeshPart.Edges =>
                [
                    menus.Entry(MeshOperation.Subdivide),
                    menus.Entry(MeshOperation.ExtrudeEdges),
                    menus.Entry("ベベル", MeshOperation.Bevel, PreviewAction.Bevel, "選んでいる面を少し縮めて辺と角に面を足し、削る量はマウスの距離か数字（px）で決めます。"),
                    menus.Entry(MeshOperation.Bridge),
                    menus.Entry(MeshOperation.CutLoop),
                    separator,
                    menus.Entry("ナイフ", MeshOperation.Knife, PreviewAction.Knife, "クリックで点を打って引いた線に沿って面を切り、Enter で切って Esc でやめます。"),
                    menus.Entry("二等分", MeshOperation.Bisect, null, "ドラッグで引いた線を画面の奥へ伸ばした平面で、選んだ面（選んでいなければ全体）を切ります。"),
                    separator,
                    menus.Entry(MeshOperation.RotateEdge),
                    menus.Entry(MeshOperation.RotateEdgeBack),
                    separator,
                    menus.Entry(MeshOperation.MarkSeam),
                    menus.Entry(MeshOperation.ClearSeam),
                    menus.Entry(MeshOperation.MarkSharp),
                    menus.Entry(MeshOperation.ClearSharp),
                    menus.Entry(MeshOperation.Crease),
                    separator,
                    separate,
                    separator,
                    menus.Entry(MeshOperation.DissolveEdges),
                    menus.Entry(MeshOperation.DeleteEdges, "辺を削除"),
                ],
                MeshPart.Faces =>
                [
                    menus.Entry(MeshOperation.Subdivide),
                    menus.Entry(MeshOperation.ExtrudeRegion),
                    menus.Entry(MeshOperation.ExtrudeNormals),
                    menus.Entry(MeshOperation.ExtrudeIndividual),
                    menus.Entry("差し込み", MeshOperation.Inset, PreviewAction.Inset, "選んでいる面の内側に一回り小さい面を作り、幅はマウスの距離か数字（px）で決めます。"),
                    separator,
                    menus.Entry(MeshOperation.Triangulate),
                    menus.Entry(MeshOperation.TrianglesToQuads),
                    menus.Entry("厚み付け", MeshOperation.Solidify, null, "ぺらい面の裏に面と側面を足して中身のある形にし、厚みはマウスの距離か数字（px、- で内側）で決めます。"),
                    separator,
                    menus.Entry(MeshOperation.ShadeSmooth),
                    menus.Entry(MeshOperation.ShadeFlat),
                    menus.Entry(MeshOperation.ShadeAutoSmooth),
                    menus.Entry(MeshOperation.FlipNormals),
                    separator,
                    separate,
                    separator,
                    menus.Entry(MeshOperation.DissolveFaces),
                    menus.Entry(MeshOperation.DeleteFaces, "面を削除"),
                ],
                _ =>
                [
                    menus.Entry(MeshOperation.Subdivide),
                    menus.Entry(MeshOperation.ExtrudeVertices),
                    menus.Entry(MeshOperation.Fill),
                    menus.Entry(MeshOperation.Connect),
                    menus.Entry(MeshOperation.SmoothVertices),
                    separator,
                    Run("結合", null, PreviewAction.MergeMenu, null, menus.Entries(MeshMenu.Merge)),
                    separate,
                    separator,
                    menus.Entry(MeshOperation.DissolveVertices),
                    menus.Entry(MeshOperation.DeleteVertices, "頂点を削除"),
                ],
            };

            return renderer.MeshEdit is { Parameter.HasBones: true }
                ? [Run("ボーンを編集", ToggleBoneEditCommand, null, "ボーンの付け根・先・線をドラッグして動かせるようにします。"), separator, .. entries]
                : entries;
        }

        private static MeshMenuEntry Run(string header, ICommand? command, PreviewAction? key, string? tip, IReadOnlyList<MeshMenuEntry>? items = null)
            => new(header, command, string.Empty, key is { } shortcut ? PreviewShortcuts.TextOf(shortcut) : string.Empty, tip, false, items);
    }
}
