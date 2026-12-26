using System.ComponentModel;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.Bones
{
    public sealed class BonePoseViewModel : Bindable
    {
        private IReadOnlyList<IBoneHost> hosts = [];
        private ModelBonePose[] poses = [];
        private bool[] added = [];

        public Animation[] RotationX { get; private set; } = [];

        public Animation[] RotationY { get; private set; } = [];

        public Animation[] RotationZ { get; private set; } = [];

        public Animation[] MoveX { get; private set; } = [];

        public Animation[] MoveY { get; private set; } = [];

        public Animation[] MoveZ { get; private set; } = [];

        public bool HasBone { get; private set => Set(ref field, value); }

        public bool CanMove { get; private set => Set(ref field, value); }

        public bool HasLegs { get; private set => Set(ref field, value); }

        public bool TurnsLegs
        {
            get => poses is [{ TurnsLegs: true }, ..];
            set
            {
                foreach (var pose in poses)
                    pose.TurnsLegs = value;
            }
        }

        public bool Swings
        {
            get => poses is [{ Swings: true }, ..];
            set
            {
                foreach (var pose in poses)
                    pose.Swings = value;
            }
        }

        internal void Show(IReadOnlyList<IBoneHost> shown, string name)
        {
            var made = name.Length == 0 ? [] : shown.Select(host => host.PoseOf(name) ?? Draft(host, name)).ToArray();

            hosts = shown;
            HasBone = made.Length > 0;
            CanMove = shown.Any(host => host.Model is { } model && model.Rig.Named(name).Any(model.Rig.CanMove));
            HasLegs = shown.Any(host => host.Model is { } model && model.Rig.Named(name).Any(model.Rig.IsCarrier));

            if (!made.SequenceEqual(poses))
            {
                foreach (var pose in poses)
                    PropertyChangedEventManager.RemoveHandler(pose, Pose_PropertyChanged, string.Empty);

                foreach (var pose in made)
                    PropertyChangedEventManager.AddHandler(pose, Pose_PropertyChanged, string.Empty);

                poses = made;
                RotationX = [.. poses.Select(pose => pose.RotationX)];
                RotationY = [.. poses.Select(pose => pose.RotationY)];
                RotationZ = [.. poses.Select(pose => pose.RotationZ)];
                MoveX = [.. poses.Select(pose => pose.MoveX)];
                MoveY = [.. poses.Select(pose => pose.MoveY)];
                MoveZ = [.. poses.Select(pose => pose.MoveZ)];

                foreach (var row in (string[])[nameof(RotationX), nameof(RotationY), nameof(RotationZ), nameof(MoveX), nameof(MoveY), nameof(MoveZ)])
                    OnPropertyChanged(row);
            }

            RefreshToggles();
        }

        public void Take()
        {
            added = new bool[poses.Length];

            for (var i = 0; i < poses.Length; i++)
            {
                if (hosts[i].PoseOf(poses[i].Name) is not null)
                    continue;

                added[i] = true;
                hosts[i].Poses = hosts[i].Poses.Add(poses[i]);
            }
        }

        public void Release()
        {
            for (var i = 0; i < added.Length; i++)
            {
                if (added[i])
                    hosts[i].DropBoneIfUntouched(poses[i].Name);
            }

            added = [];
        }

        private void Pose_PropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshToggles();

        private void RefreshToggles()
        {
            OnPropertyChanged(nameof(Swings));
            OnPropertyChanged(nameof(TurnsLegs));
        }

        private ModelBonePose Draft(IBoneHost host, string name)
        {
            for (var i = 0; i < poses.Length; i++)
            {
                if (ReferenceEquals(hosts[i], host) && poses[i].Name == name && poses[i].IsUntouched)
                    return poses[i];
            }

            return new ModelBonePose(name);
        }
    }
}
