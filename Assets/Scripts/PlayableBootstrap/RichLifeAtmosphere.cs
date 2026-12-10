using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Dynamic Time-of-Day atmosphere controller (Auto Cycle, Crisp Morning, Golden Hour, City Night)
    /// giving the open-world city distinct lighting moods for the Rich Life Sim experience.
    /// </summary>
    public sealed class RichLifeAtmosphere : MonoBehaviour
    {
        public static readonly string[] ModeLabels = { "Auto Cycle", "Morning", "Golden Hour", "City Night" };

        private Light _sun;
        private float _cycleTime = 0.28f; // Start in warm late-morning / golden light

        public void Initialize()
        {
            _sun = null;
            foreach (var l in FindObjectsOfType<Light>())
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    _sun = l;
                    break;
                }
            }
        }

        public void Tick(int mode)
        {
            if (_sun == null) return;

            float t;
            switch (mode)
            {
                case 1: t = 0.22f; break; // Morning
                case 2: t = 0.44f; break; // Golden Hour
                case 3: t = 0.80f; break; // City Night
                default:
                    _cycleTime = (_cycleTime + Time.deltaTime / 240f) % 1f;
                    t = _cycleTime;
                    break;
            }

            // Sun angle & color curve
            float elevation = Mathf.Sin(t * Mathf.PI * 2f) * 65f + 12f;
            float azimuth = t * 360f - 40f;
            _sun.transform.rotation = Quaternion.Euler(Mathf.Clamp(elevation, 8f, 75f), azimuth, 0f);

            if (t < 0.35f) // Morning / Bright Day
            {
                _sun.color = Color.Lerp(new Color(1f, 0.94f, 0.84f), Color.white, t / 0.35f);
                _sun.intensity = 1.25f;
                RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.68f);
            }
            else if (t < 0.58f) // Golden Hour / Sunset
            {
                float k = (t - 0.35f) / 0.23f;
                _sun.color = Color.Lerp(new Color(1f, 0.84f, 0.56f), new Color(1f, 0.52f, 0.26f), k);
                _sun.intensity = Mathf.Lerp(1.25f, 0.85f, k);
                RenderSettings.ambientLight = Color.Lerp(new Color(0.62f, 0.50f, 0.40f), new Color(0.32f, 0.24f, 0.36f), k);
            }
            else // City Night
            {
                _sun.color = new Color(0.45f, 0.58f, 0.88f);
                _sun.intensity = 0.42f;
                RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.30f);
            }
        }
    }
}
