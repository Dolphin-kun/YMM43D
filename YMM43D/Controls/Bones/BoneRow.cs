using System.Windows;

namespace YMM43D.Controls.Bones
{
    public sealed record BoneRow(string Name, int Depth, bool IsUntouched = false)
    {
        private const double Step = 12;
        private const double Faint = 0.5;

        public string Label => Name.Length > 0 ? Name : "アイテム全体";

        public Thickness Indent => new(Depth * Step, 0, 0, 0);

        public double Opacity => IsUntouched ? Faint : 1;
    }
}
