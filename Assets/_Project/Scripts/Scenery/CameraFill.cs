using UnityEngine;

namespace MarbleRace.Scenery
{
    /// <summary>
    /// Keeps a camera child covering the orthographic view: the sky quad (fill) or the weather
    /// emitter box (scaled to the view so particles always cover the screen).
    /// </summary>
    public class CameraFill : MonoBehaviour
    {
        public Camera cam;
        public float margin = 1.1f;
        public ParticleSystem weather;
        public float fallSpeed = 1f;

        void LateUpdate() => Fit();

        public void Fit()
        {
            if (!cam) return;
            float h = cam.orthographicSize * 2f * margin;
            float w = h * cam.aspect;
            if (weather)
            {
                var shape = weather.shape;
                shape.scale = new Vector3(w, 0.1f, 1f);
                transform.localPosition = new Vector3(0f, h * 0.5f, transform.localPosition.z);
                var main = weather.main;
                // particles have to cross the whole view during their life
                main.startLifetime = Mathf.Max(4f, h / Mathf.Max(0.3f, fallSpeed) * 1.15f);
            }
            else transform.localScale = new Vector3(w, h, 1f);
        }
    }
}
