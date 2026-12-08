using System.Collections;
using UnityEngine;

namespace Heist
{
    /// Tiny world-space effects: square-pixel bursts and floating text. No prefabs; everything is built in code.
    public class Fx : MonoBehaviour
    {
        static Fx _i;
        static Sprite _square;

        public static Fx Ensure()
        {
            if (_i != null) return _i;
            var go = new GameObject("Fx"); _i = go.AddComponent<Fx>(); DontDestroyOnLoad(go);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false); tex.filterMode = FilterMode.Point;
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); tex.Apply();
            _square = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 16f);
            return _i;
        }

        void Start()
        {
            var mm = MatchManager.Instance; if (mm == null) return;
            mm.HolderChanged += (nc, prev, reason) =>
            {
                if (nc != null) Burst(nc.transform.position + Vector3.up, TeamInfo.Color(nc.teamId), reason == "steal" ? 40 : 18, reason == "steal" ? 7f : 4f);
                if (reason == "steal" && prev != null) Burst(prev.transform.position + Vector3.up, Color.white, 14, 3f);
            };
            mm.GameEvent += (kind, text) => { };
        }

        public static void Burst(Vector3 pos, Color color, int count, float speed)
        {
            Ensure();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("p");
                go.transform.position = pos;
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = _square; sr.color = color; sr.sortingOrder = 50;
                float s = Random.Range(0.5f, 1.5f); go.transform.localScale = Vector3.one * s;
                _i.StartCoroutine(_i.Fly(go.transform, Random.insideUnitCircle.normalized * speed * Random.Range(0.5f, 1f), Random.Range(0.35f, 0.7f)));
            }
        }

        /// Pixel burst that also leaves a quick white ring: used for item use.
        public static void Puff(Vector3 pos, Color color) { Burst(pos, color, 12, 3f); Burst(pos, Color.white, 6, 1.5f); }

        IEnumerator Fly(Transform t, Vector2 v, float life)
        {
            float age = 0; var sr = t.GetComponent<SpriteRenderer>(); var c = sr.color;
            while (age < life)
            {
                age += Time.deltaTime;
                t.position += (Vector3)(v * Time.deltaTime);
                v *= 0.9f; v += Vector2.down * 6f * Time.deltaTime;
                sr.color = new Color(c.r, c.g, c.b, 1f - age / life);
                yield return null;
            }
            Destroy(t.gameObject);
        }
    }
}
