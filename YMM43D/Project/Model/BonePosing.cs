using System.Collections.Immutable;
using YMM43D.Graphics.Models;

namespace YMM43D.Project.Model
{
    internal sealed class BonePosing
    {
        private int bone = -1;

        public event EventHandler? Changed;

        public string Chosen { get; private set; } = string.Empty;

        public ImmutableList<ModelBonePose>? Draft { get; set; }

        public void Choose(string name, int index = -1)
        {
            if (name == Chosen && (index < 0 || index == bone))
                return;

            Chosen = name;
            bone = index;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public int IndexIn(ModelData model)
        {
            if (Chosen.Length == 0)
                return -1;

            return bone >= 0 && bone < model.Bones.Length && model.Bones[bone].Name == Chosen ? bone : model.Rig.Find(Chosen);
        }
    }
}
