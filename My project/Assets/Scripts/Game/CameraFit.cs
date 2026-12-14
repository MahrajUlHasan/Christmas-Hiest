using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heist
{
    /// Fits the whole map into the camera's viewport at any window size. The Pixel Perfect Camera only scales by
    /// whole numbers, so in a 1280x720 window a 960x544 map stayed at 1x with big black borders. This scales freely
    /// (point-filtered sprites stay crisp) and keeps the HUD side panel area free.
    [RequireComponent(typeof(Camera))]
    public class CameraFit : MonoBehaviour
    {
        [Tooltip("Share of the screen width the map may use; the rest is the HUD side panel.")]
        public float mapWidthShare = 0.76f;
        public float margin = 0.25f; // world units of breathing room around the map

        Camera _cam;
        MapInfo _map;
        int _w, _h;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        static void Attach()
        {
            var cam = Camera.main;
            if (cam == null || FindFirstObjectByType<MapInfo>() == null) return;
            if (cam.GetComponent<CameraFit>() == null) cam.gameObject.AddComponent<CameraFit>();
        }

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _map = FindFirstObjectByType<MapInfo>();
            var pp = GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
            if (pp != null) pp.enabled = false; // it forces integer zoom and overrides orthographicSize
        }

        void LateUpdate()
        {
            if (_map == null || (Screen.width == _w && Screen.height == _h)) return;
            _w = Screen.width; _h = Screen.height;
            _cam.rect = new Rect(0, 0, mapWidthShare, 1);
            float aspect = _w * mapWidthShare / Mathf.Max(1, _h);
            float halfW = _map.size.x / 2f + margin, halfH = _map.size.y / 2f + margin;
            _cam.orthographicSize = Mathf.Max(halfH, halfW / aspect);
            _cam.transform.position = new Vector3(_map.size.x / 2f, _map.size.y / 2f, _cam.transform.position.z);
        }
    }
}
