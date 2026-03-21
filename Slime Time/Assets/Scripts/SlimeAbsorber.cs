using UnityEngine;

/// <summary>
/// SlimeAbsorber detects when the slime overlaps an AbsorbableObject and decides
/// whether to absorb it based on relative sizes.
///
/// SETUP IN UNITY:
///   Add this script to the same root "Slime" GameObject that has:
///   - Rigidbody2D
///   - CircleCollider2D  (make sure "Is Trigger" is UNCHECKED — it's a solid collider)
///   - SlimeController
///
///   Then add a SECOND CircleCollider2D (the absorption sensor):
///   - Check "Is Trigger" ON this second collider
///   - Make its radius slightly larger than the physics collider (e.g., 1.1x)
///   - This script listens to that trigger to detect nearby objects
///
/// WHY TWO COLLIDERS?
///   The solid collider handles physical pushback (so the slime doesn't pass through
///   floors and walls). The trigger collider is a slightly larger "absorption zone"
///   — objects that enter it get absorbed if the slime is big enough.
///
/// LAYER SETUP (recommended):
///   - Create a Layer called "Absorbable" and assign it to all AbsorbableObject GameObjects.
///   - Set the absorbableLayer mask below to that layer.
///   - This prevents the trigger from firing on walls, the player itself, etc.
/// </summary>
[RequireComponent(typeof(SlimeController))]
public class SlimeAbsorber : MonoBehaviour
{
    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Tooltip("Only objects on this layer will be checked for absorption.")]
    public LayerMask absorbableLayer;

    [Tooltip("Optional: a brief screen-shake or camera pulse when absorbing. " +
             "Hook this up to a CameraShake component if you have one.")]
    public float absorbScreenShakeForce = 0.1f;

    // ── Private ───────────────────────────────────────────────────────────────

    private SlimeController slime;
    private SlimeSoftBody softBody;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        slime    = GetComponent<SlimeController>();
        softBody = GetComponentInChildren<SlimeSoftBody>();
    }

    // ── Trigger Detection ─────────────────────────────────────────────────────

    /// <summary>
    /// Called by Unity when a collider with "Is Trigger" = true overlaps another collider.
    /// This fires on the Trigger collider (the absorption sensor).
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        // Quick layer check — ignore anything not on the absorbable layer
        if ((absorbableLayer.value & (1 << other.gameObject.layer)) == 0) return;

        AbsorbableObject target = other.GetComponent<AbsorbableObject>();
        if (target == null) return;

        TryAbsorb(target);
    }

    // ── Absorption Logic ──────────────────────────────────────────────────────

    private void TryAbsorb(AbsorbableObject target)
    {
        // Core rule: slime must be AT LEAST as big as the target's size
        if (slime.CurrentSize < target.size)
        {
            // Too small — optionally play a "bump" feedback here
            return;
        }

        // The slime is big enough — absorb it!
        target.BeginAbsorption(slime);

        // Give the soft body a satisfying inward squish
        if (softBody != null)
        {
            Vector2 toTarget = (target.transform.position - transform.position).normalized;
            softBody.AddImpulse(toTarget, 3f); // spike toward the absorbed object
        }
    }

    // ── Debug ─────────────────────────────────────────────────────────────────

    // OnDrawGizmosSelected is handled by SlimeController / AbsorbableObject;
    // nothing extra needed here.
}
