using YMM43D.Graphics.Models;

namespace YMM43D.Controls.Bones
{
    public sealed class BoneTree
    {
        public static readonly BoneTree Empty = new(null);

        private readonly Dictionary<string, int> order = [];
        private readonly Dictionary<string, string> parents = [];

        public IReadOnlyList<string> Names { get; } = [];

        public IReadOnlyList<string> MainNames { get; } = [];

        private BoneTree(ModelData? model)
        {
            if (model is null)
                return;

            var bones = model.Bones;
            var main = new HashSet<string>();

            for (var i = 0; i < bones.Length; i++)
            {
                if (model.Rig.IsMain(i))
                    main.Add(bones[i].Name);

                if (order.TryAdd(bones[i].Name, i) && bones[i].Parent >= 0 && bones[i].Parent < bones.Length)
                    parents[bones[i].Name] = bones[bones[i].Parent].Name;
            }

            Names = [.. order.Where(bone => !bones[bone.Value].IsHidden || main.Contains(bone.Key)).Select(bone => bone.Key)];
            MainNames = [.. order.Keys.Where(main.Contains)];
        }

        public static BoneTree Of(ModelData? model) => model is null ? Empty : new BoneTree(model);

        public IReadOnlyList<BoneRow> Rows(IEnumerable<string> names, IReadOnlySet<string>? touched = null)
        {
            var listed = names.OrderBy(name => order.GetValueOrDefault(name, int.MaxValue)).ToArray();
            var set = listed.ToHashSet();

            return [.. listed.Select(name => new BoneRow(name, DepthOf(name, set), touched?.Contains(name) is false))];
        }

        private int DepthOf(string name, HashSet<string> listed)
        {
            var depth = 0;

            for (var guard = 0; guard <= order.Count && parents.TryGetValue(name, out var parent); guard++)
            {
                if (listed.Contains(parent))
                    depth++;

                name = parent;
            }

            return depth;
        }
    }
}
