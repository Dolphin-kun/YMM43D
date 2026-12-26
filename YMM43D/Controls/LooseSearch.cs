using System.Globalization;

namespace YMM43D.Controls
{
    public static class LooseSearch
    {
        private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

        public static bool Has(string text, string word) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, word, Loose) >= 0;
    }
}
