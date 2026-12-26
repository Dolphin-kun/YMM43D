using YMM43D.Commons;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private float snapStep = SnapGrid.DefaultStep;
        private SelectShape selectShape = SelectShape.Box;
        private PivotPoint pivot = PivotPoint.Median;
        private ProportionalFalloff falloff = ProportionalFalloff.Smooth;
        private SnapTargets snapTargets = SnapTargets.Increment;
        private SnapBase snapBase = SnapBase.Closest;

        public bool DrivesSceneCamera
        {
            get;
            set
            {
                if (!Set(ref field, value))
                    return;

                if (value)
                    EnsureSceneCamera();

                freeCamera.Invalidate();
            }
        }

        public bool InsertsKeyFrame { get; set => Set(ref field, value); }

        public bool ShowsGrid { get; set => Set(ref field, value); } = true;

        public bool ShowsMesh { get; set => Set(ref field, value); }

        public bool IsOrthographic { get; set => Set(ref field, value); }

        public bool UsesLocalSpace { get; set => Set(ref field, value); }

        public bool IsXRay { get; set => Set(ref field, value); }

        public bool IsProportional { get; set => Set(ref field, value); }

        public bool ConnectsProportional { get; set => Set(ref field, value); }

        public bool SnapsToGrid { get; set => Set(ref field, value); }

        public bool SelectsByBox
        {
            get => selectShape is SelectShape.Box;
            set => ChooseShape(value, SelectShape.Box);
        }

        public bool SelectsByLasso
        {
            get => selectShape is SelectShape.Lasso;
            set => ChooseShape(value, SelectShape.Lasso);
        }

        public bool SelectsByCircle
        {
            get => selectShape is SelectShape.Circle;
            set => ChooseShape(value, SelectShape.Circle);
        }

        private void ChooseShape(bool chosen, SelectShape wanted) => Choose(ref selectShape, chosen, wanted, nameof(SelectsByBox), nameof(SelectsByLasso), nameof(SelectsByCircle));

        public bool PivotsAtMedian
        {
            get => pivot is PivotPoint.Median;
            set => ChoosePivot(value, PivotPoint.Median);
        }

        public bool PivotsAtBounds
        {
            get => pivot is PivotPoint.Bounds;
            set => ChoosePivot(value, PivotPoint.Bounds);
        }

        public bool PivotsAtCursor
        {
            get => pivot is PivotPoint.Cursor;
            set => ChoosePivot(value, PivotPoint.Cursor);
        }

        public bool PivotsIndividually
        {
            get => pivot is PivotPoint.Individual;
            set => ChoosePivot(value, PivotPoint.Individual);
        }

        public bool PivotsAtActive
        {
            get => pivot is PivotPoint.Active;
            set => ChoosePivot(value, PivotPoint.Active);
        }

        private void ChoosePivot(bool chosen, PivotPoint wanted) => Choose(ref pivot, chosen, wanted, nameof(PivotsAtMedian), nameof(PivotsAtBounds), nameof(PivotsAtCursor), nameof(PivotsIndividually), nameof(PivotsAtActive));

        public bool FallsSmooth
        {
            get => falloff is ProportionalFalloff.Smooth;
            set => ChooseFalloff(value, ProportionalFalloff.Smooth);
        }

        public bool FallsSphere
        {
            get => falloff is ProportionalFalloff.Sphere;
            set => ChooseFalloff(value, ProportionalFalloff.Sphere);
        }

        public bool FallsRoot
        {
            get => falloff is ProportionalFalloff.Root;
            set => ChooseFalloff(value, ProportionalFalloff.Root);
        }

        public bool FallsInverseSquare
        {
            get => falloff is ProportionalFalloff.InverseSquare;
            set => ChooseFalloff(value, ProportionalFalloff.InverseSquare);
        }

        public bool FallsSharp
        {
            get => falloff is ProportionalFalloff.Sharp;
            set => ChooseFalloff(value, ProportionalFalloff.Sharp);
        }

        public bool FallsLinear
        {
            get => falloff is ProportionalFalloff.Linear;
            set => ChooseFalloff(value, ProportionalFalloff.Linear);
        }

        public bool FallsConstant
        {
            get => falloff is ProportionalFalloff.Constant;
            set => ChooseFalloff(value, ProportionalFalloff.Constant);
        }

        public bool FallsRandom
        {
            get => falloff is ProportionalFalloff.Random;
            set => ChooseFalloff(value, ProportionalFalloff.Random);
        }

        private void ChooseFalloff(bool chosen, ProportionalFalloff wanted) => Choose(ref falloff, chosen, wanted, nameof(FallsSmooth), nameof(FallsSphere), nameof(FallsRoot), nameof(FallsInverseSquare), nameof(FallsSharp), nameof(FallsLinear), nameof(FallsConstant), nameof(FallsRandom));

        public bool SnapsToIncrement
        {
            get => (snapTargets & SnapTargets.Increment) != 0;
            set => ToggleTarget(value, SnapTargets.Increment);
        }

        public bool SnapsToVertex
        {
            get => (snapTargets & SnapTargets.Vertex) != 0;
            set => ToggleTarget(value, SnapTargets.Vertex);
        }

        public bool SnapsToEdge
        {
            get => (snapTargets & SnapTargets.Edge) != 0;
            set => ToggleTarget(value, SnapTargets.Edge);
        }

        public bool SnapsToFace
        {
            get => (snapTargets & SnapTargets.Face) != 0;
            set => ToggleTarget(value, SnapTargets.Face);
        }

        private void ToggleTarget(bool wanted, SnapTargets target)
        {
            snapTargets = wanted ? snapTargets | target : snapTargets & ~target;

            OnPropertyChanged(nameof(SnapsToIncrement));
            OnPropertyChanged(nameof(SnapsToVertex));
            OnPropertyChanged(nameof(SnapsToEdge));
            OnPropertyChanged(nameof(SnapsToFace));
        }

        public bool SnapsFromCenter
        {
            get => snapBase is SnapBase.Center;
            set => ChooseBase(value, SnapBase.Center);
        }

        public bool SnapsFromClosest
        {
            get => snapBase is SnapBase.Closest;
            set => ChooseBase(value, SnapBase.Closest);
        }

        public bool SnapsFromActive
        {
            get => snapBase is SnapBase.Active;
            set => ChooseBase(value, SnapBase.Active);
        }

        private void ChooseBase(bool chosen, SnapBase wanted) => Choose(ref snapBase, chosen, wanted, nameof(SnapsFromCenter), nameof(SnapsFromClosest), nameof(SnapsFromActive));

        public bool SnapsEvery10
        {
            get => snapStep == 10f;
            set => ChooseStep(value, 10f);
        }

        public bool SnapsEvery50
        {
            get => snapStep == 50f;
            set => ChooseStep(value, 50f);
        }

        public bool SnapsEvery100
        {
            get => snapStep == 100f;
            set => ChooseStep(value, 100f);
        }

        private void ChooseStep(bool chosen, float wanted) => Choose(ref snapStep, chosen, wanted, nameof(SnapsEvery10), nameof(SnapsEvery50), nameof(SnapsEvery100));

        private void Choose<T>(ref T current, bool chosen, T wanted, params string[] names)
        {
            if (chosen)
                current = wanted;

            foreach (var name in names)
                OnPropertyChanged(name);
        }

        private void CyclePivot() => ChoosePivot(true, Next(pivot));

        private void CycleFalloff() => ChooseFalloff(true, Next(falloff));

        private void CycleSelectShape() => ChooseShape(true, Next(selectShape));

        private static T Next<T>(T current) where T : struct, Enum
        {
            var all = Enum.GetValues<T>();

            return all[(Array.IndexOf(all, current) + 1) % all.Length];
        }
    }
}
