using System.Numerics;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Project.Model
{
    public class ModelBonePose : Animatable
    {
        public string Name
        {
            get => name;
            set
            {
                if (name.Length == 0)
                    Set(ref name, value ?? string.Empty);
                else if (value != name)
                    OnPropertyChanged(nameof(Name));
            }
        }
        private string name = string.Empty;

        public Animation RotationX { get; } = new(0, -100000, 100000);

        public Animation RotationY { get; } = new(0, -100000, 100000);

        public Animation RotationZ { get; } = new(0, -100000, 100000);

        public Animation MoveX { get; } = new(0, -100000, 100000);

        public Animation MoveY { get; } = new(0, -100000, 100000);

        public Animation MoveZ { get; } = new(0, -100000, 100000);

        public bool Swings { get; set => Set(ref field, value); }

        public bool TurnsLegs { get; set => Set(ref field, value); }

        public ModelBonePose()
        {
        }

        public ModelBonePose(string name)
        {
            this.name = name;
            TurnsLegs = true;
        }

        private Animation[] Turns => [RotationX, RotationY, RotationZ];

        private Animation[] Moves => [MoveX, MoveY, MoveZ];

        internal Matrix4x4 GetRotation(in FrameContext time)
        {
            var turn = GetTurn(time);

            return Rotation3D.ForObject(turn.X, turn.Y, turn.Z);
        }

        internal Vector3 GetTurn(in FrameContext time) => new(RotationX.GetFloat(time), RotationY.GetFloat(time), RotationZ.GetFloat(time));

        internal Vector3 GetMove(in FrameContext time) => new(MoveX.GetFloat(time), MoveY.GetFloat(time), MoveZ.GetFloat(time));

        internal BoneValues ValuesAt(in FrameContext time) => new(GetTurn(time), GetMove(time), TurnsLegs);

        internal void Reset()
        {
            foreach (var value in Turns.Concat(Moves))
                value.Reset();

            TurnsLegs = true;
        }

        internal bool IsUntouched => !Swings && TurnsLegs && Turns.Concat(Moves).All(value => value.Values.Count == 1 && value.Values[0].Value == 0);

        internal ModelBonePose Copied(string name)
        {
            var made = new ModelBonePose(name) { Swings = Swings, TurnsLegs = TurnsLegs };

            foreach (var (onto, from) in made.Turns.Concat(made.Moves).Zip(Turns.Concat(Moves)))
                onto.CopyFrom(from);

            return made;
        }

        protected override IEnumerable<IAnimatable> GetAnimatables() => [RotationX, RotationY, RotationZ, MoveX, MoveY, MoveZ];
    }
}
