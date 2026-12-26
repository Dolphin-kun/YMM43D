using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Text;
using YMM43D.Commons;

namespace YMM43D.Graphics.Models
{
    public static class PmxModelLoader
    {
        public const float Scale = 0.08f;

        private const float SunLevel = 154f / 255f;
        private const float LongestTail = 0.2f;
        private const float SpringStiffness = 0.4f;
        private const float SpringWeight = 0.25f;
        private const float JointGive = MathF.PI / 180f;

        private static readonly Vector3[] SharedShades =
        [
            new Vector3(205f, 205f, 205f) / 255f,
            new Vector3(245f, 225f, 225f) / 255f,
            new Vector3(154f, 154f, 154f) / 255f,
            new Vector3(248f, 239f, 235f) / 255f,
            new Vector3(255f, 231f, 221f) / 255f,
            new Vector3(195f, 172f, 3f) / 255f,
        ];

        public static ModelData Load(string path)
        {
            var full = Path.GetFullPath(path);

            return new Reader(File.ReadAllBytes(full), Path.GetDirectoryName(full) ?? string.Empty).Read();
        }

        private sealed class Reader(byte[] data, string directory)
        {
            private readonly ModelBuilder builder = new();

            private int at;
            private bool wide;
            private int extraUvs;
            private int vertexSize;
            private int textureSize;
            private int materialSize;
            private int boneSize;
            private int morphSize;
            private int bodySize;

            private readonly List<string> texturePaths = [];
            private readonly Dictionary<int, int> images = [];
            private readonly Dictionary<int, Toon> toons = [];
            private readonly List<Vector3> bonePlaces = [];

            private readonly record struct Toon(Vector3 Shade, float ShadeEdge, float LitEdge);

            private readonly record struct Body(int Bone, int Group, int Hits, float Thickness, Vector3[] Touches, bool Moves, bool IsBall, ModelSpringCollider? Shape)
            {
                public bool Sees(Body other) => (Hits >> other.Group & 1) != 0;
            }

            public ModelData Read()
            {
                builder.Root = Matrix4x4.CreateScale(Scale);

                ReadHeader();
                ReadVertices();

                var indices = ReadIndices();

                ReadTextures();
                ReadMaterials(indices);
                ReadBones();
                ReadMorphs();

                try
                {
                    ReadPhysics();
                }
                catch (Exception error) when (error is InvalidDataException or ArgumentException or IndexOutOfRangeException)
                {
                    Trace.TraceWarning($"[YMM43D] pmx の剛体を読めなかったので、揺れものなしで読み込みます。{error.Message}");
                }

                return builder.Build();
            }

            private void ReadHeader()
            {
                if (data.Length < 36 || Encoding.ASCII.GetString(data, 0, 4) != "PMX ")
                {
                    throw new InvalidDataException("pmx のしるしがありません。pmd には対応していないので、PmxEditor で pmx にしてください。");
                }

                at = 4;

                var version = Single();

                if (version < 2f)
                    throw new InvalidDataException($"pmx {version:F1} には対応していません。2.0 以降にしてください。");

                var count = data[at++];

                if (count < 8 || at + count > data.Length)
                    throw new InvalidDataException("pmx の設定が足りません。");

                wide = data[at] == 0;
                extraUvs = data[at + 1];
                vertexSize = data[at + 2];
                textureSize = data[at + 3];
                materialSize = data[at + 4];
                boneSize = data[at + 5];
                morphSize = data[at + 6];
                bodySize = data[at + 7];

                at += count;

                for (var i = 0; i < 4; i++)
                    Text();
            }

            private void ReadVertices()
            {
                var count = Integer();

                if (count < 0)
                    throw new InvalidDataException("pmx の頂点の数がおかしいです。");

                for (var i = 0; i < count; i++)
                {
                    var position = Place();
                    var normal = Place();
                    var uv = new Vector2(Single(), Single());

                    at += extraUvs * 16;

                    var influence = Weights();

                    Single();

                    builder.AddVertex(position, normal, uv, Vector4.One, influence);
                }
            }

