using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Responsive multi-touch input & virtual controls for iOS (iPhone & iPad)
    /// rendered in a virtual 720p coordinate space so buttons stay finger-sized
    /// across all Retina screen sizes. Supports simultaneous left-thumb movement/steering,
    /// right-side touch camera look, pinch-to-zoom, and action buttons.
    /// </summary>
    public sealed class SheruBhaiTouchInput : MonoBehaviour
    {
        public bool EnabledOnDesktopPreview { get; set; }
        public bool IsTouchUiActive => Application.isMobilePlatform || EnabledOnDesktopPreview;

        public float MoveX { get; private set; }
        public float MoveY { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public float PinchZoomDelta { get; private set; }

        public bool SprintHeld { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool CrouchPressed { get; private set; }
        public bool EnterExitPressed { get; private set; }
        public bool FlipPressed { get; private set; }

        // Vehicle pedals
        public bool GasHeld { get; private set; }
        public bool BrakeHeld { get; private set; }
        public bool DriftHeld { get; private set; }
        public bool NitroHeld { get; private set; }
        public bool SteerLeftHeld { get; private set; }
        public bool SteerRightHeld { get; private set; }
        public bool HeliUpHeld { get; private set; }
        public bool HeliDownHeld { get; private set; }

        // Internal multi-touch tracking
        private int _joyFingerId = -1;
        private Vector2 _joyOrigin;
        private Vector2 _joyKnob;
        private int _lookFingerId = -1;
        private Vector2 _lastLookPos;
        private float _lastPinchDist;

        private bool _sprintToggle;
        private bool _jumpQueued;
        private bool _crouchQueued;
        private bool _enterExitQueued;
        private bool _flipQueued;

        // Virtual button rects (in virtual 720p GUI coordinates, origin top-left)
        private Rect _joyZone;
        private Rect _steerLeftRect;
        private Rect _steerRightRect;
        private Rect _gasRect;
        private Rect _brakeRect;
        private Rect _driftRect;
        private Rect _nitroRect;
        private Rect _jumpRect;
        private Rect _sprintRect;
        private Rect _crouchRect;
        private Rect _enterRect;
        private Rect _flipRect;
        private Rect _heliUpRect;
        private Rect _heliDownRect;

        // Cached textures & styles
        private bool _stylesReady;
        private Texture2D _circleOuterTex;
        private Texture2D _circleKnobTex;
        private Texture2D _btnDarkTex;
        private Texture2D _btnActiveTex;
        private Texture2D _btnGoldTex;
        private Texture2D _btnGreenTex;
        private Texture2D _btnRedTex;
        private GUIStyle _touchBtnStyle;
        private GUIStyle _touchBtnActiveStyle;
        private GUIStyle _touchBtnGoldStyle;
        private GUIStyle _touchBtnGreenStyle;
        private GUIStyle _touchBtnRedStyle;

        public float VirtualScale => Mathf.Max(0.5f, Screen.height / 720f);
        public float VirtualWidth => Screen.width / VirtualScale;
        public float VirtualHeight => 720f;

        public void ConsumeFrameInput(bool inVehicle, bool isHelicopter, bool showEnterPrompt, bool isGarage)
        {
            JumpPressed = _jumpQueued;
            CrouchPressed = _crouchQueued;
            EnterExitPressed = _enterExitQueued;
            FlipPressed = _flipQueued;
            _jumpQueued = false;
            _crouchQueued = false;
            _enterExitQueued = false;
            _flipQueued = false;

            LookDelta = Vector2.zero;
            PinchZoomDelta = 0f;

            if (!IsTouchUiActive)
            {
                MoveX = 0f;
                MoveY = 0f;
                SprintHeld = false;
                ResetVehiclePedals();
                return;
            }

            UpdateButtonLayout(VirtualWidth, VirtualHeight);
            ProcessTouches(inVehicle, isHelicopter, showEnterPrompt, isGarage);
        }

        private void ResetVehiclePedals()
        {
            GasHeld = false;
            BrakeHeld = false;
            DriftHeld = false;
            NitroHeld = false;
            SteerLeftHeld = false;
            SteerRightHeld = false;
            HeliUpHeld = false;
            HeliDownHeld = false;
        }

        private void UpdateButtonLayout(float vw, float vh)
        {
            // Left thumbstick area (on-foot)
            _joyZone = new Rect(26f, vh - 230f, 200f, 200f);

            // Vehicle steering pedals (bottom-left)
            _steerLeftRect = new Rect(28f, vh - 126f, 108f, 96f);
            _steerRightRect = new Rect(148f, vh - 126f, 108f, 96f);

            // Vehicle gas/brake/nitro/drift (bottom-right)
            _gasRect = new Rect(vw - 126f, vh - 146f, 98f, 118f);
            _brakeRect = new Rect(vw - 238f, vh - 122f, 98f, 94f);
            _nitroRect = new Rect(vw - 126f, vh - 234f, 98f, 74f);
            _driftRect = new Rect(vw - 238f, vh - 210f, 98f, 74f);
            _flipRect = new Rect(vw - 344f, vh - 102f, 92f, 64f);

            // Helicopter altitude buttons
            _heliUpRect = new Rect(vw - 126f, vh - 224f, 98f, 84f);
            _heliDownRect = new Rect(vw - 126f, vh - 126f, 98f, 84f);

            // On-foot action buttons (bottom-right)
            _jumpRect = new Rect(vw - 128f, vh - 134f, 100f, 96f);
            _sprintRect = new Rect(vw - 242f, vh - 120f, 100f, 82f);
            _crouchRect = new Rect(vw - 128f, vh - 226f, 100f, 76f);

            // Shared Enter / Exit vehicle button
            _enterRect = new Rect(vw - 242f, vh - 226f, 100f, 76f);
        }

        private void ProcessTouches(bool inVehicle, bool isHelicopter, bool showEnterPrompt, bool isGarage)
        {
            ResetVehiclePedals();

            if (Input.touchCount == 0)
            {
                _joyFingerId = -1;
                _lookFingerId = -1;
                _lastPinchDist = 0f;
                MoveX = 0f;
                MoveY = 0f;
                SprintHeld = _sprintToggle;
                return;
            }

            float scale = VirtualScale;
            float vh = VirtualHeight;

            // 2-finger pinch zoom (Garage or City)
            if (Input.touchCount == 2 && _joyFingerId == -1)
            {
                var t0 = Input.GetTouch(0);
                var t1 = Input.GetTouch(1);
                float dist = Vector2.Distance(t0.position, t1.position);
                if (_lastPinchDist > 0.1f)
                {
                    PinchZoomDelta = (dist - _lastPinchDist) / (Screen.height * 0.45f);
                }
                _lastPinchDist = dist;
            }
            else
            {
                _lastPinchDist = 0f;
            }

            bool joyStillDown = false;
            bool lookStillDown = false;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                // Convert screen touch (bottom-left origin) to virtual GUI coords (top-left origin)
                Vector2 guiPos = new Vector2(t.position.x / scale, vh - (t.position.y / scale));

                // Skip top-left HUD bar
                bool inTopHud = guiPos.x < 390f && guiPos.y < 140f;
                if (isGarage)
                {
                    bool inGarageUi = inTopHud || guiPos.y > vh - 150f || guiPos.x > VirtualWidth - 260f;
                    if (!inGarageUi && t.phase == TouchPhase.Moved && Input.touchCount == 1)
                    {
                        LookDelta += t.deltaPosition * (0.28f / scale);
                    }
                    continue;
                }

                if (inVehicle)
                {
                    if (_steerLeftRect.Contains(guiPos)) { SteerLeftHeld = true; continue; }
                    if (_steerRightRect.Contains(guiPos)) { SteerRightHeld = true; continue; }
                    if (_enterRect.Contains(guiPos))
                    {
                        if (t.phase == TouchPhase.Began) _enterExitQueued = true;
                        continue;
                    }

                    if (isHelicopter)
                    {
                        if (_heliUpRect.Contains(guiPos)) { HeliUpHeld = true; continue; }
                        if (_heliDownRect.Contains(guiPos)) { HeliDownHeld = true; continue; }
                        if (_brakeRect.Contains(guiPos)) { BrakeHeld = true; continue; }
                        if (_driftRect.Contains(guiPos)) { GasHeld = true; continue; }
                    }
                    else
                    {
                        if (_gasRect.Contains(guiPos)) { GasHeld = true; continue; }
                        if (_brakeRect.Contains(guiPos)) { BrakeHeld = true; continue; }
                        if (_nitroRect.Contains(guiPos)) { NitroHeld = true; GasHeld = true; continue; }
                        if (_driftRect.Contains(guiPos)) { DriftHeld = true; continue; }
                        if (_flipRect.Contains(guiPos))
                        {
                            if (t.phase == TouchPhase.Began) _flipQueued = true;
                            continue;
                        }
                    }
                }
                else
                {
                    // On-foot buttons
                    if (_jumpRect.Contains(guiPos))
                    {
                        if (t.phase == TouchPhase.Began) _jumpQueued = true;
                        continue;
                    }
                    if (_crouchRect.Contains(guiPos))
                    {
                        if (t.phase == TouchPhase.Began) _crouchQueued = true;
                        continue;
                    }
                    if (_sprintRect.Contains(guiPos))
                    {
                        if (t.phase == TouchPhase.Began) _sprintToggle = !_sprintToggle;
                        continue;
                    }
                    if (showEnterPrompt && _enterRect.Contains(guiPos))
                    {
                        if (t.phase == TouchPhase.Began) _enterExitQueued = true;
                        continue;
                    }

                    // Virtual thumbstick
                    if (_joyFingerId == -1 && t.phase == TouchPhase.Began && _joyZone.Contains(guiPos))
                    {
                        _joyFingerId = t.fingerId;
                        _joyOrigin = _joyZone.center;
                        _joyKnob = guiPos;
                    }

                    if (t.fingerId == _joyFingerId)
                    {
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        {
                            _joyFingerId = -1;
                        }
                        else
                        {
                            joyStillDown = true;
                            Vector2 delta = guiPos - _joyOrigin;
                            float maxR = 68f;
                            if (delta.magnitude > maxR) delta = delta.normalized * maxR;
                            _joyKnob = _joyOrigin + delta;
                            MoveX = Mathf.Clamp(delta.x / maxR, -1f, 1f);
                            MoveY = Mathf.Clamp(-delta.y / maxR, -1f, 1f);
                        }
                        continue;
                    }
                }

                // Free camera drag on remaining screen area
                if (!inTopHud)
                {
                    if (_lookFingerId == -1 && t.phase == TouchPhase.Began)
                    {
                        _lookFingerId = t.fingerId;
                        _lastLookPos = t.position;
                    }
                    if (t.fingerId == _lookFingerId)
                    {
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        {
                            _lookFingerId = -1;
                        }
                        else
                        {
                            lookStillDown = true;
                            Vector2 d = t.position - _lastLookPos;
                            _lastLookPos = t.position;
                            LookDelta += d * (0.24f / scale);
                        }
                    }
                }
            }

            if (!joyStillDown)
            {
                _joyFingerId = -1;
                if (!inVehicle)
                {
                    MoveX = 0f;
                    MoveY = 0f;
                }
            }
            if (!lookStillDown) _lookFingerId = -1;

            if (inVehicle)
            {
                MoveX = (SteerRightHeld ? 1f : 0f) - (SteerLeftHeld ? 1f : 0f);
                MoveY = (GasHeld ? 1f : 0f) - (BrakeHeld ? 1f : 0f);
            }

            SprintHeld = _sprintToggle;
        }

        private static Texture2D MakeRoundedRectTex(int size, Color fill, Color border, bool circle)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float r = half - 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half + 0.5f;
                    float dy = y - half + 0.5f;
                    if (circle)
                    {
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist > r) tex.SetPixel(x, y, Color.clear);
                        else if (dist > r - 3f) tex.SetPixel(x, y, border);
                        else tex.SetPixel(x, y, fill);
                    }
                    else
                    {
                        bool edge = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                        tex.SetPixel(x, y, edge ? border : fill);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _circleOuterTex = MakeRoundedRectTex(128, new Color(0.08f, 0.10f, 0.14f, 0.45f), new Color(1f, 1f, 1f, 0.55f), true);
            _circleKnobTex = MakeRoundedRectTex(64, new Color(1f, 0.80f, 0.25f, 0.88f), Color.white, true);
            _btnDarkTex = MakeRoundedRectTex(32, new Color(0.08f, 0.10f, 0.14f, 0.68f), new Color(1f, 1f, 1f, 0.35f), false);
            _btnActiveTex = MakeRoundedRectTex(32, new Color(0.24f, 0.36f, 0.52f, 0.85f), new Color(1f, 0.85f, 0.35f, 0.9f), false);
            _btnGoldTex = MakeRoundedRectTex(32, new Color(0.92f, 0.64f, 0.12f, 0.92f), Color.white, false);
            _btnGreenTex = MakeRoundedRectTex(32, new Color(0.14f, 0.58f, 0.28f, 0.84f), new Color(0.55f, 1f, 0.68f, 0.8f), false);
            _btnRedTex = MakeRoundedRectTex(32, new Color(0.72f, 0.18f, 0.18f, 0.84f), new Color(1f, 0.6f, 0.6f, 0.8f), false);

            _touchBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _btnDarkTex, textColor = Color.white },
                hover = { background = _btnDarkTex, textColor = Color.white },
                active = { background = _btnActiveTex, textColor = Color.white }
            };
            _touchBtnActiveStyle = new GUIStyle(_touchBtnStyle) { normal = { background = _btnActiveTex, textColor = Color.white } };
            _touchBtnGoldStyle = new GUIStyle(_touchBtnStyle) { normal = { background = _btnGoldTex, textColor = Color.black } };
            _touchBtnGreenStyle = new GUIStyle(_touchBtnStyle) { normal = { background = _btnGreenTex, textColor = Color.white } };
            _touchBtnRedStyle = new GUIStyle(_touchBtnStyle) { normal = { background = _btnRedTex, textColor = Color.white } };
        }

        public void DrawTouchControls(bool inVehicle, bool isHelicopter, bool showEnterPrompt, string enterLabel)
        {
            if (!IsTouchUiActive) return;
            EnsureStyles();

            float vw = VirtualWidth;
            float vh = VirtualHeight;
            UpdateButtonLayout(vw, vh);

            // On desktop preview (no actual touches), allow mouse clicking the touch buttons too
            bool desktopPreview = !Application.isMobilePlatform && EnabledOnDesktopPreview;

            if (inVehicle)
            {
                if (GUI.RepeatButton(_steerLeftRect, "◀", SteerLeftHeld ? _touchBtnActiveStyle : _touchBtnStyle) && desktopPreview)
                    SteerLeftHeld = true;
                if (GUI.RepeatButton(_steerRightRect, "▶", SteerRightHeld ? _touchBtnActiveStyle : _touchBtnStyle) && desktopPreview)
                    SteerRightHeld = true;

                if (GUI.Button(_enterRect, "EXIT", _touchBtnGoldStyle) && desktopPreview)
                    _enterExitQueued = true;

                if (isHelicopter)
                {
                    if (GUI.RepeatButton(_heliUpRect, "UP ▲", HeliUpHeld ? _touchBtnActiveStyle : _touchBtnGreenStyle) && desktopPreview)
                        HeliUpHeld = true;
                    if (GUI.RepeatButton(_heliDownRect, "DOWN ▼", HeliDownHeld ? _touchBtnActiveStyle : _touchBtnRedStyle) && desktopPreview)
                        HeliDownHeld = true;
                    if (GUI.RepeatButton(_driftRect, "FWD", GasHeld ? _touchBtnActiveStyle : _touchBtnStyle) && desktopPreview)
                        GasHeld = true;
                    if (GUI.RepeatButton(_brakeRect, "BACK", BrakeHeld ? _touchBtnActiveStyle : _touchBtnStyle) && desktopPreview)
                        BrakeHeld = true;
                }
                else
                {
                    if (GUI.RepeatButton(_gasRect, "GAS", GasHeld ? _touchBtnActiveStyle : _touchBtnGreenStyle) && desktopPreview)
                        GasHeld = true;
                    if (GUI.RepeatButton(_brakeRect, "BRAKE\nREV", BrakeHeld ? _touchBtnActiveStyle : _touchBtnRedStyle) && desktopPreview)
                        BrakeHeld = true;
                    if (GUI.RepeatButton(_nitroRect, "NITRO", NitroHeld ? _touchBtnActiveStyle : _touchBtnGoldStyle) && desktopPreview)
                    {
                        NitroHeld = true;
                        GasHeld = true;
                    }
                    if (GUI.RepeatButton(_driftRect, "DRIFT", DriftHeld ? _touchBtnActiveStyle : _touchBtnStyle) && desktopPreview)
                        DriftHeld = true;
                    if (GUI.Button(_flipRect, "FLIP", _touchBtnStyle) && desktopPreview)
                        _flipQueued = true;
                }
            }
            else
            {
                // Draw virtual thumbstick
                Rect outer = new Rect(_joyZone.center.x - 74f, _joyZone.center.y - 74f, 148f, 148f);
                GUI.DrawTexture(outer, _circleOuterTex);

                Vector2 knobCenter = _joyFingerId != -1 ? _joyKnob : _joyZone.center;
                Rect knob = new Rect(knobCenter.x - 32f, knobCenter.y - 32f, 64f, 64f);
                GUI.DrawTexture(knob, _circleKnobTex);

                if (GUI.Button(_jumpRect, "JUMP", _touchBtnGreenStyle) && desktopPreview)
                    _jumpQueued = true;
                if (GUI.Button(_sprintRect, _sprintToggle ? "SPRINT\nON" : "SPRINT", _sprintToggle ? _touchBtnGoldStyle : _touchBtnStyle) && desktopPreview)
                    _sprintToggle = !_sprintToggle;
                if (GUI.Button(_crouchRect, "CROUCH", _touchBtnStyle) && desktopPreview)
                    _crouchQueued = true;

                if (showEnterPrompt)
                {
                    if (GUI.Button(_enterRect, enterLabel, _touchBtnGoldStyle) && desktopPreview)
                        _enterExitQueued = true;
                }
            }
        }
    }
}
