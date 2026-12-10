using System.Text.RegularExpressions;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    public static class SheruBhaiGameState
    {
        public static string SelectedVehicleName = "8)Lamborghini_Urus_Low";
        public static bool MusicMuted = false;

        public static SheruBhaiTouchInput TouchInput;

        /// <summary>
        /// Reads Keyboard (Arrow Keys + WASD) AND iOS Touch Input seamlessly.
        /// </summary>
        public static float GetHorizontalInput()
        {
            float v = 0f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v -= 1f;
            if (TouchInput != null && Mathf.Abs(TouchInput.MoveX) > Mathf.Abs(v)) v = TouchInput.MoveX;
            return Mathf.Clamp(v, -1f, 1f);
        }

        public static float GetVerticalInput()
        {
            float v = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (TouchInput != null && Mathf.Abs(TouchInput.MoveY) > Mathf.Abs(v)) v = TouchInput.MoveY;
            return Mathf.Clamp(v, -1f, 1f);
        }

        public static bool IsSprintHeld() =>
            Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || (TouchInput != null && TouchInput.SprintHeld);

        public static bool IsJumpPressed() =>
            Input.GetKeyDown(KeyCode.Space) || (TouchInput != null && TouchInput.JumpPressed);

        public static bool IsCrouchPressed() =>
            Input.GetKeyDown(KeyCode.C) || (TouchInput != null && TouchInput.CrouchPressed);

        public static bool IsEnterExitPressed() =>
            Input.GetKeyDown(KeyCode.E) || (TouchInput != null && TouchInput.EnterExitPressed);

        public static bool IsFlipPressed() =>
            Input.GetKeyDown(KeyCode.R) || (TouchInput != null && TouchInput.FlipPressed);

        public static bool IsNitroHeld(float throttle) =>
            ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && throttle > 0.1f) || (TouchInput != null && TouchInput.NitroHeld);

        public static bool IsHandbrakeHeld() =>
            Input.GetKey(KeyCode.Space) || (TouchInput != null && TouchInput.DriftHeld);

        public static float GetHeliAltitudeInput()
        {
            float up = (Input.GetKey(KeyCode.Space) || (TouchInput != null && TouchInput.HeliUpHeld) ? 1f : 0f)
                     - (Input.GetKey(KeyCode.LeftControl) || (TouchInput != null && TouchInput.HeliDownHeld) ? 1f : 0f);
            return up;
        }

        public static Vector2 GetTouchLookDelta() => TouchInput != null ? TouchInput.LookDelta : Vector2.zero;
        public static float GetTouchPinchZoom() => TouchInput != null ? TouchInput.PinchZoomDelta : 0f;

        public static string FormatVehicleDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Vehicle";
            string s = Regex.Replace(rawName, @"^\d+\)", "");
            s = s.Replace("_Lowpoly", "").Replace("_Low", "").Replace("_Rigged_DD", "")
                 .Replace("_S", "").Replace("_Shery", "").Replace("_", " ").Trim();
            return string.IsNullOrEmpty(s) ? rawName : s;
        }
    }
}