            private ModelInfluence Weights()
            {
                switch (data[at++])
                {
                    case 0:
                        return new ModelInfluence(Bone(), 0, 0, 0, new Vector4(1f, 0f, 0f, 0f));

                    case 1:
                        {
                            var first = Bone();
                            var second = Bone();
                            var weight = Single();

                            return Pick(first, second, 0, 0, new Vector4(weight, 1f - weight, 0f, 0f));
                        }

                    case 2:
                    case 4:
                        {
                            var one = Bone();
                            var two = Bone();
                            var three = Bone();
                            var four = Bone();

                            return Pick(one, two, three, four,
                                new Vector4(Single(), Single(), Single(), Single()));
                        }

                    case 3:
                        {
                            var first = Bone();
                            var second = Bone();
                            var weight = Single();

                            at += 36;

                            return Pick(first, second, 0, 0, new Vector4(weight, 1f - weight, 0f, 0f));
                        }

                    default:
                        throw new InvalidDataException("pmx の重みの付け方に対応していません。");
                }
            }

            private static ModelInfluence Pick(ushort one, ushort two, ushort three, ushort four, in Vector4 weights)
            {
                var total = weights.X + weights.Y + weights.Z + weights.W;

                return total > 1e-6f
                    ? new ModelInfluence(one, two, three, four, weights / total)
                    : new ModelInfluence(one, 0, 0, 0, new Vector4(1f, 0f, 0f, 0f));
            }

            private int[] ReadIndices()
            {
                var count = Integer();
                var made = new int[Math.Max(count, 0)];

                for (var i = 0; i < made.Length; i++)
                    made[i] = VertexAt();

                return made;
            }

            private void ReadTextures()
            {
                var count = Integer();

                for (var i = 0; i < count; i++)
                    texturePaths.Add(Text());
            }

            private void ReadMaterials(int[] indices)
            {
                var count = Integer();
                var start = 0;

                for (var i = 0; i < count; i++)
                {
                    var name = Text();

                    Text();

                    var diffuse = Raw();
                    var alpha = Single();
                    var gloss = Raw();
                    var shine = Single();
                    var ambient = Raw();

                    at += 1;
                    at += 20;

                    var texture = Index(textureSize);
                    var sphere = Index(textureSize);
                    var mode = data[at++];
                    var isShared = data[at++] == 1;
                    var toon = isShared ? SharedToon(data[at++]) : ToonOf(Index(textureSize));

                    Text();

                    var span = Integer();
                    var isClear = alpha < 0.99f;

                    builder.BeginPart(
                        new Vector4(Vector3.Min(diffuse * SunLevel + ambient, Vector3.One), alpha),
                        ImageOf(texture),
                        $"#{i}",
                        name.Length > 0 ? name : ModelData.NoMaterial,
                        isClear ? ModelBlend.Blend : ModelBlend.Opaque,
                        isClear ? 0f : 0.5f,
                        false,
                        new ModelSurface
                        {
                            Roughness = shine > 0f ? Math.Clamp(1f - shine / 100f, 0.05f, 1f) : 1f,
                            Specular = MathF.Max(gloss.X, MathF.Max(gloss.Y, gloss.Z)),
                            Shade = toon.Shade,
                            ShadeEdge = toon.ShadeEdge,
                            LitEdge = toon.LitEdge,
                            IsCel = true,
                            SphereImage = mode is 1 or 2 ? ImageOf(sphere) : -1,
                            SphereAdds = mode == 2,
                        });

                    for (var k = start; k + 2 < start + span && k + 2 < indices.Length; k += 3)
                        builder.AddTriangle((uint)indices[k], (uint)indices[k + 2], (uint)indices[k + 1]);

                    start += span;
                }
            }

            private static Toon SharedToon(int number) => new(number < SharedShades.Length ? SharedShades[number] : Vector3.One, -0.1f, 0.1f);

            private Toon ToonOf(int texture)
            {
                if (toons.TryGetValue(texture, out var known))
                    return known;

                return toons[texture] = Decode(texture) is { } image ? ToonOf(image) : new Toon(Vector3.One, 0f, 1f);
            }

