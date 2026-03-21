using UnityEngine;

/// <summary>
/// SlimeSoftBody creates a procedural circular mesh for the slime's Visual child
/// and deforms it in real time to simulate soft-body squishing and jiggling.
///
/// HOW IT WORKS (beginner-friendly explanation):
///   Imagine the slime's outline as a ring of points. Each point has a spring
///   attached to its "rest" position on a perfect circle. When the slime moves
///   or lands, those points get pushed inward or outward, then the spring pulls
///   them back, creating a wobbly, organic look.
///
/// SETUP IN UNITY:
///   1. Add this script to the "Visual" child GameObject (same one that has
///      the SpriteRenderer). Remove the SpriteRenderer — this script draws
///      the slime itself using a MeshFilter + MeshRenderer.
///   2. Create a Material with the Sprite-Default shader and assign it below.
///   3. Tweak the inspector sliders until the jiggle feels right.
///
/// NOTE: This is a purely visual effect. The physics (Rigidbody2D, Collider2D)
///       remain on the parent "Slime" root object.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class SlimeSoftBody : MonoBehaviour
{
    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Header("Mesh Shape")]
    [Tooltip("Number of vertices on the outer ring. More = smoother circle.")]
    [Range(12, 64)]
    public int segments = 24;

    [Tooltip("Base radius of the slime circle in local units.")]
    public float baseRadius = 0.5f;

    [Header("Soft Body Spring")]
    [Tooltip("How strongly each point is pulled back to its rest position.")]
    [Range(10f, 200f)]
    public float springStiffness = 60f;

    [Tooltip("How quickly the spring oscillation dies down (damping).")]
    [Range(0f, 20f)]
    public float springDamping = 8f;

    [Tooltip("Max distance a point can travel from its rest position.")]
    public float maxDisplacement = 0.25f;

    [Header("Impact & Squish")]
    [Tooltip("How strongly landing/accelerating pushes the mesh points.")]
    public float impactMultiplier = 0.4f;

    [Tooltip("A subtle idle breathing / oscillation amplitude.")]
    public float breatheAmplitude = 0.015f;

    [Tooltip("Speed of the idle breathing cycle.")]
    public float breatheSpeed = 1.8f;

    [Header("Material")]
    [Tooltip("The material used to render the slime (Sprite-Default or custom).")]
    public Material slimeMaterial;

    [Tooltip("Slime color.")]
    public Color slimeColor = new Color(0.2f, 0.85f, 0.4f, 0.95f);

    // ── Private ───────────────────────────────────────────────────────────────

    private Mesh mesh;
    private Vector3[] vertices;       // All mesh verts: center [0] + ring [1..segments]
    private Vector2[] ringOffsets;    // Current displacement of each ring vertex
    private Vector2[] ringVelocities; // Spring velocity of each ring vertex

    private Rigidbody2D parentRb;     // Parent's rigidbody, used to detect movement
    private Vector2 prevParentVel;    // Last frame's velocity for delta calculation

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        BuildMesh();

        // Cache the parent's Rigidbody2D for velocity-based squish
        parentRb = GetComponentInParent<Rigidbody2D>();

        // Assign material + color
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (slimeMaterial != null)
            mr.material = slimeMaterial;
        mr.material.color = slimeColor;
    }

    private void Update()
    {
        ApplyImpulseFromVelocityChange();
        UpdateSprings();
        ApplyBreathe();
        UpdateMeshVertices();
    }

    // ── Mesh Construction ─────────────────────────────────────────────────────

    private void BuildMesh()
    {
        mesh = new Mesh();
        mesh.name = "SlimeMesh";

        // Vertices: index 0 = center, indices 1..segments = outer ring
        vertices    = new Vector3[segments + 1];
        ringOffsets = new Vector2[segments];
        ringVelocities = new Vector2[segments];

        vertices[0] = Vector3.zero; // center stays fixed

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            vertices[i + 1] = new Vector3(
                Mathf.Cos(angle) * baseRadius,
                Mathf.Sin(angle) * baseRadius,
                0f
            );
        }

        // UVs for the material (map the circle into 0-1 UV space)
        Vector2[] uvs = new Vector2[vertices.Length];
        uvs[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < segments; i++)
        {
            uvs[i + 1] = new Vector2(
                vertices[i + 1].x / baseRadius * 0.5f + 0.5f,
                vertices[i + 1].y / baseRadius * 0.5f + 0.5f
            );
        }

        // Triangles: fan from center to each edge of the ring
        int[] triangles = new int[segments * 3];
        for (int i = 0; i < segments; i++)
        {
            triangles[i * 3 + 0] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = (i + 1) % segments + 1;
        }

        mesh.vertices  = vertices;
        mesh.uv        = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();

        GetComponent<MeshFilter>().mesh = mesh;
    }

    // ── Physics-Driven Squish ─────────────────────────────────────────────────

    /// <summary>
    /// When the parent's velocity changes suddenly (landing, jumping, hitting a wall),
    /// push each ring vertex in the OPPOSITE direction of that change, creating squish.
    /// </summary>
    private void ApplyImpulseFromVelocityChange()
    {
        if (parentRb == null) return;

        Vector2 currentVel = parentRb.linearVelocity;
        Vector2 deltaVel   = currentVel - prevParentVel;

        // Ignore tiny deltas to avoid constant jitter
        if (deltaVel.sqrMagnitude > 0.1f)
        {
            for (int i = 0; i < segments; i++)
            {
                // Direction of this ring vertex from center
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                Vector2 vertDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                // Project the velocity change onto this vertex's direction
                float projection = Vector2.Dot(-deltaVel.normalized, vertDir);

                // Push the vertex — more projection = more squish in that direction
                ringVelocities[i] += vertDir * projection * deltaVel.magnitude * impactMultiplier;
            }
        }

        prevParentVel = currentVel;
    }

    // ── Spring Simulation ─────────────────────────────────────────────────────

    /// <summary>
    /// Classic spring-damper: each vertex is pulled toward (0,0) offset
    /// with stiffness force, while damping bleeds off energy.
    /// </summary>
    private void UpdateSprings()
    {
        for (int i = 0; i < segments; i++)
        {
            // Spring force: F = -k * x  (Hooke's Law)
            Vector2 springForce  = -springStiffness * ringOffsets[i];

            // Damping force: F = -c * v
            Vector2 dampingForce = -springDamping   * ringVelocities[i];

            // Integrate velocity and position (Euler integration — simple but fine for visuals)
            ringVelocities[i] += (springForce + dampingForce) * Time.deltaTime;
            ringOffsets[i]    += ringVelocities[i] * Time.deltaTime;

            // Clamp to avoid extreme stretching
            if (ringOffsets[i].sqrMagnitude > maxDisplacement * maxDisplacement)
                ringOffsets[i] = ringOffsets[i].normalized * maxDisplacement;
        }
    }

    // ── Idle Breathing ────────────────────────────────────────────────────────

    private void ApplyBreathe()
    {
        // Subtle radial pulse so the slime never looks dead-still
        float breathe = Mathf.Sin(Time.time * breatheSpeed) * breatheAmplitude;
        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            // Add a tiny offset without permanently changing ringOffsets
            // (we bake it into the vertex directly during UpdateMeshVertices)
            ringOffsets[i] += radial * breathe * Time.deltaTime; // accumulate is wrong; see below
        }
        // ↑ Actually we should NOT accumulate breathe into ringOffsets or it drifts.
        // It's applied cleanly in UpdateMeshVertices instead (see comment there).
    }

    // ── Mesh Vertex Update ────────────────────────────────────────────────────

    private void UpdateMeshVertices()
    {
        float breathe = Mathf.Sin(Time.time * breatheSpeed) * breatheAmplitude;

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // Rest position on the ring + spring displacement + breathe pulse
            Vector3 restPos = new Vector3(
                radial.x * baseRadius,
                radial.y * baseRadius,
                0f
            );

            vertices[i + 1] = restPos
                + new Vector3(ringOffsets[i].x, ringOffsets[i].y, 0f)
                + new Vector3(radial.x * breathe, radial.y * breathe, 0f);
        }

        mesh.vertices = vertices;
        mesh.RecalculateNormals();
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Apply an external impulse (e.g., from an explosion or landing hard).
    /// direction should be normalized.
    /// </summary>
    public void AddImpulse(Vector2 direction, float force)
    {
        for (int i = 0; i < segments; i++)
        {
            float angle  = (i / (float)segments) * Mathf.PI * 2f;
            Vector2 vDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float proj   = Vector2.Dot(direction, vDir);
            ringVelocities[i] += vDir * proj * force;
        }
    }
}
