using System.Collections;
using UnityEngine;

/// <summary>
/// AbsorbableObject marks a GameObject as something the slime can absorb.
///
/// HOW TO USE:
///   Add this component to any obstacle, pickup, or enemy you want the slime
///   to be able to consume. Set its "size" field so the slime can compare.
///
/// WHAT HAPPENS ON ABSORPTION:
///   The object plays a shrink-and-fade animation, then destroys itself.
///   The amount it grows the slime is determined by its size value.
///
/// SETUP IN UNITY:
///   - Add to any sprite GameObject (crates, enemies, small platforms, etc.)
///   - Set the Size field in the Inspector (match it roughly to the visual scale)
///   - Objects with size <= slime's CurrentSize will be absorbable
/// </summary>
public class AbsorbableObject : MonoBehaviour
{
    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Tooltip("How 'big' this object is. The slime can only absorb it if the " +
             "slime's CurrentSize is >= this value.")]
    public float size = 1f;

    [Tooltip("How much this object grows the slime when absorbed. " +
             "Leave at 0 to auto-calculate from size.")]
    public float growAmount = 0f;

    [Tooltip("How long the shrink-and-fade animation takes (seconds).")]
    public float absorbAnimDuration = 0.35f;

    [Tooltip("Optional: a particle effect to spawn on absorption.")]
    public GameObject absorbParticlePrefab;

    // ── Private State ─────────────────────────────────────────────────────────

    private bool isBeingAbsorbed = false; // prevent double-absorption

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Called by SlimeAbsorber when the slime touches this object and is big enough.
    /// </summary>
    /// <param name="slime">The SlimeController that is absorbing this object.</param>
    public void BeginAbsorption(SlimeController slime)
    {
        if (isBeingAbsorbed) return;
        isBeingAbsorbed = true;

        // Disable collider immediately so it can't be absorbed twice
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        // Determine grow amount
        float grow = growAmount > 0f ? growAmount : size * 0.3f;
        slime.Grow(grow);

        // Spawn particles if assigned
        if (absorbParticlePrefab != null)
            Instantiate(absorbParticlePrefab, transform.position, Quaternion.identity);

        // Play the visual absorption animation then destroy
        StartCoroutine(AbsorbAnimation());
    }

    // ── Animation ─────────────────────────────────────────────────────────────

    private IEnumerator AbsorbAnimation()
    {
        Vector3 originalScale = transform.localScale;
        SpriteRenderer sr     = GetComponent<SpriteRenderer>();
        Color originalColor   = sr != null ? sr.color : Color.white;

        float elapsed = 0f;
        while (elapsed < absorbAnimDuration)
        {
            elapsed += Time.deltaTime;
            float t  = elapsed / absorbAnimDuration;  // 0 → 1

            // Shrink toward zero
            transform.localScale = Vector3.Lerp(originalScale, Vector3.zero, t);

            // Fade out
            if (sr != null)
            {
                Color c = originalColor;
                c.a     = Mathf.Lerp(1f, 0f, t);
                sr.color = c;
            }

            yield return null; // wait one frame
        }

        Destroy(gameObject);
    }

    // ── Gizmo ─────────────────────────────────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        // Show the size as a white wire circle so you can visually match it
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(transform.position, size * 0.5f);
    }
}
