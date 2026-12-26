using System.Numerics;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.Posing
{
    internal readonly record struct PreviewBone(BoneRig Rig, int Index, Vector3 Position, Vector3 Tail, Vector3? LinkedFrom, bool IsShown)
    {
        public IVideoItem Item => Rig.Item;

        public IBoneHost Host => Rig.Host;

        public int Parent => Rig.Model.Bones[Index].Parent;

        public string Name => Rig.Model.Bones[Index].Name;

        public string ParentName => Parent >= 0 ? Rig.Model.Bones[Parent].Name : string.Empty;
    }
}
