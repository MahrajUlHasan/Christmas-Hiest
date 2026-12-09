using UnityEngine;

namespace Heist
{
    /// The flag. Neutral on the ground (pickable), carried (follows the carrier), or in the air (pass).
    public class Gift : MonoBehaviour
    {
        public enum State { Neutral, Carried, InAir }
        public State state = State.Neutral;
        public PlayerController carrier;
        public float bobAmplitude = 0.12f, bobSpeed = 2.5f;

        SpriteRenderer _sr;
        CircleCollider2D _col;
        Vector2 _groundPos, _airFrom, _airTo;
        float _airT, _airDur;
        PlayerController _thrower;
        float _throwerBlockUntil;

        public Vector2 Position => state == State.Carried && carrier != null ? (Vector2)carrier.transform.position : (Vector2)transform.position;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = 15;
            _col = GetComponent<CircleCollider2D>();
            if (_col == null) _col = gameObject.AddComponent<CircleCollider2D>();
            _col.isTrigger = true; _col.radius = 0.45f;
            gameObject.layer = LayerMask.NameToLayer("Zones");
        }

        public void PlaceNeutral(Vector2 pos)
        {
            SetCarrier(null);
            state = State.Neutral; _groundPos = pos; transform.position = pos; _col.enabled = true; _sr.enabled = true;
        }

        public void SetCarrier(PlayerController pc)
        {
            if (carrier != null) { carrier.Carrying = false; ShowCarried(carrier, false); }
            carrier = pc;
            if (pc != null)
            {
                pc.Carrying = true; ShowCarried(pc, true);
                state = State.Carried; _col.enabled = false; _sr.enabled = false; // the player's own gift sprite shows it
            }
        }

        static void ShowCarried(PlayerController pc, bool on)
        {
            var g = pc.transform.Find("Gift"); if (g != null) g.gameObject.SetActive(on);
            var b = pc.transform.Find("Beacon"); if (b != null) { b.gameObject.SetActive(on); var sr = b.GetComponent<SpriteRenderer>(); if (sr != null) sr.color = TeamInfo.Color(pc.teamId); }
        }

        public void Throw(PlayerController from, Vector2 dir, float distance, float duration)
        {
            ThrowTo(from, (Vector2)from.transform.position + dir.normalized * distance, duration);
        }

        /// Lob the gift at an explicit ground target; walls still cut it short along the flight line.
        public void ThrowTo(PlayerController from, Vector2 to, float duration)
        {
            SetCarrier(null);
            _thrower = from; _throwerBlockUntil = Time.time + duration + 1f;
            _airFrom = from.transform.position + Vector3.up * 1.2f; _airTo = to;
            var dir = _airTo - (Vector2)from.transform.position;
            var dist = dir.magnitude;
            if (dist > 0.01f)
            {
                var hit = Physics2D.Raycast(from.transform.position, dir / dist, dist, LayerMask.GetMask("Walls"));
                if (hit.collider != null) _airTo = hit.point - (dir / dist) * 0.4f;
            }
            _airT = 0; _airDur = duration; state = State.InAir; _col.enabled = false; _sr.enabled = true;
            transform.position = _airFrom;
        }

        void Update()
        {
            switch (state)
            {
                case State.Neutral:
                    transform.position = _groundPos + Vector2.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmplitude + bobAmplitude);
                    break;
                case State.InAir:
                    _airT += Time.deltaTime;
                    float u = Mathf.Clamp01(_airT / _airDur);
                    var p = Vector2.Lerp(_airFrom, _airTo, u) + Vector2.up * (Mathf.Sin(u * Mathf.PI) * 1.5f);
                    transform.position = p;
                    if (u >= 1f) { PlaceNeutral(_airTo); MatchManager.Instance?.OnGiftLanded(_airTo); }
                    break;
            }
        }

        void OnTriggerEnter2D(Collider2D other) { TryPickup(other); }
        void OnTriggerStay2D(Collider2D other) { TryPickup(other); }

        void TryPickup(Collider2D other)
        {
            if (state != State.Neutral) return;
            var pc = other.GetComponentInParent<PlayerController>();
            if (pc == null) return;
            if (pc == _thrower && Time.time < _throwerBlockUntil) return;
            MatchManager.Instance?.TryPickup(pc);
        }
    }
}