            private static Toon ToonOf(ModelImage image)
            {
                var light = RowOf(0);
                var shade = RowOf(image.Height - 1);
                var depth = Vector3.Distance(light, shade);
                var shades = Enumerable.Range(0, image.Height).Select(row => Vector3.Distance(light, RowOf(row))).ToArray();
                var litEdge = FacingOf(Array.FindIndex(shades, far => far >= depth * 0.1f));
                var shadeEdge = FacingOf(Array.FindIndex(shades, far => far >= depth * 0.9f));

                return new Toon(shade, MathF.Min(shadeEdge, litEdge - ModelSurface.LeastRamp), litEdge);

                Vector3 RowOf(int row)
                {
                    var pixel = image.Pixels.AsSpan(row * image.Width * 4, 4);

                    return pixel[3] > 0 ? new Vector3(pixel[2], pixel[1], pixel[0]) / pixel[3] : Vector3.One;
                }

                float FacingOf(int row) => 1f - (row + 0.5f) / image.Height * 2f;
            }

            private int ImageOf(int texture)
            {
                if (images.TryGetValue(texture, out var known))
                    return known;

                return images[texture] = PathOf(texture) is { } path ? builder.AddImage(texturePaths[texture], () => ModelImageDecoder.DecodeFile(path)) : -1;
            }

            private string? PathOf(int texture)
            {
                if (texture < 0 || texture >= texturePaths.Count)
                    return null;

                var path = Path.Combine(directory, texturePaths[texture].Replace('\\', Path.DirectorySeparatorChar));

                if (File.Exists(path))
                    return path;

                Trace.TraceWarning($"[YMM43D] pmx の画像 {texturePaths[texture]} が見つかりません。");

                return null;
            }

            private ModelImage? Decode(int texture)
            {
                if (PathOf(texture) is not { } path)
                    return null;

                try
                {
                    return ModelImageDecoder.DecodeFile(path);
                }
                catch (Exception error)
                {
                    FaultLog.Once($"pmx の画像 {texturePaths[texture]} を読み込めませんでした。", error);

                    return null;
                }
            }

            private void ReadBones()
            {
                var count = Integer();
                var parents = new int[Math.Max(count, 0)];
                var layers = new int[parents.Length];
                var tips = new int[parents.Length];
                var tails = new Vector3[parents.Length];

                for (var i = 0; i < count; i++)
                {
                    var name = Text();

                    Text();

                    var place = Place();
                    var parent = Index(boneSize);
                    var layer = Integer();
                    var flags = (ushort)(data[at] | (data[at + 1] << 8));
                    Vector3? turnAxis = null;
                    Matrix4x4? axes = null;

                    at += 2;
                    tips[i] = -1;

                    if ((flags & 0x0001) != 0)
                        tips[i] = Index(boneSize);
                    else
                        tails[i] = Place();

                    if ((flags & 0x0300) != 0)
                    {
                        var from = Index(boneSize);
                        var weight = Single();

                        if (from >= 0 && from < count && from != i)
                        {
                            builder.Inherits.Add(new ModelInherit(i, from, weight, (flags & 0x0100) != 0, (flags & 0x0200) != 0));
                        }
                    }

                    if ((flags & 0x0400) != 0)
                        turnAxis = Direction(Place());

                    if ((flags & 0x0800) != 0)
                        axes = Axes(Place(), Place());

                    if ((flags & 0x2000) != 0)
                        at += 4;

                    if ((flags & 0x0020) != 0)
                        ReadIk(i, count);

                    bonePlaces.Add(place);
                    parents[i] = parent >= 0 && parent < count && parent != i ? parent : -1;
                    layers[i] = layer;

                    builder.Bones.Add(new ModelBone(name, parents[i], Matrix4x4.Identity, Matrix4x4.Identity)
                    {
                        TurnAxis = turnAxis,
                        Axes = axes,
                        IsHidden = (flags & 0x0008) == 0,
                        CanMove = (flags & 0x0004) != 0,
                    });
                }

                var longest = count > 0 ? (bonePlaces.Max(place => place.Y) - bonePlaces.Min(place => place.Y)) * LongestTail : 0f;

                for (var i = 0; i < count; i++)
                {
                    var parent = parents[i];
                    var local = parent >= 0 ? bonePlaces[i] - bonePlaces[parent] : bonePlaces[i];
                    var tail = tips[i] >= 0 && tips[i] < count ? bonePlaces[tips[i]] - bonePlaces[i] : tails[i];

                    builder.Bones[i] = builder.Bones[i] with
                    {
                        Local = Matrix4x4.CreateTranslation(local),
                        InverseBind = Matrix4x4.CreateTranslation(-bonePlaces[i]),
                        ShownTail = tail.Length() is > 0f and var length && length <= longest ? tail : null,
                    };
                }

                foreach (var index in Enumerable.Range(0, count)
                    .OrderBy(one => layers[one])
                    .ThenBy(one => one))
                {
                    builder.BoneOrder.Add(index);
                }
            }

