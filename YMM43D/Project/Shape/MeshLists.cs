using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;
using YMM43D.Graphics.Meshes;

namespace YMM43D.Project.Shape
{
    internal static class MeshLists
    {
        private const int SharpBit = 1;
        private const int SeamBit = 2;
        private const int MinSides = 3;
        private const int MaxSides = 256;

        public static ImmutableArray<float> FromPoints(ReadOnlySpan<Vector3> points) => [.. MemoryMarshal.Cast<Vector3, float>(points)];

        public static ImmutableArray<float> FromKeys(Vector3[][] keys) => FromPoints(keys.SelectMany(key => key).ToArray());

        public static ImmutableArray<float> FromWeights(float[][] weights) => [.. weights.SelectMany(weight => weight)];

        public static ImmutableArray<float> FromUvs(Vector2[][] uvs) => [.. MemoryMarshal.Cast<Vector2, float>(uvs.SelectMany(face => face).ToArray())];

        public static ImmutableArray<int> FromEdges(IEnumerable<MeshEdge> edges) => [.. edges.SelectMany(edge => new[] { edge.A, edge.B })];

        public static ImmutableArray<float> FromMarks(IReadOnlyDictionary<MeshEdge, EdgeMark> marks)
            => [.. marks.SelectMany(pair => new[] { pair.Key.A, pair.Key.B, (pair.Value.Sharp ? SharpBit : 0) | (pair.Value.Seam ? SeamBit : 0), pair.Value.Crease })];

        public static Vector3[] ToPoints(ImmutableArray<float> stored) => MemoryMarshal.Cast<float, Vector3>(stored.AsSpan()).ToArray();

        public static Vector3[][]? ToKeys(ImmutableArray<float> stored, int keyCount, int pointCount)
        {
            if (keyCount == 0 || stored.Length != keyCount * pointCount * 3)
                return null;

            var points = ToPoints(stored);

            return [.. Enumerable.Range(0, keyCount).Select(key => points.AsSpan(key * pointCount, pointCount).ToArray())];
        }

        public static float[][]? ToWeights(ImmutableArray<float> stored, int boneCount, int pointCount)
            => boneCount == 0 || stored.Length != boneCount * pointCount
                ? null
                : [.. Enumerable.Range(0, boneCount).Select(bone => stored.AsSpan(bone * pointCount, pointCount).ToArray())];

        public static Vector2[][]? ToUvs(ImmutableArray<float> stored, int[][] faces)
        {
            var corners = MemoryMarshal.Cast<float, Vector2>(stored.AsSpan());

            if (corners.Length != faces.Sum(face => face.Length))
                return null;

            var uvs = new Vector2[faces.Length][];
            var at = 0;

            for (var f = 0; f < faces.Length; f++)
            {
                uvs[f] = corners.Slice(at, faces[f].Length).ToArray();
                at += faces[f].Length;
            }

            return uvs;
        }

        public static int[][] ToFaces(ImmutableArray<int> sides, ImmutableArray<int> corners, int pointCount)
        {
            var faces = new int[sides.Length][];
            var last = Math.Max(pointCount - 1, 0);
            var at = 0;

            for (var f = 0; f < faces.Length; f++)
            {
                faces[f] = new int[Math.Clamp(sides[f], MinSides, MaxSides)];

                for (var i = 0; i < faces[f].Length; i++, at++)
                    faces[f][i] = at < corners.Length ? Math.Clamp(corners[at], 0, last) : 0;
            }

            return faces;
        }

        public static IEnumerable<MeshEdge> ToEdges(ImmutableArray<int> stored)
        {
            for (var i = 0; i + 1 < stored.Length; i += 2)
                yield return new MeshEdge(stored[i], stored[i + 1]);
        }

        public static Dictionary<MeshEdge, EdgeMark> ToMarks(ImmutableArray<float> stored)
        {
            var marks = new Dictionary<MeshEdge, EdgeMark>();

            for (var i = 0; i + 3 < stored.Length; i += 4)
            {
                var flags = (int)stored[i + 2];

                marks[MeshTopology.Key((int)stored[i], (int)stored[i + 1])] = new EdgeMark((flags & SharpBit) != 0, stored[i + 3], (flags & SeamBit) != 0);
            }

            return marks;
        }

        public static ImmutableArray<float> SwapBlocks(ImmutableArray<float> stored, int from, int to, int size)
        {
            var swapped = stored.ToArray();

            stored.AsSpan(from * size, size).CopyTo(swapped.AsSpan(to * size));
            stored.AsSpan(to * size, size).CopyTo(swapped.AsSpan(from * size));

            return ImmutableCollectionsMarshal.AsImmutableArray(swapped);
        }
    }
}