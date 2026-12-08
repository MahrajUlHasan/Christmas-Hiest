using UnityEngine;

namespace Heist
{
    /// Pulsing ring under the gift carrier so the whole room can find them.
    public class BeaconPulse : MonoBehaviour
    {
        Vector3 _base;
        void OnEnable() { _base = transform.localScale; }
        void Update()
        {
            float k = 1f + Mathf.Sin(Time.time * 6f) * 0.18f;
            transform.localScale = new Vector3(_base.x * k, _base.y * k, 1);
        }
    }
}