            private static Vector3? Direction(Vector3 value) => value.LengthSquared() > 1e-8f ? Vector3.Normalize(value) : null;

            private static Matrix4x4? Axes(Vector3 along, Vector3 front)
            {
                if (Direction(along) is not { } x || Direction(Vector3.Cross(x, front)) is not { } y)
                    return null;

                var z = Vector3.Cross(x, y);

                return new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
            }

            private void ReadIk(int bone, int bones)
            {
                var target = Index(boneSize);
                var loops = Integer();
                var limit = Single();
                var count = Integer();
                var links = new List<ModelIkLink>(Math.Max(count, 0));

                for (var i = 0; i < count; i++)
                {
                    var link = Index(boneSize);
                    var limited = data[at++] != 0;
                    var lower = limited ? Raw() : Vector3.Zero;
                    var upper = limited ? Raw() : Vector3.Zero;

                    if (link < 0 || link >= bones)
                        continue;

                    links.Add(limited
                        ? new ModelIkLink(link, true, new Vector3(-upper.X, -upper.Y, lower.Z), new Vector3(-lower.X, -lower.Y, upper.Z))
                        : new ModelIkLink(link, false, Vector3.Zero, Vector3.Zero));
                }

                if (target >= 0 && target < bones && links.Count > 0)
                    builder.Iks.Add(new ModelIk(bone, target, Math.Clamp(loops, 1, 64), limit, [.. links]));
            }

            private void ReadMorphs()
            {
                var count = Integer();

                for (var i = 0; i < count; i++)
                {
                    var name = Text();

                    Text();

                    var panel = data[at++];
                    var kind = data[at++];
                    var offsets = Integer();
                    var deltas = kind == 1 ? new List<ModelMorphDelta>(Math.Max(offsets, 0)) : null;

                    for (var k = 0; k < offsets; k++)
                    {
                        switch (kind)
                        {
                            case 0:
                            case 9:
                                Index(morphSize);
                                at += 4;
                                break;

                            case 1:
                                {
                                    var vertex = VertexAt();
                                    var offset = Place();

                                    if (vertex >= 0 && offset != Vector3.Zero)
                                        deltas?.Add(new ModelMorphDelta((uint)vertex, offset));

                                    break;
                                }

                            case 2:
                                Index(boneSize);
                                at += 28;
                                break;

                            case 3:
                            case 4:
                            case 5:
                            case 6:
                            case 7:
                                VertexAt();
                                at += 16;
                                break;

                            case 8:
                                Index(materialSize);
                                at += 113;
                                break;

                            case 10:
                                Index(bodySize);
                                at += 25;
                                break;

                            default:
                                throw new InvalidDataException($"pmx のモーフ {kind} に対応していません。");
                        }
                    }

                    if (deltas is not { Count: > 0 } || name.Length == 0)
                        continue;

                    if (panel is 1 or 2 or 3)
                        builder.FaceMorphs.Add(builder.Morphs.Count);

                    builder.Morphs.Add(new ModelMorph(name, [.. deltas]));
                    builder.Expressions.Add(new ModelExpression(name, string.Empty, [new ModelExpressionBind(builder.Morphs.Count - 1, 1f)]));
                }
            }

            private void ReadPhysics()
            {
                if (at + 4 > data.Length)
                    return;

                SkipFrames();

                if (at + 4 > data.Length)
                    return;

                var bodies = new Body[Math.Max(Integer(), 0)];

                for (var i = 0; i < bodies.Length; i++)
                    bodies[i] = ReadBody();

                builder.Colliders.AddRange(bodies.Where(body => !body.Moves).Select(body => body.Shape).OfType<ModelSpringCollider>());

                AddSprings(bodies, ReadLimits(bodies));
            }

            private void SkipFrames()
            {
                var count = Integer();

                for (var i = 0; i < count; i++)
                {
                    Text();
                    Text();

                    at += 1;

                    var elements = Integer();

                    for (var k = 0; k < elements; k++)
                    {
                        var kind = data[at++];

                        Index(kind == 0 ? boneSize : morphSize);
                    }
                }
            }

