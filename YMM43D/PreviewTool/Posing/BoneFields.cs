using System.Numerics;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BoneFields : Bindable
    {
        private Vector3 turn;
        private Vector3 move;

        public event Action<Vector3, Vector3>? Changed;

        public string Name { get; private set => Set(ref field, value, nameof(Name), nameof(HasBone)); } = string.Empty;

        public bool HasBone => Name.Length > 0;

        public bool CanMove { get; private set => Set(ref field, value); }

        public double TurnX
        {
            get => Math.Round(turn.X, 2);
            set => Change(turn with { X = (float)value }, move);
        }

        public double TurnY
        {
            get => Math.Round(turn.Y, 2);
            set => Change(turn with { Y = (float)value }, move);
        }

        public double TurnZ
        {
            get => Math.Round(turn.Z, 2);
            set => Change(turn with { Z = (float)value }, move);
        }

        public double MoveX
        {
            get => Math.Round(move.X, 2);
            set => Change(turn, move with { X = (float)value });
        }

        public double MoveY
        {
            get => Math.Round(move.Y, 2);
            set => Change(turn, move with { Y = (float)value });
        }

        public double MoveZ
        {
            get => Math.Round(move.Z, 2);
            set => Change(turn, move with { Z = (float)value });
        }

        public void Show(PreviewBone? shown)
        {
            Name = shown?.Name ?? string.Empty;

            if (shown is not { } bone)
                return;

            var pose = bone.Host.PoseOf(bone.Name);

            CanMove = bone.Rig.Model.Rig.CanMove(bone.Index);
            Keep(pose?.GetTurn(bone.Rig.Time) ?? Vector3.Zero, pose?.GetMove(bone.Rig.Time) ?? Vector3.Zero);
        }

        private void Change(in Vector3 wantedTurn, in Vector3 wantedMove)
        {
            Keep(wantedTurn, wantedMove);
            Changed?.Invoke(wantedTurn, wantedMove);
        }

        private void Keep(in Vector3 shownTurn, in Vector3 shownMove)
        {
            if (shownTurn == turn && shownMove == move)
                return;

            turn = shownTurn;
            move = shownMove;

            foreach (var name in (string[])[nameof(TurnX), nameof(TurnY), nameof(TurnZ), nameof(MoveX), nameof(MoveY), nameof(MoveZ)])
                OnPropertyChanged(name);
        }
    }
}
