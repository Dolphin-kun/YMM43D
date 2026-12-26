using System.Collections.Concurrent;
using System.Numerics;
using YMM43D.Player;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Project.Shape.Modifiers
{
    internal static class BooleanTargets
    {
        public static Func<string, int, BooleanTarget?>? Resolve(GroupLookup groups, IVideoItem owner, Shape3DParameter self)
        {
            if (!Matrix4x4.Invert(Place(owner, self), out var back))
                return null;

            var found = new ConcurrentDictionary<(string Id, int Layer), BooleanTarget?>();

            return (id, layer) => found.GetOrAdd((id, layer), Find);

            BooleanTarget? Find((string Id, int Layer) key)
            {
                var picked = key.Id.Length > 0
                    ? ItemLookup.Find(groups.Alive, key.Id, owner)
                    : groups.Alive.FirstOrDefault(item => key.Layer > 0 && item.Layer == key.Layer);

                if (picked is not ShapeItem { ShapeParameter: Shape3DParameter other } item || ReferenceEquals(other, self))
                    return null;

                return new BooleanTarget(other.BareMesh(groups.TimeOf(item)), Place(item, other) * back);
            }

            Matrix4x4 Place(IVideoItem item, Shape3DParameter shape)
            {
                var time = groups.TimeOf(item);

                return shape.GetLocalMatrix(time) * ItemPlacement.GetWorldMatrix(item, time) * groups.GetTransform(item);
            }
        }
    }
}