            private Body ReadBody()
            {
                Text();
                Text();

                var bone = Index(boneSize);
                var group = data[at++];
                var hits = Short();
                var shape = data[at++];
                var size = Raw();
                var position = Place();
                var rotation = Raw();

                at += 20;

                var moves = data[at++] != 0;

                if (bone < 0 || bone >= bonePlaces.Count)
                    return new Body(-1, group, hits, 0f, [], false, false, null);

                var thickness = shape == 1 ? MathF.Min(size.X, MathF.Min(size.Y, size.Z)) : size.X;

                return new Body(bone, group, hits, thickness, Touches(shape, size, position - bonePlaces[bone], rotation), moves, shape == 0, moves && shape != 0 ? null : Collider(bone, shape, size, position, rotation));
            }

            private Dictionary<int, ModelSpringLimit> ReadLimits(Body[] bodies)
            {
                var limits = new Dictionary<int, ModelSpringLimit>();
                var count = at + 4 <= data.Length ? Integer() : 0;

                for (var i = 0; i < count; i++)
                {
                    Text();
                    Text();

                    at += 1;

                    var above = Index(bodySize);
                    var below = Index(bodySize);

                    at += 12;

                    var rotation = Raw();

                    at += 24;

                    var least = Raw();
                    var most = Raw();

                    at += 24;

                    if (above < 0 || above >= bodies.Length || below < 0 || below >= bodies.Length || !bodies[below].Moves)
                        continue;

                    if (IsUnder(bodies[below].Bone, bodies[above].Bone))
                        limits.TryAdd(bodies[below].Bone, Limit(rotation, least, most));
                }

                return limits;
            }

            private bool IsUnder(int bone, int above)
            {
                for (var steps = 0; bone >= 0 && steps < builder.Bones.Count; steps++)
                {
                    bone = builder.Bones[bone].Parent;

                    if (bone == above)
                        return bone >= 0;
                }

                return false;
            }

            private static ModelSpringLimit Limit(Vector3 rotation, Vector3 least, Vector3 most)
            {
                var turn = Matrix4x4.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z);
                var give = new Vector3(JointGive);
                var half = new Vector3(MathF.PI);
                var free = Vector3.GreaterThan(least, most);

                least = Vector3.ConditionalSelect(free, -half, least - give);
                most = Vector3.ConditionalSelect(free, half, most + give);

                return new ModelSpringLimit(Axis(turn.X), Axis(turn.Y), Axis(turn.Z), least, most);

                static Vector3 Axis(Vector4 row) => new(row.X, row.Y, -row.Z);
            }

            private void AddSprings(Body[] bodies, Dictionary<int, ModelSpringLimit> limits)
            {
                var bones = builder.Bones;
                var globals = ModelPose.Compute(bones).Globals;
                var hits = new Dictionary<(int, int, int), ModelSpringCollider[]>();
                var moving = bodies.Where(body => body.Moves).DistinctBy(body => body.Bone).ToDictionary(body => body.Bone);
                var below = moving.Keys.Order().ToLookup(bone => bones[bone].Parent);
                var tops = moving.Keys.Where(bone => !moving.ContainsKey(bones[bone].Parent)).Order().ToArray();
                var balls = bodies.Where(body => body is { Moves: true, IsBall: true }).Select(body => TopOf(body.Bone)).ToHashSet();

                foreach (var bone in tops.OrderByDescending(balls.Contains).SelectMany(Chain))
                {
                    if (ModelSpring.Reach(bones, bone, Scale) is not { } reach)
                        continue;

                    var body = moving[bone];

                    var top = TopOf(bone);

                    if (!hits.TryGetValue((body.Group, body.Hits, top), out var met))
                        hits[(body.Group, body.Hits, top)] = met = [.. bodies.Where(other => Meets(body, top, other)).Select(other => other.Shape).OfType<ModelSpringCollider>()];

                    var joint = new ModelSpringJoint(bone, reach.Axis, reach.Length, SpringStiffness, ModelSpring.DefaultDrag, default, body.Thickness)
                    {
                        Hang = SpringWeight * -Vector3.UnitY,
                        Limit = limits.GetValueOrDefault(bone),
                        Touches = body.Touches,
                    };

                    builder.Springs.Add(ModelSpring.Allowing(new ModelSpring([joint]) { Colliders = met }, globals));
                }

                int TopOf(int bone)
                {
                    while (moving.ContainsKey(bones[bone].Parent))
                        bone = bones[bone].Parent;

                    return bone;
                }

                bool Meets(Body body, int top, Body other)
                {
                    if (!body.Sees(other))
                        return false;

                    return other.Moves ? !balls.Contains(top) && Covers(top, other) : other.Sees(body);
                }

                bool Covers(int top, Body other)
                {
                    var under = bones[top].Parent;
                    var above = bones[TopOf(other.Bone)].Parent;

                    return above == under || IsUnder(above, under);
                }

                IEnumerable<int> Chain(int top)
                {
                    var waiting = new Queue<int>([top]);

                    while (waiting.TryDequeue(out var bone))
                    {
                        foreach (var child in below[bone])
                            waiting.Enqueue(child);

                        yield return bone;
                    }
                }
            }

