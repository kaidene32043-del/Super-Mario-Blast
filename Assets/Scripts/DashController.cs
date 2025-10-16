using UnityEngine;

/// <summary>
/// DashController: attach to the player GameObject to enable a short dash ability.
/// - Uses Rigidbody2D to move the player during the dash.
/// - Configurable dashSpeed, dashTime and dashCooldown.
/// - Optionally makes the player invincible during the dash (will try to call SetInvincible(bool)
///   on any PlayerController component; if not present it will try to set a public "isInvincible" field).
/// - Cancels dash on collision with environment.
/// - Default dash input: "Dash" (create this Input in the Input Manager) or LeftShift/RightShift.
/// </summary>

public class DashController : MonoBehaviour
{
    [Header("Dash Settings")]
    public float dashSpeed = 25f;
    public float dashTime = 0.12f;
    public float dashCooldown = 1.0f;
    public bool invincibleDuringDash = true;

    // If true the dash can be triggered in mid-air
    public bool allowAirDash = true;

    private Rigidbody2D rb;
    private float lastDashTime = -Mathf.Infinity;
    private bool isDashing = false;
    private float dashTimer = 0f;
    private Vector2 dashDirection = Vector2.right;
    private float originalGravity;

    // optional, if your PlayerController exposes methods/fields we will attempt to call them via reflection
    private Component playerControllerComp = null;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null) Debug.LogWarning("DashController requires a Rigidbody2D on the same GameObject.");
        originalGravity = rb != null ? rb.gravityScale : 1f;

        // try to find a PlayerController component if present so we can set invincibility during dash
        playerControllerComp = GetComponent("PlayerController");
    }

    void Update()
    {
        // Dash input: priority to Input Manager "Dash" button, fallback to Shift keys
        if (Input.GetButtonDown("Dash") || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
        {
            TryDash();
        }

        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            // maintain dash velocity for the duration
            if (rb != null)
                rb.velocity = dashDirection * dashSpeed;

            if (dashTimer <= 0f)
            {
                EndDash();
            }
        }
    }

    void TryDash()
    {
        // cooldown check
        if (Time.time < lastDashTime + dashCooldown) return;

        // if not allowed in air, require grounded; try to check for a common "isGrounded" field or method on a PlayerController if present
        if (!allowAirDash)
        {
            bool grounded = true; // default to true if we can't detect

            if (playerControllerComp != null)
            {
                var t = playerControllerComp.GetType();
                var prop = t.GetProperty("IsGrounded");
                if (prop != null) grounded = (bool)prop.GetValue(playerControllerComp);
                else
                {
                    var fld = t.GetField("isGrounded");
                    if (fld != null) grounded = (bool)fld.GetValue(playerControllerComp);
                }
            }

            if (!grounded) return;
        }

        // determine dash direction: prefer player input horizontal, fallback to facing direction (localScale.x) if available
        float inputX = Input.GetAxisRaw("Horizontal");
        if (Mathf.Abs(inputX) > 0.1f)
        {
            dashDirection = new Vector2(Mathf.Sign(inputX), 0f);
        }
        else
        {
            // try to determine facing from localScale.x
            if (transform.localScale.x != 0)
                dashDirection = transform.localScale.x > 0 ? Vector2.right : Vector2.left;
            else
                dashDirection = Vector2.right;
        }

        StartDash();
    }

    void StartDash()
    {
        if (rb == null) return;

        isDashing = true;
        dashTimer = dashTime;
        lastDashTime = Time.time;

        // temporarily remove gravity so dash is a straight horizontal movement
        rb.gravityScale = 0f;

        // make invincible if possible
        if (invincibleDuringDash) SetPlayerInvincible(true);

        // optional: zero out existing y velocity so dash is consistent
        rb.velocity = new Vector2(dashDirection.x * dashSpeed, 0f);
    }

    void EndDash()
    {
        isDashing = false;
        if (rb != null) rb.gravityScale = originalGravity;
        if (invincibleDuringDash) SetPlayerInvincible(false);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        // if we hit the environment while dashing, stop the dash early
        if (isDashing)
        {
            // simple check: stop dashing when colliding with anything that's not the player
            if (!collision.collider.isTrigger)
            {
                EndDash();
            }
        }
    }

    private void SetPlayerInvincible(bool val)
    {
        if (playerControllerComp == null) return;

        var t = playerControllerComp.GetType();
        var method = t.GetMethod("SetInvincible");
        if (method != null)
        {
            try { method.Invoke(playerControllerComp, new object[] { val }); }
            catch { }
            return;
        }

        // try common field/property names
        var field = t.GetField("isInvincible");
        if (field != null)
        {
            try { field.SetValue(playerControllerComp, val); }
            catch { }
            return;
        }

        var prop = t.GetProperty("IsInvincible");
        if (prop != null && prop.CanWrite)
        {
            try { prop.SetValue(playerControllerComp, val, null); }
            catch { }
            return;
        }
    }

    // optional helper to query if dash is ready
    public bool IsDashReady()
    {
        return Time.time >= lastDashTime + dashCooldown;
    }
}