using System.Numerics;

namespace YMM43D.Project.Model
{
    internal readonly record struct BoneValues(Vector3 Turn, Vector3 Move, bool TurnsLegs)
    {
        public bool IsStill => Turn == Vector3.Zero && Move == Vector3.Zero;
    }
}