            private static Vector3[] Touches(byte shape, Vector3 size, Vector3 offset, Vector3 rotation)
            {
                var turn = Matrix4x4.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z);
                var x = Side(turn.X, size.X);
                var y = Side(turn.Y, size.Y);
                var z = Side(turn.Z, size.Z);

                switch (shape)
                {
                    case 1:
                        {
                            var least = MathF.Min(size.X, MathF.Min(size.Y, size.Z));
                            var face = new[] { x, y, z }.OrderByDescending(side => side.LengthSquared()).Take(2).Select(side => Inner(side, least));
                            var sides = face.OrderByDescending(side => MathF.Abs(Vector3.Dot(side, offset))).ToArray();
                            var across = sides[1];
                            var end = Farther(offset, sides[0]);

                            return [end, end - across, end + across];
                        }

                    case 2:
                        return [Farther(offset, y / 2f)];

                    default:
                        return [offset];
                }

                static Vector3 Side(Vector4 row, float reach) => new Vector3(row.X, row.Y, -row.Z) * reach;

                static Vector3 Inner(Vector3 side, float edge) => side * MathF.Max(1f - edge / MathF.Max(side.Length(), 1e-6f), 0f);

                static Vector3 Farther(Vector3 offset, Vector3 half) => Vector3.Dot(offset, half) < 0f ? offset - half : offset + half;
            }

            private ModelSpringCollider? Collider(int bone, byte shape, Vector3 size, Vector3 position, Vector3 rotation)
            {
                var offset = position - bonePlaces[bone];

                switch (shape)
                {
                    case 0 when size.X > 0f:
                        return new ModelSpringCollider(bone, offset, size.X, Vector3.Zero, false);

                    case 2 when size.X > 0f:
                        {
                            var turned = Vector3.TransformNormal(Vector3.UnitY, Matrix4x4.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z));
                            var half = new Vector3(turned.X, turned.Y, -turned.Z) * (size.Y / 2f);

                            return new ModelSpringCollider(bone, offset - half, size.X, offset + half, true);
                        }

                    default:
                        return null;
                }
            }

            private string Text()
            {
                var length = Integer();

                if (length < 0 || at + length > data.Length)
                    throw new InvalidDataException("pmx の文字列が壊れています。");

                var value = wide
                    ? Encoding.Unicode.GetString(data, at, length)
                    : Encoding.UTF8.GetString(data, at, length);

                at += length;

                return value;
            }

            private float Single()
            {
                var value = BitConverter.ToSingle(data, at);
                at += 4;

                return value;
            }

            private int Integer()
            {
                var value = BitConverter.ToInt32(data, at);
                at += 4;

                return value;
            }

            private Vector3 Raw() => new(Single(), Single(), Single());

            private Vector3 Place()
            {
                var place = Raw();

                return new Vector3(place.X, place.Y, -place.Z);
            }

            private int Index(int size) => size switch
            {
                1 => (sbyte)data[at++],
                2 => Short(),
                _ => Integer(),
            };

            private int Short()
            {
                var value = BitConverter.ToInt16(data, at);
                at += 2;

                return value;
            }

            private int VertexAt()
            {
                switch (vertexSize)
                {
                    case 1:
                        return data[at++];

                    case 2:
                        {
                            var value = BitConverter.ToUInt16(data, at);
                            at += 2;

                            return value;
                        }

                    default:
                        return Integer();
                }
            }

            private ushort Bone()
            {
                var value = Index(boneSize);

                return value >= 0 ? (ushort)value : (ushort)0;
            }
        }
    }
}
