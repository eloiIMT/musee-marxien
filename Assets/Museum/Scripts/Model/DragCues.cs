using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// What the hand should feel while it drags something over the plan: compares the preview with the previous frame's
    /// and gives the cue of the most important change, if any (refused / allowed again, other room, wall, rotation
    /// step, grid step). The first state after <see cref="Reset"/> is silent.
    /// </summary>
    public sealed class DragCues
    {
        bool known, refused, attached;
        string target;
        float yaw;
        Vector3 cell;

        public void Reset() => known = false;

        /// <param name="newTarget">Room (or bin) it would land in, null = none.</param>
        /// <param name="nowAttached">Held by a wall.</param>
        /// <param name="newYaw">Snapped rotation (degrees).</param>
        /// <param name="newCell">Snapped position or size.</param>
        public Cue? Next(bool nowRefused, string newTarget = null, bool nowAttached = false, float newYaw = 0f, Vector3 newCell = default)
        {
            Cue? cue = null;
            if (known)
            {
                if (nowRefused != refused) cue = nowRefused ? Cue.Blocked : Cue.Freed;
                else if (newTarget != target) cue = newTarget != null ? Cue.Enter : Cue.Tick;
                else if (nowAttached != attached) cue = nowAttached ? Cue.Snap : Cue.Tick;
                else if (Mathf.Abs(Mathf.DeltaAngle(newYaw, yaw)) > 0.1f) cue = Cue.Notch;
                else if ((newCell - cell).sqrMagnitude > 1e-4f) cue = Cue.Tick;
            }
            (known, refused, target, attached, yaw, cell) = (true, nowRefused, newTarget, nowAttached, newYaw, newCell);
            return cue;
        }
    }
}
