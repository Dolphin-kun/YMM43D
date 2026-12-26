using System.Numerics;

namespace YMM43D.Graphics.Meshes
{
    public static class MeshBoolean
    {
        private const float Epsilon = 1e-5f;

        public static MeshTopology Combined(this MeshTopology mesh, MeshTopology other, BooleanOperation operation)
        {
            if (mesh.Faces.Length == 0)
                return operation is BooleanOperation.Union ? other : mesh;

            if (other.Faces.Length == 0)
                return operation is BooleanOperation.Intersect ? Polygons.ToMesh([], mesh) : mesh;

            var own = Polygons.From(mesh, false);
            var added = Polygons.From(other, true);
            var ownTree = new Node(own);
            var addedTree = new Node(added);

            var result = operation switch
            {
                BooleanOperation.Union => addedTree.Kept(own, false, true, false).Concat(ownTree.Kept(added, false, false, false)),
                BooleanOperation.Intersect => addedTree.Kept(own, true, false, true).Concat(ownTree.Kept(added, true, true, true)),
                _ => addedTree.Kept(own, false, false, true).Concat(ownTree.Kept(added, true, true, true).Select(polygon => polygon.Flipped)),
            };

            return Polygons.ToMesh([.. result], mesh);
        }

        private readonly record struct Plane(Vector3 Normal, float W)
        {
            public static Plane? Through(Vector3[] points)
            {
                var origin = points[0];
                var normal = Vector3.Zero;
                var center = Vector3.Zero;

                for (var i = 0; i < points.Length; i++)
                {
                    normal += Vector3.Cross(points[(i + 1) % points.Length] - origin, points[i] - origin);
                    center += points[i] - origin;
                }

                if (normal.LengthSquared() < 1e-20f)
                    return null;

                normal = Vector3.Normalize(normal);

                return new Plane(normal, Vector3.Dot(normal, origin + center / points.Length));
            }

            public Plane Flipped => new(-Normal, -W);

            public float Distance(Vector3 point) => Vector3.Dot(Normal, point) - W;
        }

        private sealed record Polygon(Vector3[] Points, Vector2[] Uvs, Plane Plane, int Group, bool Smooth)
        {
            public Polygon Flipped => this with { Points = [.. Points.Reverse()], Uvs = [.. Uvs.Reverse()], Plane = Plane.Flipped };
        }

        private static class Polygons
        {
            public static List<Polygon> From(MeshTopology mesh, bool other)
            {
                var result = new List<Polygon>();
                var source = mesh.Uvs is null ? mesh.WithUvs(mesh.Generated()) : mesh;
                var triangles = source.Triangulate([.. Enumerable.Range(0, source.Faces.Length)])?.Mesh ?? source;
                var uvs = triangles.UvsOrGenerated();

                for (var f = 0; f < triangles.Faces.Length; f++)
                {
                    Vector3[] corners = [.. triangles.Faces[f].Select(corner => triangles.Points[corner])];

                    if (Plane.Through(corners) is { } plane)
                        result.Add(new Polygon(corners, uvs[f], plane, other ? -1 : triangles.Groups[f], triangles.Smooth[f]));
                }

                return result;
            }

            public static MeshTopology ToMesh(List<Polygon> polygons, MeshTopology source)
            {
                var places = new Dictionary<PointKey, int>();
                var points = new List<Vector3>();
                var faces = new List<int[]>();
                var groups = new List<int>();
                var smooth = new List<bool>();
                var uvs = new List<Vector2[]>();

                int Index(Vector3 point)
                {
                    var key = PointKey.Of(point);

                    if (!places.TryGetValue(key, out var index))
                    {
                        index = points.Count;
                        places[key] = index;
                        points.Add(point);
                    }

                    return index;
                }

                var fallback = source.Groups.Length > 0 ? source.Groups[0] : 0;

                foreach (var polygon in polygons)
                {
                    var corners = new List<int>();
                    var faceUvs = new List<Vector2>();

                    for (var i = 0; i < polygon.Points.Length; i++)
                    {
                        var index = Index(polygon.Points[i]);

                        if (corners.Count > 0 && corners[^1] == index)
                            continue;

                        corners.Add(index);
                        faceUvs.Add(polygon.Uvs[i]);
                    }

                    while (corners.Count > 1 && corners[0] == corners[^1])
                    {
                        corners.RemoveAt(corners.Count - 1);
                        faceUvs.RemoveAt(faceUvs.Count - 1);
                    }

                    if (corners.Count < 3 || corners.Distinct().Count() != corners.Count)
                        continue;

                    faces.Add([.. corners]);
                    uvs.Add([.. faceUvs]);
                    groups.Add(polygon.Group < 0 ? fallback : polygon.Group);
                    smooth.Add(polygon.Smooth);
                }

                var stitched = MeshStitch.Stitched(points, faces);

                for (var f = 0; f < faces.Count; f++)
                {
                    if (stitched[f].Length == faces[f].Length)
                        continue;

                    var corners = stitched[f];
                    var faceUvs = uvs[f];

                    faces[f] = [.. corners.Select(corner => corner.Point)];
                    uvs[f] = [.. corners.Select(corner => Vector2.Lerp(faceUvs[corner.From], faceUvs[(corner.From + 1) % faceUvs.Length], corner.Along))];
                }

                return new MeshTopology([.. points], [.. faces], [.. groups], [.. smooth], source.GroupCount, null, null, [.. uvs]);
            }
        }

        private sealed class Node
        {
            private const int BalancedFrom = 16;
            private const float MaxShare = 0.75f;
            private const float MaxGrowth = 1.2f;

            private Plane? plane;
            private Node? front;
            private Node? back;
            private bool isDivider;

