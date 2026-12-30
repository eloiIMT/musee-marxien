using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VirtualMuseum.App
{
    /// <summary>
    /// A light touch each time a hand starts aiming at something else that reacts to the trigger (its closest target, the one
    /// a press would take). Nothing on what would ignore the press: empty plan, greyed button, handle of another mode.
    /// Added by <see cref="TriggerRouter"/> to every hand Near-Far interactor, in place of XRI's own haptics, which buzz
    /// for every object inside the ray's cone.
    /// </summary>
    [RequireComponent(typeof(NearFarInteractor))]
    public sealed class HandFeedback : MonoBehaviour
    {
        /// <summary>Trembling off a target and back on it within this time is not a new aim (s).</summary>
        const float SameTargetTime = 0.3f;

        NearFarInteractor interactor;
        IXRInteractable current, previous;
        float leftAt;

        void Awake() => interactor = GetComponent<NearFarInteractor>();

        void OnEnable() => Feedback.Register(interactor.handedness, transform);

        void Update()
        {
            if (interactor.hasSelection) return; // busy holding something
            var target = Clickable.ClosestTarget(interactor);
            if (ReferenceEquals(target, current)) return;
            if (current != null) (previous, leftAt) = (current, Time.unscaledTime);
            current = target;
            if (target == null || !Reacts(target)) return;
            if (ReferenceEquals(target, previous) && Time.unscaledTime - leftAt < SameTargetTime) return;
            Feedback.Play(Cue.Hover, interactor.handedness);
        }

        static bool Reacts(IXRInteractable target)
        {
            var component = target as Component;
            if (component == null) return false;
            if (component.TryGetComponent<Clickable>(out var clickable))
            {
                var button = component.GetComponentInParent<UiButton>();
                return !clickable.Quiet && (button == null || button.Interactable);
            }
            return !component.TryGetComponent<DragHandle>(out var handle) || handle.isActiveAndEnabled;
        }
    }
}
