using System.Collections.Generic;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Applies custom metallic paint colors to a vehicle's body materials while
    /// preserving glass, wheels, tires, lights, interior, and chrome trim.
    /// </summary>
    public static class RichLifeCarCustomizer
    {
        private static readonly Dictionary<int, Color> OriginalColors = new Dictionary<int, Color>();

        public static void ApplyPaint(GameObject vehicle, int paintIndex)
        {
            if (vehicle == null) return;
            paintIndex = Mathf.Clamp(paintIndex, 0, RichLifeEconomy.PaintFinishes.Length - 1);
            bool resetToFactory = paintIndex == 0;
            Color targetColor = RichLifeEconomy.PaintFinishes[paintIndex].Color;

            foreach (var r in vehicle.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string objName = r.gameObject.name.ToLowerInvariant();
                if (IsExcludedPart(objName)) continue;

                var mats = r.materials;
                bool modified = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;
                    string matName = mat.name.ToLowerInvariant();
                    if (IsExcludedPart(matName)) continue;

                    if (mat.HasProperty("_Color"))
                    {
                        int id = mat.GetInstanceID();
                        if (!OriginalColors.ContainsKey(id))
                        {
                            OriginalColors[id] = mat.color;
                        }
                        mat.color = resetToFactory ? OriginalColors[id] : targetColor;
                        modified = true;
                    }
                    else if (mat.HasProperty("_BaseColor"))
                    {
                        int id = mat.GetInstanceID();
                        if (!OriginalColors.ContainsKey(id))
                        {
                            OriginalColors[id] = mat.GetColor("_BaseColor");
                        }
                        mat.SetColor("_BaseColor", resetToFactory ? OriginalColors[id] : targetColor);
                        modified = true;
                    }
                }
                if (modified) r.materials = mats;
            }
        }

        private static bool IsExcludedPart(string s)
        {
            return s.Contains("glass") || s.Contains("window") || s.Contains("windshield")
                || s.Contains("wheel") || s.Contains("tire") || s.Contains("tyre") || s.Contains("rim")
                || s.Contains("light") || s.Contains("lamp") || s.Contains("glass")
                || s.Contains("interior") || s.Contains("seat") || s.Contains("dash")
                || s.Contains("chrome") || s.Contains("plate") || s.Contains("exhaust")
                || s.Contains("brake") || s.Contains("caliper") || s.Contains("shadow");
        }
    }
}
