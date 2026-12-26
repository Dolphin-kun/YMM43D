namespace YMM43D.Graphics.Models.Presets
{
    internal sealed class ModelPresets(ModelData model)
    {
        private readonly HumanBody? body = HumanBody.Of(model);
        private readonly Dictionary<string, ModelAnimation> made = [];

        public IEnumerable<string> Names => body is null ? [] : PresetMotions.All.Select(motion => motion.Name);

        public ModelAnimation? Find(string name)
        {
            if (body is null || PresetMotions.All.FirstOrDefault(motion => motion.Name == name) is not { } found)
                return null;

            lock (made)
                return made.TryGetValue(name, out var known) ? known : made[name] = MotionBaker.Bake(body, found);
        }
    }
}
