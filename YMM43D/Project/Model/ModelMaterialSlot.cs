using YMM43D.Graphics.Models;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Project.Model
{
    public class ModelMaterialSlot : Animatable
    {
        internal const double DefaultCutoff = 0.5;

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

        public string Texture { get => texture; set => Set(ref texture, value ?? string.Empty); }
        private string texture = string.Empty;

        public ModelSlotBlend Blend { get; set => Set(ref field, value, nameof(Blend), nameof(IsMask)); } = ModelSlotBlend.Model;

        public bool IsMask => Blend == ModelSlotBlend.Mask;

        public double Cutoff { get; set => Set(ref field, Math.Clamp(value, 0, 1)); } = DefaultCutoff;

        internal (ModelBlend Blend, float Cutoff)? Override => Blend switch
        {
            ModelSlotBlend.Opaque => (ModelBlend.Opaque, 0f),
            ModelSlotBlend.Mask => (ModelBlend.Mask, (float)Cutoff),
            ModelSlotBlend.Blend => (ModelBlend.Blend, 0f),
            _ => null,
        };

        public ModelMaterialSlot()
        {
        }

        public ModelMaterialSlot(string name, string texture = "")
        {
            this.name = name;
            this.texture = texture;
        }

        internal void Reset()
        {
            Texture = string.Empty;
            Blend = ModelSlotBlend.Model;
            Cutoff = DefaultCutoff;
        }

        protected override IEnumerable<IAnimatable> GetAnimatables() => [];
    }
}
