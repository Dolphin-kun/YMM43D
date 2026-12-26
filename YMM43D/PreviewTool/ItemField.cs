using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool
{
    internal sealed class ItemField(in ItemValue source, Action<string, double> changed) : Bindable
    {
        private double shown;

        public string Name { get; } = source.Name;

        public string Unit { get; } = source.Unit;

        public double Low { get; } = source.Low;

        public double High { get; } = source.High;

        public double Smallest { get; } = source.Animation.MinValue;

        public double Largest { get; } = source.Animation.MaxValue;

        public double Value
        {
            get => Math.Round(shown, 2);
            set
            {
                Show(value);
                changed(Name, value);
            }
        }

        public void Show(double value) => Set(ref shown, value, nameof(Value));
    }
}
