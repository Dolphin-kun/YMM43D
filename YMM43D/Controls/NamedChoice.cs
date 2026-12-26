namespace YMM43D.Controls
{
    public record NamedChoice<T>(T Value, string Name);

    public static class NamedChoice
    {
        public static IReadOnlyList<NamedChoice<string>> Optional(string none, IEnumerable<string?> names) => [new(string.Empty, none), .. names.OfType<string>().Where(name => name.Length > 0).Distinct().Select(name => new NamedChoice<string>(name, name))];
    }
}
