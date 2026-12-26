using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelExpressions
{
    public sealed record ExpressionRow(string Name, Animation[] Weights)
    {
        public bool IsUsed => Weights.Any(weight => weight.AnimationType is not AnimationType.なし || weight.GetFirstValue() != 0);
    }
}
