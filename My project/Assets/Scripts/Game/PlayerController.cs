using UnityEngine;

namespace Heist
{
    /// Top-down movement + dash for one player. Numbers come from the design doc (tuning knobs).
    /// Input is pushed in from outside (phone via HeistClient, or DebugKeyboardInput) through SetMove/Dash.
    [RequireComponent(typeof(Rigidbody2D), typeof(PlayerStatus))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Identity")]
        public string playerName = "Player";
        public string teamId = "t1";

        [Header("Tuning (design doc)")]
        public float baseSpeed = 6f;
        public float carrierSpeed = 5f;
        public float dashDistance = 2.5f;
        public float dashTime = 0.2f;
        public float dashCooldown = 3f;
        public float accel = 40f;           // how fast velocity reaches the target (snappy but not instant)
        public float iceAccel = 4f;         // on ice: barely any steering

        [Header("Refs")]
        public SpriteAnimator anim;
        public Transform visual;            // child holding sprite(s), bobs with walk

        public bool Carrying { get; set; }
        public Vector2 Facing { get; private set; } = Vector2.down;
        public int Elevation { get; set; }  // 0 ground, 1 high
        public bool IsDashing => Time.time < _dashUntil;
        public float DashReadyAt => _dashReadyAt;

        Rigidbody2D _rb;
        PlayerStatus _status;
        Vector2 _move;            // last input, normalized
        Vector2 _externalPush;    // conveyors etc, reset each FixedUpdate
        float _dashUntil, _dashReadyAt;
        Vector2 _dashDir;
        float _speedMul = 1f;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _status = GetComponent<PlayerStatus>();
            _rb.gravityScale = 0;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (anim == null) anim = GetComponentInChildren<SpriteAnimator>();
        }

        void OnEnable() { MatchManager.Instance?.Register(this); }
        void OnDisable() { MatchManager.Instance?.Unregister(this); }

        // ---- input (called by HeistClient / DebugKeyboardInput)
        public void SetMove(Vector2 move)
        {
            if (move.sqrMagnitude > 1) move.Normalize();
            _move = move;
        }

        public bool Dash()
        {
            if (!_status.CanAct || IsDashing || Time.time < _dashReadyAt) return false;
            var dir = _move.sqrMagnitude > 0.01f ? _move.normalized : Facing;
            _dashDir = dir;
            _dashUntil = Time.time + dashTime;
            _dashReadyAt = _dashUntil + dashCooldown;
            Facing = dir;
            return true;
        }

        /// Called by zones (conveyor) every physics step they overlap.
        public void AddPush(Vector2 v) => _externalPush += v;

        Vector2 _knock;
        /// Shove the player `distance` units along `dir` over ~0.2 s (steal recoil, dash shove, shield block).
        public void Knockback(Vector2 dir, float distance)
        {
            if (dir.sqrMagnitude < 0.001f) dir = -Facing;
            _knock = dir.normalized * (distance / 0.2f);
            _dashUntil = 0; // a hit ends a dash
        }

        /// Teleport-ish pull used by the candy cane hook: moves the body, keeps physics happy.
        public void PullTo(Vector2 target) { _rb.position = target; _knock = Vector2.zero; }

        void OnCollisionEnter2D(Collision2D c)
        {
            var other = c.collider.GetComponentInParent<PlayerController>();
            if (other != null) MatchManager.Instance?.OnPlayersTouch(this, other);
        }
        void OnCollisionStay2D(Collision2D c)
        {
            var other = c.collider.GetComponentInParent<PlayerController>();
            if (other != null) MatchManager.Instance?.OnPlayersTouch(this, other);
        }
        public void SetSpeedMultiplier(float m) => _speedMul = m;

        void FixedUpdate()
        {
            var move = _move;
            if (_status.Has(StatusKind.reversed)) move = -move;
            if (!_status.CanAct) move = Vector2.zero;

            float speed = Carrying ? carrierSpeed : baseSpeed;
            if (_status.Has(StatusKind.sped)) speed *= 1.5f;
            if (_status.Has(StatusKind.slowed)) speed *= 0.7f;
            if (_status.Has(StatusKind.sacked)) speed = 3f;
            speed *= _speedMul;

            Vector2 target;
            float a = _status.Has(StatusKind.on_ice) ? iceAccel : accel;
            if (IsDashing)
            {
                target = _dashDir * (dashDistance / dashTime);
                a = 1000f; // dash is instant
            }
            else target = move * speed;

            if (_knock.sqrMagnitude > 0.01f)
            {
                target = _knock; a = 1000f;
                _knock = Vector2.MoveTowards(_knock, Vector2.zero, (_knock.magnitude / 0.2f) * Time.fixedDeltaTime);
            }
            var v = Vector2.MoveTowards(_rb.linearVelocity, target + _externalPush, a * Time.fixedDeltaTime);
            _rb.linearVelocity = v;
            _externalPush = Vector2.zero;
            _speedMul = 1f;

            if (!IsDashing && move.sqrMagnitude > 0.01f) Facing = move.normalized;
        }

        void Update()
        {
            if (anim == null) return;
            if (_status.Has(StatusKind.frozen)) anim.Play("frozen", Facing);
            else if (_status.Has(StatusKind.stunned)) anim.Play("stunned", Facing);
            else if (IsDashing) anim.Play("dash", Facing);
            else if (_rb.linearVelocity.sqrMagnitude > 0.2f) anim.Play("walk", Facing);
            else anim.Play("idle", Facing);
        }
    }
}
