using YMM43D.Player;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ItemPicker
{
    public sealed class ItemPickerViewModel : Bindable
    {
        private readonly ItemProperty[] properties;
        private readonly bool excludesDescendants;

        public event EventHandler? BeginEdit;

        public event EventHandler? EndEdit;

        public IReadOnlyList<NamedChoice<string>> Choices { get; private set => Set(ref field, value); } = [];

        public string Selected
        {
            get => properties.Length > 0 ? properties[0].GetValue<string>() ?? string.Empty : string.Empty;
            set
            {
                if (value is null || value == Selected)
                    return;

                BeginEdit?.Invoke(this, EventArgs.Empty);

                foreach (var property in properties)
                    property.SetValue(value);

                EndEdit?.Invoke(this, EventArgs.Empty);
                OnPropertyChanged(nameof(Selected));
            }
        }

        public ItemPickerViewModel(ItemProperty[] properties, bool excludesDescendants)
        {
            this.properties = properties;
            this.excludesDescendants = excludesDescendants;
            Refresh();
        }

        public void Refresh()
        {
            var selves = properties.Select(property => property.PropertyOwner is IVideoEffect effect ? TimelineLookup.OwnerOf(effect) : property.Item).OfType<IItem>().ToArray();
            var owners = excludesDescendants ? properties.Select(property => property.PropertyOwner).OfType<ShapeParameter3DBase>().ToArray() : [];
            var byId = owners.Length > 0 && selves.FirstOrDefault() is { } first && TimelineLookup.Holding(first) is { } timeline
                ? timeline.Items.OfType<ShapeItem>().Select(item => item.ShapeParameter).OfType<ShapeParameter3DBase>().GroupBy(shape => shape.ItemId).ToDictionary(group => group.Key, group => group.First())
                : [];

            Choices = ItemChoices.Build(selves, [Selected], shape => !owners.Any(owner => Descends(shape, owner, byId)));
            OnPropertyChanged(nameof(Selected));
        }

        private static bool Descends(ShapeParameter3DBase shape, ShapeParameter3DBase ancestor, Dictionary<string, ShapeParameter3DBase> byId)
        {
            var at = shape;

            for (var depth = 0; depth <= byId.Count; depth++)
            {
                if (ReferenceEquals(at, ancestor) || at.ItemId == ancestor.ItemId)
                    return true;

                if (!at.HasParent || !byId.TryGetValue(at.ParentId, out var parent))
                    return false;

                at = parent;
            }

            return false;
        }
    }
}
