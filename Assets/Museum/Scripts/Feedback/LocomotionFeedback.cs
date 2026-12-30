using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Footsteps while the user moves with the stick, one every <see cref="StepLength"/>, and a short swish on each snap turn.
    /// Reads the rig's pose, so it follows whichever locomotion provider is used; silent during the elevator ride and
    /// the fades (<see cref="VisitorMode.Busy"/>), which have their own sounds. Added by <see cref="VisitorMode"/>.
    /// </summary>
    [RequireComponent(typeof(VisitorMode))]
    public sealed class LocomotionFeedback : MonoBehaviour
    {
        const float StepLength = 0.75f, MaxFrameMove = 0.5f, MinTurn = 20f;

        VisitorMode mode;
        Vector3 lastPosition;
        float lastYaw, walked;
        bool tracking, leftFoot;

        void Awake() => mode = GetComponent<VisitorMode>();

        void LateUpdate()
        {
            if (mode.Rig == null) return;
            var rig = mode.Rig.transform;
            var move = rig.position - lastPosition;
            move.y = 0f;
            float turn = Mathf.Abs(Mathf.DeltaAngle(lastYaw, rig.eulerAngles.y));
            (lastPosition, lastYaw) = (rig.position, rig.eulerAngles.y);
            if (mode.Busy || !tracking) { tracking = !mode.Busy; walked = 0f; return; }

            // A snap turn goes around the head: the rig also moves sideways, which is not walking.
            if (turn > MinTurn)
            {
                Feedback.Play(Cue.Turn, UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right);
                return;
            }
            if (move.magnitude > MaxFrameMove) return;
            walked += move.magnitude;
            if (walked < StepLength) return;
            walked = 0f;
            leftFoot = !leftFoot;
            var feet = mode.Rig.Camera.transform.position;
            feet.y = rig.position.y;
            Feedback.PlayAt(Cue.Step, feet, pitch: leftFoot ? 1f : 0.93f);
        }
    }
}