            public Node(List<Polygon> polygons)
            {
                var work = new Stack<(Node Node, List<Polygon> List)>([(this, polygons)]);

                while (work.TryPop(out var next))
                {
                    var (node, items) = next;

                    if (items.Count == 0)
                        continue;

                    if (Divided(items) is not var (cut, frontList, backList))
                    {
                        cut = items[0].Plane;
                        (frontList, backList) = ([], []);

                        var coplanar = new List<Polygon>();

                        foreach (var polygon in items.Skip(1))
                            Split(cut, polygon, coplanar, coplanar, frontList, backList);
                    }
                    else
                    {
                        node.isDivider = true;
                    }

                    node.plane = cut;

                    if (frontList.Count > 0)
                        work.Push((node.front = new Node(), frontList));

                    if (backList.Count > 0)
                        work.Push((node.back = new Node(), backList));
                }
            }

            private Node()
            {
            }

            public IEnumerable<Polygon> Kept(List<Polygon> list, bool inside, bool sameInFront, bool oppositeInFront)
            {
                var pieces = new List<Polygon>();
                var work = new Stack<(Node Node, Polygon Polygon)>();
                var frontList = new List<Polygon>();
                var backList = new List<Polygon>();

                foreach (var polygon in list)
                {
                    var isCut = false;

                    pieces.Clear();
                    work.Push((this, polygon));

                    while (work.TryPop(out var next))
                    {
                        var (node, piece) = next;

                        if (node.plane is not { } cut)
                            continue;

                        frontList.Clear();
                        backList.Clear();
                        Split(cut, piece, node.isDivider || !sameInFront ? backList : frontList, node.isDivider || !oppositeInFront ? backList : frontList, frontList, backList);

                        foreach (var one in frontList)
                            Descend(node.front, one, !inside);

                        foreach (var one in backList)
                            Descend(node.back, one, inside);
                    }

                    if (!isCut)
                    {
                        yield return polygon;
                        continue;
                    }

                    foreach (var piece in pieces)
                        yield return piece;

                    void Descend(Node? child, Polygon piece, bool isWanted)
                    {
                        if (child is not null)
                            work.Push((child, piece));
                        else if (isWanted)
                            pieces.Add(piece);
                        else
                            isCut = true;
                    }
                }
            }

            private static (Plane Cut, List<Polygon> Front, List<Polygon> Back)? Divided(List<Polygon> items)
            {
                if (items.Count < BalancedFrom)
                    return null;

                var centers = items.ConvertAll(polygon => polygon.Points.Aggregate(Vector3.Zero, (sum, point) => sum + point) / polygon.Points.Length);
                var size = centers.Aggregate(Vector3.Max) - centers.Aggregate(Vector3.Min);
                var middle = centers.Aggregate(Vector3.Zero, (sum, center) => sum + center) / centers.Count;

                var axis = size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ;
                var cut = new Plane(axis, Vector3.Dot(axis, middle));
                var (frontList, backList) = (new List<Polygon>(), new List<Polygon>());

                foreach (var polygon in items)
                    Split(cut, polygon, backList, backList, frontList, backList);

                return frontList.Count == 0
                    || backList.Count == 0
                    || Math.Max(frontList.Count, backList.Count) > items.Count * MaxShare
                    || frontList.Count + backList.Count > items.Count * MaxGrowth
                        ? null
                        : (cut, frontList, backList);
            }

            private static void Split(Plane cut, Polygon polygon, List<Polygon> coplanarFront, List<Polygon> coplanarBack, List<Polygon> frontList, List<Polygon> backList)
            {
                const int Coplanar = 0, Front = 1, Back = 2, Spanning = 3;

                var kinds = new int[polygon.Points.Length];
                var whole = 0;

                for (var i = 0; i < kinds.Length; i++)
                {
                    var distance = cut.Distance(polygon.Points[i]);

                    kinds[i] = distance < -Epsilon ? Back : distance > Epsilon ? Front : Coplanar;
                    whole |= kinds[i];
                }

                switch (whole)
                {
                    case Coplanar:
                        (Vector3.Dot(cut.Normal, polygon.Plane.Normal) > 0f ? coplanarFront : coplanarBack).Add(polygon);
                        return;

                    case Front:
                        frontList.Add(polygon);
                        return;

                    case Back:
                        backList.Add(polygon);
                        return;
                }

                var frontPoints = new List<Vector3>();
                var backPoints = new List<Vector3>();
                var frontUvs = new List<Vector2>();
                var backUvs = new List<Vector2>();

                for (var i = 0; i < kinds.Length; i++)
                {
                    var j = (i + 1) % kinds.Length;
                    var (here, next) = (polygon.Points[i], polygon.Points[j]);

                    if (kinds[i] != Back)
                    {
                        frontPoints.Add(here);
                        frontUvs.Add(polygon.Uvs[i]);
                    }

                    if (kinds[i] != Front)
                    {
                        backPoints.Add(here);
                        backUvs.Add(polygon.Uvs[i]);
                    }

                    if ((kinds[i] | kinds[j]) == Spanning)
                    {
                        var t = cut.Distance(here) / (cut.Distance(here) - cut.Distance(next));
                        var crossing = Vector3.Lerp(here, next, t);
                        var crossingUv = Vector2.Lerp(polygon.Uvs[i], polygon.Uvs[j], t);

                        frontPoints.Add(crossing);
                        backPoints.Add(crossing);
                        frontUvs.Add(crossingUv);
                        backUvs.Add(crossingUv);
                    }
                }

                if (frontPoints.Count >= 3)
                    frontList.Add(polygon with { Points = [.. frontPoints], Uvs = [.. frontUvs] });

                if (backPoints.Count >= 3)
                    backList.Add(polygon with { Points = [.. backPoints], Uvs = [.. backUvs] });
            }
        }
    }
}
