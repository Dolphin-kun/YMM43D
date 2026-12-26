using YMM43D.Project.Items;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool
{
    internal static class ItemValues
    {
        private const double Room = 1000;
        private const double DeepRoom = 5000;
        private const double LargestScale = 400;

        public static IReadOnlyList<ItemValue> Of(IItem item) => item switch
        {
            CameraItem camera => OfCamera(camera),
            LightItem light => OfLight(light),
            IVideoItem video => OfVideo(video),
            _ => [],
        };

        private static List<ItemValue> OfVideo(IVideoItem item)
        {
            List<ItemValue> values = [.. Place("位置", item.X, item.Y, item.Z), Turn("回転", item.Rotation)];

            if (ItemRotation.Find(item) is { } rotation)
                values.AddRange([Turn("回転X", rotation.RotationX), Turn("回転Y", rotation.RotationY), Turn("回転Z", rotation.RotationZ)]);

            values.Add(Scale("拡大率", item.Zoom));

            if (ItemScale3D.Find(item) is { } scale)
                values.AddRange([Scale("拡大X", scale.ScaleX), Scale("拡大Y", scale.ScaleY), Scale("拡大Z", scale.ScaleZ)]);

            return values;
        }

        private static List<ItemValue> OfCamera(CameraItem camera)
        {
            var values = new List<ItemValue>();

            if (camera.HasPosition)
                values.AddRange(Place("位置", camera.X, camera.Y, camera.Z));

            if (camera.HasTarget)
                values.AddRange(Place("注目", camera.TargetX, camera.TargetY, camera.TargetZ));

            if (camera.AimsByOrbit)
                values.Add(new ItemValue("距離", "px", 100, DeepRoom, camera.Distance));

            if (camera.HasAngles)
                values.AddRange([Turn("水平回転", camera.Yaw), Turn("垂直回転", camera.Pitch, 90)]);

            values.Add(Turn("傾き", camera.Roll));

            return values;
        }

        private static List<ItemValue> OfLight(LightItem light)
        {
            var values = new List<ItemValue>();

            if (light.IsPlaced)
                values.AddRange(Place("位置", light.X, light.Y, light.Z));

            if (light.IsAimed)
                values.AddRange([Turn("水平角", light.Yaw), Turn("垂直角", light.Pitch, 90)]);

            return values;
        }

        private static ItemValue[] Place(string name, Animation x, Animation y, Animation z) =>
        [
            new(name + "X", "px", -Room, Room, x),
            new(name + "Y", "px", -Room, Room, y),
            new(name + "Z", "px", -Room, Room, z),
        ];

        private static ItemValue Turn(string name, Animation animation, double reach = 180) => new(name, "°", -reach, reach, animation);

        private static ItemValue Scale(string name, Animation animation) => new(name, "%", 0, LargestScale, animation);
    }
}
