using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool
{
    internal sealed class ItemFields : Bindable
    {
        public event Action<string, double>? Changed;

        public string Name { get; private set => Set(ref field, value); } = string.Empty;

        public bool CanEdit { get; private set => Set(ref field, value); }

        public IReadOnlyList<ItemField> Fields { get; private set => Set(ref field, value, nameof(Fields), nameof(HasItem)); } = [];

        public bool HasItem => Fields.Count > 0;

        public void Show(string name, bool canEdit, IReadOnlyList<ItemValue> values, in FrameContext time)
        {
            Name = name;
            CanEdit = canEdit;

            if (!values.Select(value => value.Name).SequenceEqual(Fields.Select(field => field.Name)))
                Fields = [.. values.Select(value => new ItemField(value, (part, wanted) => Changed?.Invoke(part, wanted)))];

            for (var i = 0; i < values.Count; i++)
                Fields[i].Show(values[i].Animation.GetValue(time));
        }

        public void Clear() => Show(string.Empty, false, [], default);
    }
}
