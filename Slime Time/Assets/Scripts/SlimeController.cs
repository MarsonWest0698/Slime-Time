using UnityEngine;

/// <summary>
/// SlimeController handles player input, movement, and the grow/shrink lifecycle.
///
/// HOW SIZE WORKS:
///   - currentSize starts at 1.0 and grows when objects are absorbed.
///   - Over time, the slime slowly shrinks back toward minSize (passive decay).
///   - Holding the "Shrink" button (default: Left Shift) speeds up that decay.
///   - Size is applied to the Visual child object, NOT this transform, so
///     physics colliders stay predictable.
///
/// COLLIDER SETUP (important — two colliders are required):
///   The Slime root needs TWO CircleCollider2D components:
///     1. Solid collider   — Is Trigger: OFF  — handles physical pushback
///     2. Trigger collider — Is Trigger: ON   — the absorption sensor
///   Both are resized together when the slime grows/shrinks so the trigger
///   never falls inside the solid collider (which caused the absorption bug).
///   The trigger is kept sensorOverlap times larger than the solid collider.
///
/// SETUP IN UNITY:
///   1. Create a GameObject named "Slime". Add this script + Rigidbody2D.
///   2. Add TWO CircleCollider2D components. Set the second one Is Trigger = true.
///   3. Create a child GameObject named "Visual". Add SlimeSoftBody there.
///   4. Assign visualTransform in the Inspector.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class SlimeController : MonoBehaviour
{
    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Header("Movement")]
    [Tooltip("How fast the slime moves horizontally.")]
    public float moveSpeed = 5f;


    [Header("Size")]
    [Tooltip("The child Transform that holds the sprite. Scale is written here.")]
    public Transform visualTransform;

    [Tooltip("Starting and minimum size the slime can shrink to.")]
    public float minSize = 0.5f;

    [Tooltip("Maximum size the slime can grow to.")]
    public float maxSize = 5f;

    [Tooltip("How fast size passively decays per second while idle.")]
    public float passiveShrinkRate = 0.05f;

    [Tooltip("How fast size decays per second while the Shrink button is held.")]
    public float activeShrinkRate = 0.5f;

    [Tooltip("How smoothly the visual scale lerps to the target size (higher = snappier).")]
    public float sizeSmoothing = 8f;

    [Tooltip("How much larger the trigger (absorption sensor) collider is vs the solid collider. " +
             "Keep this above 1 so the trigger always extends beyond the physics boundary.")]
    public float sensorOverlap = 1.15f;

    [Header("Ground Check")]
    [Tooltip("A point at the bottom of the slime used to detect the ground (used by SlimeSoftBody for squish direction).")]
    public Transform groundCheck;

    [Tooltip("Radius of the ground check overlap circle.")]
    public float groundCheckRadius = 0.15f;

    [Tooltip("LayerMask for ground detection. Assign your ground/platform layer here.")]
    public LayerMask groundLayer;

    // ── Public State (read by other scripts) ──────────────────────────────────

    /// <summary>Current logical size of the slime (1 = default).</summary>
    public float CurrentSize { get; private set; } = 1f;

    /// <summary>True when the slime is touching the ground. Used by SlimeSoftBody for impact squish direction.</summary>
    public bool IsGrounded { get; private set; }

    // ── Private ───────────────────────────────────────────────────────────────

    private Rigidbody2D rb;
    private float targetVisualSize = 1f;   // What we're smoothly lerping toward

    // The two colliders are found automatically in Awake by checking Is Trigger.
    private CircleCollider2D solidCollider;    // Is Trigger = false (physics)
    private CircleCollider2D triggerCollider;  // Is Trigger = true  (absorption sensor)

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;

        // Find both colliders by their IsTrigger flag
        CircleCollider2D[] cols = GetComponents<CircleCollider2D>();
        foreach (CircleCollider2D c in cols)
        {
            if (c.isTrigger) triggerCollider = c;
            else solidCollider = c;
        }

        if (solidCollider == null)
            Debug.LogError("[SlimeController] No solid CircleCollider2D found! Add one with Is Trigger = false.");
        if (triggerCollider == null)
            Debug.LogError("[SlimeController] No trigger CircleCollider2D found! Add one with Is Trigger = true.");

        CurrentSize = 1f;
        targetVisualSize = 1f;
        ApplyColliderSizes(); // initialise both colliders to the starting size
    }

    private void Update()
    {
        HandleShrink();
        SmoothVisualSize();
    }

    private void FixedUpdate()
    {
        IsGrounded = CheckGrounded();
        HandleMovement();
    }

    // ── Movement ──────────────────────────────────────────────────────────────

    private void HandleMovement()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        rb.linearVelocity = new Vector2(horizontal * moveSpeed, rb.linearVelocity.y);
    }

    private bool CheckGrounded()
    {
        if (groundCheck == null) return false;
        return Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
    }

    // ── Size Management ───────────────────────────────────────────────────────

    private void HandleShrink()
    {
        // Hold Left Shift to actively drain size faster
        float rate = Input.GetKey(KeyCode.LeftShift) ? activeShrinkRate : passiveShrinkRate;
        AdjustSize(-rate * Time.deltaTime);
    }

    /// <summary>
    /// Call this from AbsorbableObject or SlimeAbsorber to make the slime grow.
    /// </summary>
    /// <param name="amount">How much to add to CurrentSize.</param>
    public void Grow(float amount)
    {
        AdjustSize(amount);
    }

    private void AdjustSize(float delta)
    {
        CurrentSize = Mathf.Clamp(CurrentSize + delta, minSize, maxSize);
        targetVisualSize = CurrentSize;
        ApplyColliderSizes();
    }

    /// <summary>
    /// Resizes BOTH colliders to match CurrentSize.
    /// The trigger is kept sensorOverlap× larger so it always extends past the
    /// solid collider — this was the root cause of absorption stopping after growth.
    /// </summary>
    private void ApplyColliderSizes()
    {
        float baseRadius = CurrentSize * 0.5f; // 0.5 assumes the base sprite is 1 unit wide

        if (solidCollider != null) solidCollider.radius = baseRadius;
        if (triggerCollider != null) triggerCollider.radius = baseRadius * sensorOverlap;
    }

    private void SmoothVisualSize()
    {
        if (visualTransform == null) return;

        float smoothed = Mathf.Lerp(
            visualTransform.localScale.x,
            targetVisualSize,
            Time.deltaTime * sizeSmoothing
        );
        visualTransform.localScale = new Vector3(smoothed, smoothed, 1f);
    }

    // ── Debug Gizmos ──────────────────────────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
    }
}
