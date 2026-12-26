using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.PreviewTool
{
    internal enum ModeBarAction { Select, Move, Rotate, Scale, Edit, Pose, AllBones, Vertices, Edges, Faces, LoopCut, Inflate }

    internal readonly record struct ModeBarState(GizmoMode Mode, PreviewContext Context, bool CanEdit, bool CanPose, bool ShowsAllBones, MeshPart Part, ModeBarAction? Hover)
    {
        public bool IsEditing => Context is PreviewContext.Edit;

        public bool IsPosing => Context is PreviewContext.Pose;
    }

    internal sealed record ModeBarButton(ModeBarAction Action, Vector2 Center, float Size, OverlayIcon Icon, bool IsChecked, bool IsEnabled, string[] Tip)
    {
        public bool Contains(Vector2 point) => Vector2.Distance(point, Center) <= Size / 2f;
    }

    internal sealed record ModeBarLayout(ModeBarButton[] Buttons, float[] Separators, Vector2 Min, Vector2 Max)
    {
        public bool Covers(Vector2 point) => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;

        public ModeBarButton? Hit(Vector2 point) => Buttons.FirstOrDefault(button => button.Contains(point));
    }

    internal static class ModeBar
    {
        public const float Left = 8f;
        public const float Top = 8f;
        public const float Width = Big + PadX * 2f;
        public const float Right = Left + Width;

        private const float Big = 30f;
        private const float Small = 24f;
        private const float PadX = 6f;
        private const float PadY = 8f;
        private const float Gap = 5f;
        private const float PartGap = 4f;

        private static readonly OverlayIcon SelectIcon = new("M 3.2,1.4 L 3.2,13.1 L 6.3,10.1 L 8.3,14.7 L 10.8,13.6 L 8.8,9.1 L 12.9,9.1 Z");

        private static readonly OverlayIcon MoveIcon = new("M 8,1 L 11,4 L 9,4 L 9,7 L 12,7 L 12,5 L 15,8 L 12,11 L 12,9 L 9,9 L 9,12 L 11,12 L 8,15 L 5,12 L 7,12 L 7,9 L 4,9 L 4,11 L 1,8 L 4,5 L 4,7 L 7,7 L 7,4 L 5,4 Z");

        private static readonly OverlayIcon RotateIcon = new("M 10.80,3.15 A 5.6,5.6 0 1 1 6.55,2.59 L 6.96,4.14 A 4,4 0 1 0 10.00,4.54 Z M 9.24,3.36 L 7.28,5.30 L 6.24,1.43 Z");

        private static readonly OverlayIcon ScaleIcon = new("M 6,1 L 15,1 L 15,10 L 6,10 Z M 8,3 L 13,3 L 13,8 L 8,8 Z M 1,9 L 6,9 L 6,14 L 1,14 Z", true);

        private static readonly OverlayIcon EditIcon = new("M 3,3 L 13,3 L 13,13 L 3,13 Z M 4.1,4.1 L 4.1,11.9 L 11.9,11.9 L 11.9,4.1 Z M 4.02,3.18 L 12.82,11.98 L 11.98,12.82 L 3.18,4.02 Z M 1.3,1.3 L 4.7,1.3 L 4.7,4.7 L 1.3,4.7 Z M 11.3,1.3 L 14.7,1.3 L 14.7,4.7 L 11.3,4.7 Z M 11.3,11.3 L 14.7,11.3 L 14.7,14.7 L 11.3,14.7 Z M 1.3,11.3 L 4.7,11.3 L 4.7,14.7 L 1.3,14.7 Z");

        private static readonly OverlayIcon VertexIcon = new("M 3,3 L 13,3 L 13,13 L 3,13 Z M 4,4 L 4,12 L 12,12 L 12,4 Z M 1.2,1.2 L 4.8,1.2 L 4.8,4.8 L 1.2,4.8 Z M 11.2,1.2 L 14.8,1.2 L 14.8,4.8 L 11.2,4.8 Z M 11.2,11.2 L 14.8,11.2 L 14.8,14.8 L 11.2,14.8 Z M 1.2,11.2 L 4.8,11.2 L 4.8,14.8 L 1.2,14.8 Z");

        private static readonly OverlayIcon EdgeIcon = new("M 3,3 L 13,3 L 13,13 L 3,13 Z M 4,4 L 4,12 L 12,12 L 12,4 Z M 3,1.7 L 13,1.7 L 13,4.3 L 3,4.3 Z M 1.2,1.2 L 4.8,1.2 L 4.8,4.8 L 1.2,4.8 Z M 11.2,1.2 L 14.8,1.2 L 14.8,4.8 L 11.2,4.8 Z M 11.8,11.8 L 14.2,11.8 L 14.2,14.2 L 11.8,14.2 Z M 1.8,11.8 L 4.2,11.8 L 4.2,14.2 L 1.8,14.2 Z");

        private static readonly OverlayIcon FaceIcon = new("M 3,3 L 13,3 L 13,13 L 3,13 Z M 4,4 L 4,12 L 12,12 L 12,4 Z M 5.6,5.6 L 10.4,5.6 L 10.4,10.4 L 5.6,10.4 Z");

        private static readonly OverlayIcon LoopCutIcon = new("M 2.6,2.6 L 13.4,2.6 L 13.4,13.4 L 2.6,13.4 Z M 3.8,3.8 L 3.8,12.2 L 12.2,12.2 L 12.2,3.8 Z M 7.3,1.2 L 8.7,1.2 L 8.7,14.8 L 7.3,14.8 Z");

        private static readonly OverlayIcon InflateIcon = new("M 5.6,5.6 L 10.4,5.6 L 10.4,10.4 L 5.6,10.4 Z M 1.2,1.2 L 5.8,1.2 L 1.2,5.8 Z M 14.8,1.2 L 14.8,5.8 L 10.2,1.2 Z M 14.8,14.8 L 10.2,14.8 L 14.8,10.2 Z M 1.2,14.8 L 1.2,10.2 L 5.8,14.8 Z");

        private static readonly OverlayIcon PoseIcon = new("M 6,3 A 2,2 0 1 1 10,3 A 2,2 0 1 1 6,3 Z M 1.2,4.6 L 2.4,3.6 L 6.2,6 L 9.8,6 L 13.6,3.6 L 14.8,4.6 L 10.2,8.4 L 10.2,10.4 L 12.8,14.2 L 11.4,15.2 L 8,11.4 L 4.6,15.2 L 3.2,14.2 L 5.8,10.4 L 5.8,8.4 Z");

        private static readonly OverlayIcon AllBonesIcon = new("M 8,1 L 10.2,4.6 L 8,15 L 5.8,4.6 Z M 2.6,4 L 4.2,6.6 L 2.6,14 L 1,6.6 Z M 13.4,4 L 15,6.6 L 13.4,14 L 11.8,6.6 Z");

        public static ModeBarLayout Layout(in ModeBarState state)
        {
            var buttons = new List<ModeBarButton>();
            var separators = new List<float>();
            var x = Left + Width / 2f;
            var y = Top + PadY;

            void Add(ModeBarAction action, float size, float gap, OverlayIcon icon, bool isChecked, bool isEnabled, params string[] tip)
            {
                buttons.Add(new ModeBarButton(action, new Vector2(x, y + size / 2f), size, icon, isChecked, isEnabled, tip));
                y += size + gap;
            }

            void Separate(float before)
            {
                y += before - Gap;
                separators.Add(y);
                y += 10f;
            }

            Add(ModeBarAction.Select, Big, Gap, SelectIcon, state.Mode is GizmoMode.Select, true,
                "選択", "ハンドルを出しません。クリックで選び、そのままドラッグで動かします。", "Blender の「ツイーク」と同じです。");
            Add(ModeBarAction.Move, Big, Gap, MoveIcon, state.Mode is GizmoMode.Move, true,
                "移動", "矢で1軸、矢の間の四角で2軸ぶん動かします。");
            Add(ModeBarAction.Rotate, Big, Gap, RotateIcon, state.Mode is GizmoMode.Rotate, true,
                "回転", "輪をドラッグすると、その軸まわりに回ります。");
            Add(ModeBarAction.Scale, Big, Gap, ScaleIcon, state.Mode is GizmoMode.Scale, !state.IsPosing,
                "拡大縮小", "四角をドラッグすると拡大率が変わります。", "YMM4 の拡大率は1つの値なので、どの軸を掴んでも同じだけ大きくなります。");

            Separate(9f);

            Add(ModeBarAction.Edit, Big, Gap, EditIcon, state.IsEditing, state.IsEditing || state.CanEdit,
                "編集モード", "3Dアイテムを1つだけ選んでいるとき、その形そのものを編集します。", "入れていないときは「オブジェクトモード」で、アイテムごと動かします。");

            Add(ModeBarAction.Pose, Big, Gap, PoseIcon, state.IsPosing, state.IsPosing || state.CanPose,
                "ポーズモード", "ボーンのあるアイテムを1つだけ選んでいるとき、ボーンを回したり、手足を引っぱって曲げたりします。");

            if (state.IsPosing)
            {
                Add(ModeBarAction.AllBones, Small, PartGap, AllBonesIcon, state.ShowsAllBones, true,
                    "全ボーン表示", "髪やスカートなど、ふだんは隠しているボーンも出します。");

                y += Gap - PartGap;
            }

            if (state.IsEditing)
            {
                Add(ModeBarAction.Vertices, Small, PartGap, VertexIcon, state.Part is MeshPart.Vertices, true, "頂点選択");
                Add(ModeBarAction.Edges, Small, PartGap, EdgeIcon, state.Part is MeshPart.Edges, true, "辺選択");
                Add(ModeBarAction.Faces, Small, PartGap, FaceIcon, state.Part is MeshPart.Faces, true, "面選択");

                y += Gap - PartGap;
                Separate(9f);

                Add(ModeBarAction.LoopCut, Big, Gap, LoopCutIcon, state.Mode is GizmoMode.LoopCut, true,
                    "ループカット", "切りたいところにカーソルを置くと、黄色い線で切れ目が出ます。", "そこでクリックすると、1 周ぶんの切れ目が入ります。", "続けて Shift+G を押すと、入れた切れ目を滑らせて位置を決められます。");
                Add(ModeBarAction.Inflate, Big, Gap, InflateIcon, state.Mode is GizmoMode.Inflate, true,
                    "収縮／膨張", "選んでいるところを、面の向きに沿って膨らませたり縮めたりします。", "黄色い丸をドラッグしてください。外へ引くと膨らみ、内へ引くと縮みます。");
            }

            return new ModeBarLayout([.. buttons], [.. separators], new Vector2(Left, Top), new Vector2(Left + Width, y - Gap + PadY));
        }
    }
}
