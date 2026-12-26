using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BoneDrag
    {
        private BoneRig? rig;
        private BoneEdit? edit;
        private int bone;

        private TurnGrip grip;
        private Vector3 axis;
        private float turned;

        private BonePull? pull;
        private Vector3 anchor;
        private Vector3 normal;
        private float start;

        public bool IsDragging => rig is not null;

        public GizmoHandle Handle { get; private set; }

        public bool BeginTurn(in PreviewBone chosen, in TransformGizmo gizmo, GizmoHandle grabbed, in PickRay ray, in EditScope scope)
        {
            axis = gizmo.TurnAxis(grabbed);

            if (TurnGrip.Grab(gizmo, axis, ray) is not { } held)
                return false;

            grip = held;
            turned = 0f;
            pull = null;

            return Begin(chosen, grabbed, scope);
        }

        public bool BeginPull(in PreviewBone chosen, Vector3? grabbedAt, in TransformGizmo? gizmo, GizmoHandle grabbed, in PickRay ray, in Vector3 forward, in EditScope scope)
        {
            var wanted = BonePull.Of(chosen.Rig, chosen.Index, grabbedAt);

            anchor = wanted.Grip;
            normal = -forward;

            if (gizmo is { } shown && TransformGizmo.IsAxis(grabbed))
            {
                axis = shown.Axis(grabbed);

                if (TransformGizmo.ClosestOnAxis(ray, anchor, axis) is not { } at)
                    return false;

                start = at;
            }
            else
            {
                if (gizmo is { } flat && TransformGizmo.IsPlane(grabbed))
                    normal = flat.PlaneNormal(grabbed);

                if (ray.IntersectPlane(anchor, normal) is not { } hit)
                    return false;

                anchor = hit;
            }

            pull = wanted;

            return Begin(chosen, grabbed, scope);
        }

        public bool Update(in PickRay ray, in SnapGrid snap)
        {
            if (rig is null || edit is null)
                return false;

            if (pull is null)
            {
                if (grip.Degrees(ray) is not { } degrees || snap.SnapTurn(0f, degrees) is var wanted && wanted == turned)
                    return false;

                turned = wanted;

                return edit.Apply([BoneChange.Turning(bone, rig.Turned(bone, axis, float.DegreesToRadians(turned)))]);
            }

            return Shift(ray) is { } shift && edit.Apply(pull.By(snap.SnapShift(pull.Grip, shift)));
        }

        public void End()
        {
            edit?.Close();
            rig = null;
            edit = null;
            pull = null;
            Handle = GizmoHandle.None;
        }

        private bool Begin(in PreviewBone chosen, GizmoHandle grabbed, in EditScope scope)
        {
            rig = chosen.Rig;
            edit = new BoneEdit(chosen.Rig, scope);
            bone = chosen.Index;
            Handle = grabbed;

            return true;
        }

        private Vector3? Shift(in PickRay ray)
        {
            if (TransformGizmo.IsAxis(Handle))
                return TransformGizmo.ClosestOnAxis(ray, anchor, axis) is { } at ? axis * (at - start) : null;

            return ray.IntersectPlane(anchor, normal) is { } hit ? hit - anchor : null;
        }
    }
}
