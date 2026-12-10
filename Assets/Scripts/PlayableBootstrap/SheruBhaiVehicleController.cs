using System.Collections.Generic;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Arcade-GTA WheelCollider vehicle controller with automatic front/rear wheel detection,
    /// visual wheel mesh sync, anti-roll stabilization, Nitro boost, handbrake drift, flip
    /// recovery, dynamic chase camera, plus graceful Bike & Helicopter flight modes.
    /// </summary>
    public sealed class SheruBhaiVehicleController : MonoBehaviour
    {
        private sealed class WheelSlot
        {
            public WheelCollider Collider;
            public Transform Visual;
            public bool IsFront;
            public Vector3 VisualOffset;
            public Quaternion VisualRotOffset;
        }

        public float maxMotorTorque = 2400f;
        public float maxBrakeTorque = 4200f;
        public float maxSteerAngle = 34f;
        public float topSpeedKmh = 175f;
        public float nitroMultiplier = 1.65f;
        public float downforce = 65f;

        private Transform _vehicle;
        private Rigidbody _rb;
        private Camera _cam;
        private SheruBhaiAudioManager _audio;
        private readonly List<WheelSlot> _wheels = new List<WheelSlot>();
        private readonly List<Transform> _rotors = new List<Transform>();

        private bool _isHelicopter;
        private bool _useWheelPhysics;
        private float _arcadeSpeed;
        private float _camYawOffset;
        private float _camPitch = 14f;
        private float _camDistance = 7.2f;
        private int _lastGear = 1;

        public Transform ActiveVehicle => _vehicle;
        public bool IsHelicopter => _isHelicopter;
        public float SpeedKmh
        {
            get
            {
                if (_vehicle == null) return 0f;
                if (_useWheelPhysics && _rb != null) return _rb.velocity.magnitude * 3.6f;
                return Mathf.Abs(_arcadeSpeed) * 3.6f;
            }
        }

        public void Initialize(Camera cam, SheruBhaiAudioManager audio)
        {
            _cam = cam;
            _audio = audio;
        }

        public void EnterVehicle(Transform vehicle)
        {
            _vehicle = vehicle;
            _wheels.Clear();
            _rotors.Clear();
            _arcadeSpeed = 0f;
            _camYawOffset = 0f;
            _camPitch = 14f;
            _lastGear = 1;

            string lower = vehicle.name.ToLowerInvariant();
            _isHelicopter = lower.Contains("heli") || lower.Contains("chopper");

            _rb = vehicle.GetComponent<Rigidbody>();
            if (_rb == null) _rb = vehicle.gameObject.AddComponent<Rigidbody>();

            // Disable any embedded vehicle cameras/listeners
            foreach (var c in vehicle.GetComponentsInChildren<Camera>(true))
            {
                if (c.targetTexture == null) c.enabled = false;
            }
            foreach (var al in vehicle.GetComponentsInChildren<AudioListener>(true))
            {
                al.enabled = false;
            }

            if (_isHelicopter)
            {
                _useWheelPhysics = false;
                _rb.isKinematic = true;
                _camDistance = 12.5f;
                foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                {
                    string tn = t.name.ToLowerInvariant();
                    if (tn.Contains("rotor") || tn.Contains("blade") || tn.Contains("prop"))
                        _rotors.Add(t);
                }
            }
            else
            {
                SetupWheelColliders();
                _useWheelPhysics = _wheels.Count >= 4;
                if (_useWheelPhysics)
                {
                    _rb.isKinematic = false;
                    _rb.useGravity = true;
                    _rb.mass = Mathf.Clamp(_rb.mass, 1100f, 2400f);
                    _rb.drag = 0.06f;
                    _rb.angularDrag = 0.5f;
                    _rb.centerOfMass = new Vector3(0f, -0.45f, 0.1f);
                    _rb.interpolation = RigidbodyInterpolation.Interpolate;
                    _camDistance = 6.8f;
                }
                else
                {
                    // Motorbike / non-4-wheel fallback: stable upright arcade physics
                    _rb.isKinematic = true;
                    _camDistance = 5.2f;
                }
            }

            _audio?.PlayEngineStart();
        }

        public Vector3 ExitVehicle()
        {
            Vector3 exitPos = Vector3.zero;
            if (_vehicle != null)
            {
                exitPos = _vehicle.position + _vehicle.right * -2.6f + Vector3.up * 1.1f;
                if (_useWheelPhysics && _rb != null)
                {
                    foreach (var w in _wheels)
                    {
                        w.Collider.motorTorque = 0f;
                        w.Collider.brakeTorque = maxBrakeTorque;
                    }
                }
            }

            _vehicle = null;
            _rb = null;
            _wheels.Clear();
            _rotors.Clear();
            _audio?.UpdateVehicleAudio(false, 0f, 0f, false, false);
            return exitPos;
        }

        private void SetupWheelColliders()
        {
            var colliders = _vehicle.GetComponentsInChildren<WheelCollider>(true);
            if (colliders.Length == 0) return;

            float avgZ = 0f;
            foreach (var wc in colliders)
            {
                avgZ += _vehicle.InverseTransformPoint(wc.transform.position).z;
            }
            avgZ /= colliders.Length;

            // Gather potential visual wheel transforms (mesh renderers not containing body/chassis)
            var candidates = new List<Transform>();
            foreach (var mr in _vehicle.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name.ToLowerInvariant();
                if (n.Contains("wheel") || n.Contains("tire") || n.Contains("tyre") || n.Contains("rim"))
                {
                    candidates.Add(mr.transform);
                }
            }

            foreach (var wc in colliders)
            {
                wc.enabled = true;
                var localPos = _vehicle.InverseTransformPoint(wc.transform.position);
                var slot = new WheelSlot
                {
                    Collider = wc,
                    IsFront = localPos.z > avgZ
                };

                // Tune wheel friction slightly for crisp, controllable arcade grip
                var fwd = wc.forwardFriction;
                fwd.stiffness = Mathf.Max(fwd.stiffness, 1.35f);
                wc.forwardFriction = fwd;
                var side = wc.sidewaysFriction;
                side.stiffness = Mathf.Max(side.stiffness, 1.45f);
                wc.sidewaysFriction = side;

                // Match closest visual wheel mesh if present
                Transform best = null;
                float bestDist = 0.65f;
                foreach (var c in candidates)
                {
                    float d = Vector3.Distance(c.position, wc.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = c;
                    }
                }
                if (best != null)
                {
                    slot.Visual = best;
                    candidates.Remove(best);
                }

                _wheels.Add(slot);
            }
        }

        public void TickUpdate(bool lookAllowed)
        {
            if (_vehicle == null || _cam == null) return;

            // Flip recovery
            if (SheruBhaiGameState.IsFlipPressed() && !_isHelicopter)
            {
                _vehicle.position += Vector3.up * 1.4f;
                _vehicle.rotation = Quaternion.Euler(0f, _vehicle.eulerAngles.y, 0f);
                if (_rb != null && !_rb.isKinematic)
                {
                    _rb.velocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel") + SheruBhaiGameState.GetTouchPinchZoom();
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _camDistance = Mathf.Clamp(_camDistance - scroll * 5f, 3.8f, 16f);
            }

            Vector2 touchLook = SheruBhaiGameState.GetTouchLookDelta();
            if (touchLook.sqrMagnitude > 0.0001f)
            {
                _camYawOffset += touchLook.x * 1.1f;
                _camPitch = Mathf.Clamp(_camPitch - touchLook.y * 0.9f, 4f, 55f);
            }
            else if (lookAllowed)
            {
                _camYawOffset += Input.GetAxis("Mouse X") * 2.4f;
                _camPitch = Mathf.Clamp(_camPitch - Input.GetAxis("Mouse Y") * 2.0f, 4f, 55f);
            }
            else if (SpeedKmh > 8f)
            {
                _camYawOffset = Mathf.Lerp(_camYawOffset, 0f, 3.5f * Time.deltaTime);
            }

            if (_isHelicopter)
            {
                TickHelicopter();
            }
            else if (!_useWheelPhysics)
            {
                TickArcadeBike();
            }
            else
            {
                SyncVisualWheels();
            }

            // Dynamic gear-shift SFX & engine audio
            float speedKmh = SpeedKmh;
            float normSpeed = Mathf.Clamp01(speedKmh / topSpeedKmh);
            int gear = Mathf.Clamp(1 + Mathf.FloorToInt(normSpeed * 5f), 1, 6);
            if (gear > _lastGear && speedKmh > 15f)
            {
                _audio?.PlayGearShift();
            }
            _lastGear = gear;

            float throttleInput = SheruBhaiGameState.GetVerticalInput();
            bool nitro = SheruBhaiGameState.IsNitroHeld(throttleInput) && !_isHelicopter;
            bool braking = SheruBhaiGameState.IsHandbrakeHeld() && !_isHelicopter;
            _audio?.UpdateVehicleAudio(true, normSpeed, throttleInput, braking, nitro);

            UpdateChaseCamera(nitro);
        }

        public void TickFixedUpdate()
        {
            if (_vehicle == null || !_useWheelPhysics || _rb == null || _rb.isKinematic) return;

            float throttle = SheruBhaiGameState.GetVerticalInput();
            float steer = SheruBhaiGameState.GetHorizontalInput();
            bool handbrake = SheruBhaiGameState.IsHandbrakeHeld();
            bool nitro = SheruBhaiGameState.IsNitroHeld(throttle);

            float speedKmh = _rb.velocity.magnitude * 3.6f;
            float forwardDot = Vector3.Dot(_rb.velocity, _vehicle.forward);
            float effectiveTopSpeed = nitro ? topSpeedKmh * 1.25f : topSpeedKmh;

            // Speed-sensitive steering angle so high speed feels planted
            float steerLimit = Mathf.Lerp(maxSteerAngle, maxSteerAngle * 0.35f, Mathf.Clamp01(speedKmh / 140f));
            float targetSteer = steer * steerLimit;

            bool reversingInput = (throttle < -0.05f && forwardDot > 2.5f) || (throttle > 0.05f && forwardDot < -2.5f);
            float motor = 0f;
            float brake = 0f;

            if (handbrake)
            {
                brake = maxBrakeTorque;
            }
            else if (reversingInput)
            {
                brake = maxBrakeTorque * 0.9f;
            }
            else if (speedKmh < effectiveTopSpeed)
            {
                motor = throttle * maxMotorTorque * (nitro ? nitroMultiplier : 1f);
            }

            foreach (var w in _wheels)
            {
                if (w.IsFront)
                {
                    w.Collider.steerAngle = Mathf.Lerp(w.Collider.steerAngle, targetSteer, 12f * Time.fixedDeltaTime);
                }

                w.Collider.motorTorque = motor;
                w.Collider.brakeTorque = handbrake ? (w.IsFront ? brake * 0.3f : brake * 1.3f) : brake;

                // Slight handbrake drift tail slip
                var side = w.Collider.sidewaysFriction;
                side.stiffness = (!w.IsFront && handbrake) ? 0.65f : 1.45f;
                w.Collider.sidewaysFriction = side;
            }

            // Nitro forward boost & aerodynamic downforce for grip
            if (nitro && speedKmh < effectiveTopSpeed)
            {
                _rb.AddForce(_vehicle.forward * (14000f), ForceMode.Force);
            }
            _rb.AddForce(-_vehicle.up * (downforce * _rb.velocity.magnitude), ForceMode.Force);

            // Gentle anti-roll stabilization
            Vector3 upError = Vector3.Cross(_vehicle.up, Vector3.up);
            _rb.AddTorque(upError * 6500f, ForceMode.Force);
        }

        private void SyncVisualWheels()
        {
            foreach (var w in _wheels)
            {
                if (w.Visual == null) continue;
                w.Collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
                w.Visual.position = pos;
                w.Visual.rotation = rot;
            }
        }

        private void TickArcadeBike()
        {
            float throttle = SheruBhaiGameState.GetVerticalInput();
            float steer = SheruBhaiGameState.GetHorizontalInput();
            bool braking = SheruBhaiGameState.IsHandbrakeHeld();
            bool nitro = SheruBhaiGameState.IsNitroHeld(throttle);

            float maxSpd = nitro ? 46f : 34f;
            float accel = nitro ? 28f : 18f;

            if (braking)
                _arcadeSpeed = Mathf.MoveTowards(_arcadeSpeed, 0f, 38f * Time.deltaTime);
            else if (Mathf.Abs(throttle) > 0.05f)
                _arcadeSpeed = Mathf.Clamp(_arcadeSpeed + throttle * accel * Time.deltaTime, -10f, maxSpd);
            else
                _arcadeSpeed = Mathf.MoveTowards(_arcadeSpeed, 0f, 6f * Time.deltaTime);

            if (Mathf.Abs(_arcadeSpeed) > 0.3f)
            {
                float dir = Mathf.Sign(_arcadeSpeed);
                _vehicle.Rotate(0f, steer * 95f * dir * Time.deltaTime, 0f, Space.World);
            }

            Vector3 nextPos = _vehicle.position + _vehicle.forward * (_arcadeSpeed * Time.deltaTime);
            if (Physics.Raycast(nextPos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f))
            {
                nextPos.y = Mathf.Lerp(_vehicle.position.y, hit.point.y + 0.05f, 15f * Time.deltaTime);
            }
            _vehicle.position = nextPos;
        }

        private void TickHelicopter()
        {
            foreach (var r in _rotors)
            {
                r.Rotate(0f, 1100f * Time.deltaTime, 0f, Space.Self);
            }

            float v = SheruBhaiGameState.GetVerticalInput();
            float yawInput = SheruBhaiGameState.GetHorizontalInput();
            float up = SheruBhaiGameState.GetHeliAltitudeInput();
            float speed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? 45f : 26f;

            _vehicle.Rotate(0f, yawInput * 75f * Time.deltaTime, 0f, Space.World);
            Vector3 move = _vehicle.forward * (v * speed) + Vector3.up * (up * 18f);
            _vehicle.position += move * Time.deltaTime;
            _arcadeSpeed = move.magnitude;
        }

        private void UpdateChaseCamera(bool nitro)
        {
            float baseYaw = _vehicle.eulerAngles.y + _camYawOffset;
            Quaternion camRot = Quaternion.Euler(_camPitch, baseYaw, 0f);
            Vector3 target = _vehicle.position + Vector3.up * (_isHelicopter ? 2.5f : 1.5f);
            Vector3 desiredPos = target + camRot * new Vector3(0f, 0f, -_camDistance);

            Vector3 toCam = desiredPos - target;
            float dist = toCam.magnitude;
            if (dist > 0.2f && Physics.SphereCast(target, 0.28f, toCam.normalized, out RaycastHit hit, dist))
            {
                if (!hit.transform.IsChildOf(_vehicle))
                {
                    desiredPos = target + toCam.normalized * Mathf.Max(2.0f, hit.distance - 0.2f);
                }
            }

            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desiredPos, 10f * Time.deltaTime);
            _cam.transform.LookAt(target + Vector3.up * 0.25f);
            float targetFov = nitro ? 76f : Mathf.Lerp(62f, 70f, Mathf.Clamp01(SpeedKmh / 160f));
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 6f * Time.deltaTime);
        }
    }
}
