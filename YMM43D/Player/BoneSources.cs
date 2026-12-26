using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Models;
using YMM43D.Project.Model;
using YMM43D.Project.Tachie;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    internal static class BoneSources
    {
        public static IBoneSource? Of(IItem item) => item switch
        {
            ShapeItem { ShapeParameter: IBoneSource source } => source,
            TachieItem { Character.TachieCharacterParameter: Model3DCharacterParameter character, TachieItemParameter: Model3DItemParameter standing }
                when ModelLibrary.Find(character.File) is { } model => new TachieLook(model, character, [], standing, standing.Springs, TimeSpan.Zero, []),
            _ => null,
        };

        public static ModelData? ModelOf(IItem item) => Of(item)?.Model;

        public static Matrix4x4? ShiftOf(this IBoneSource source, string bone, in FrameContext time)
            => source.Model is { HasBones: true } model && model.Rig.Find(bone) is >= 0 and var index
                ? model.Rig.ShiftOf(index, source.GetPose(time), source.GetFit(time))
                : null;

        public static Vector3? HeadOf(this IBoneSource source, string bone, in FrameContext time)
            => source.Model is { HasBones: true } model && model.Rig.Find(bone) is >= 0 and var index
                ? model.Rig.PlaceOf(index, source.GetFit(time))
                : null;
    }
}
