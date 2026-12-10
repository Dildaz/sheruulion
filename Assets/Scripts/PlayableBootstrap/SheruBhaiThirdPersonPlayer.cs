using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// 3rd-person animated character controller wired to the game's rigged Gangster_Delta
    /// humanoid character and MIS_Custom_Shooter_1.0 AnimatorController, with spring-arm
    /// orbit camera, collision avoidance, footsteps, crouch/sprint/jump, and optional fly-cam.
    /// </summary>
    public sealed class SheruBhaiThirdPersonPlayer : MonoBehaviour
    {
        public float walkSpeed = 3.2f;
        public float runSpeed = 6.2f;
        public float sprintSpeed = 10.5f;
        public float crouchSpeed = 2.2f;
        public float jumpHeight = 1.6f;
        public float gravity = -22f;
        public float rotationSpeed = 12f;

        public float cameraDistance = 4.2f;
        public float minCameraDistance = 2.2f;
        public float maxCameraDistance = 9.0f;
        public float cameraHeight = 1.65f;
        public float mouseSensitivity = 2.6f;

        private CharacterController _cc;
        private Animator _animator;
        private Transform _visualRoot;
        private Camera _cam;
        private SheruBhaiAudioManager _audio;

        private float _yaw;
        private float _pitch = 14f;
        private Vector3 _velocity;
        private bool _isCrouching;
        private bool _flyMode;
        private float _stepTimer;
        private float _smoothMag;
        private Vector3 _flyPos;

        private static readonly int HashInputHorizontal = Animator.StringToHash("InputHorizontal");
        private static readonly int HashInputVertical = Animator.StringToHash("InputVertical");
        private static readonly int HashInputMagnitude = Animator.StringToHash("InputMagnitude");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashIsSprinting = Animator.StringToHash("IsSprinting");
        private static readonly int HashIsCrouching = Animator.StringToHash("IsCrouching");
        private static readonly int HashIsStrafing = Animator.StringToHash("IsStrafing");
        private static readonly int HashIsDead = Animator.StringToHash("isDead");
        private static readonly int HashGroundDistance = Animator.StringToHash("GroundDistance");
        private static readonly int HashVerticalVelocity = Animator.StringToHash("VerticalVelocity");

        public bool IsFlyMode => _flyMode;
        public float CurrentSpeedKmh => new Vector3(_cc != null ? _cc.velocity.x : 0f, 0f, _cc != null ? _cc.velocity.z : 0f).magnitude * 3.6f;

        public void Initialize(Camera cam, SheruBhaiAudioManager audio, GameObject existingCharacter)
        {
            _cam = cam;
            _audio = audio;

            _cc = gameObject.GetComponent<CharacterController>();
            if (_cc == null) _cc = gameObject.AddComponent<CharacterController>();
            _cc.height = 1.8f;
            _cc.radius = 0.36f;
            _cc.center = new Vector3(0f, 0.92f, 0f);
            _cc.stepOffset = 0.45f;
            _cc.slopeLimit = 50f;

            if (existingCharacter != null)
            {
                PrepareCharacterVisual(existingCharacter);
            }
            else
            {
                BuildFallbackAvatar();
            }

            _yaw = transform.eulerAngles.y;
            _pitch = 14f;
        }

        private void PrepareCharacterVisual(GameObject character)
        {
            character.SetActive(true);
            character.transform.SetParent(transform, false);
            character.transform.localPosition = Vector3.zero;
            character.transform.localRotation = Quaternion.identity;
            _visualRoot = character.transform;

            // Disable original ragdoll/physics rigidbodies & colliders on the character so CharacterController owns movement cleanly
            foreach (var rb in character.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }
            foreach (var col in character.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            // Disable any embedded child cameras/listeners on the character prefab
            foreach (var c in character.GetComponentsInChildren<Camera>(true))
            {
                if (c.targetTexture == null) c.enabled = false;
            }
            foreach (var al in character.GetComponentsInChildren<AudioListener>(true))
            {
                al.enabled = false;
            }

            _animator = character.GetComponentInChildren<Animator>(true);
            if (_animator != null)
            {
                _animator.enabled = true;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                TrySetBool(HashIsDead, false);
                TrySetBool(HashIsStrafing, false);
                TrySetBool(HashIsGrounded, true);
            }
        }

        private void BuildFallbackAvatar()
        {
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "FallbackCharacter";
            Destroy(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(transform, false);
            capsule.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            _visualRoot = capsule.transform;
        }

        public void SetVisibleAndActive(bool active)
        {
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(active);
            if (_cc != null) _cc.enabled = active;
            enabled = active;
            if (!active)
            {
                _velocity = Vector3.zero;
                _flyMode = false;
            }
        }

        public void TeleportTo(Vector3 worldPos)
        {
            if (_cc != null) _cc.enabled = false;
            if (Physics.Raycast(worldPos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 30f))
            {
                transform.position = hit.point + Vector3.up * 0.1f;
            }
            else
            {
                transform.position = worldPos;
            }
            _velocity = Vector3.zero;
            if (_cc != null && enabled) _cc.enabled = true;
        }

        public void ToggleFlyMode()
        {
            _flyMode = !_flyMode;
            _velocity = Vector3.zero;
            if (_flyMode && _cam != null)
            {
                _flyPos = _cam.transform.position;
            }
        }

        public void Tick(bool lookAllowed)
        {
            if (_cam == null) return;

            if (SheruBhaiGameState.IsCrouchPressed() && !_flyMode)
            {
                _isCrouching = !_isCrouching;
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel") + SheruBhaiGameState.GetTouchPinchZoom();
            if (Mathf.Abs(scroll) > 0.001f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 4f, minCameraDistance, maxCameraDistance);
            }

            Vector2 touchLook = SheruBhaiGameState.GetTouchLookDelta();
            if (touchLook.sqrMagnitude > 0.0001f)
            {
                _yaw += touchLook.x * 1.1f;
                _pitch = Mathf.Clamp(_pitch - touchLook.y * 0.9f, -35f, 75f);
            }
            else if (lookAllowed)
            {
                _yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -35f, 75f);
            }

            if (_flyMode)
            {
                TickFlyMode();
            }
            else
            {
                TickGroundMode();
            }
        }

        private void TickFlyMode()
        {
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            float h = SheruBhaiGameState.GetHorizontalInput();
            float v = SheruBhaiGameState.GetVerticalInput();
            float up = (Input.GetKey(KeyCode.Space) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftControl) ? 1f : 0f);
            float speed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 85f : 30f;

            Vector3 move = rot * new Vector3(h, 0f, v) + Vector3.up * up;
            if (move.sqrMagnitude > 1f) move.Normalize();
            _flyPos += move * (speed * Time.deltaTime);

            _cam.transform.position = _flyPos;
            _cam.transform.rotation = rot;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 68f, 6f * Time.deltaTime);
            UpdateAnimator(0f, true, false, false, 0f, 0f);
        }

        private void TickGroundMode()
        {
            float h = SheruBhaiGameState.GetHorizontalInput();
            float v = SheruBhaiGameState.GetVerticalInput();
            Vector3 rawInput = new Vector3(h, 0f, v);
            float inputMag = Mathf.Clamp01(rawInput.magnitude);

            bool sprinting = SheruBhaiGameState.IsSprintHeld() && inputMag > 0.1f && !_isCrouching;
            bool walkingSlow = Input.GetKey(KeyCode.LeftAlt);

            // Gentle camera follow when steering left/right with arrows so laptop-only play feels natural
            if (Mathf.Abs(h) > 0.1f && !Input.GetMouseButton(0) && !Input.GetMouseButton(1) && SheruBhaiGameState.GetTouchLookDelta().sqrMagnitude < 0.0001f)
            {
                _yaw += h * 65f * Time.deltaTime;
            }

            Vector3 camForward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            Vector3 camRight = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
            Vector3 moveDir = (camForward * v + camRight * h);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            float targetSpeed = 0f;
            float animTargetMag = 0f;
            if (inputMag > 0.05f)
            {
                if (_isCrouching) { targetSpeed = crouchSpeed; animTargetMag = 0.5f; }
                else if (sprinting) { targetSpeed = sprintSpeed; animTargetMag = 1.5f; }
                else if (walkingSlow) { targetSpeed = walkSpeed; animTargetMag = 0.5f; }
                else { targetSpeed = runSpeed; animTargetMag = 1.0f; }

                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }

            bool grounded = _cc.isGrounded;
            float groundDist = 0f;
            if (!grounded && Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit gh, 10f))
            {
                groundDist = Mathf.Max(0f, gh.distance - 0.2f);
            }

            if (grounded)
            {
                if (_velocity.y < 0f) _velocity.y = -2.5f;
                if (SheruBhaiGameState.IsJumpPressed())
                {
                    _isCrouching = false;
                    _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }

            _velocity.y += gravity * Time.deltaTime;
            Vector3 motion = moveDir * targetSpeed + Vector3.up * _velocity.y;
            _cc.Move(motion * Time.deltaTime);

            // Footstep audio
            if (grounded && inputMag > 0.15f)
            {
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _audio?.PlayFootstep(sprinting);
                    _stepTimer = sprinting ? 0.28f : (_isCrouching ? 0.52f : 0.38f);
                }
            }
            else
            {
                _stepTimer = 0.08f;
            }

            _smoothMag = Mathf.Lerp(_smoothMag, animTargetMag, 10f * Time.deltaTime);
            UpdateAnimator(_smoothMag, grounded, sprinting, _isCrouching, groundDist, _velocity.y);
            UpdateThirdPersonCamera();
        }

        private void UpdateThirdPersonCamera()
        {
            Vector3 pivot = transform.position + Vector3.up * cameraHeight;
            Quaternion camRot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredOffset = camRot * new Vector3(0.35f, 0f, -cameraDistance);
            Vector3 desiredPos = pivot + desiredOffset;

            // Prevent camera clipping through buildings/ground
            Vector3 toCam = desiredPos - pivot;
            float dist = toCam.magnitude;
            if (dist > 0.1f && Physics.SphereCast(pivot, 0.22f, toCam.normalized, out RaycastHit hit, dist))
            {
                if (!hit.transform.IsChildOf(transform))
                {
                    desiredPos = pivot + toCam.normalized * Mathf.Max(0.8f, hit.distance - 0.15f);
                }
            }

            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desiredPos, 14f * Time.deltaTime);
            _cam.transform.LookAt(pivot + camRot * Vector3.forward * 6f);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 62f, 8f * Time.deltaTime);
        }

        private void UpdateAnimator(float mag, bool grounded, bool sprinting, bool crouching, float groundDist, float vertVel)
        {
            if (_animator == null || !_animator.isActiveAndEnabled) return;
            TrySetFloat(HashInputMagnitude, mag);
            TrySetFloat(HashInputVertical, mag);
            TrySetFloat(HashInputHorizontal, 0f);
            TrySetFloat(HashGroundDistance, groundDist);
            TrySetFloat(HashVerticalVelocity, vertVel);
            TrySetBool(HashIsGrounded, grounded);
            TrySetBool(HashIsSprinting, sprinting);
            TrySetBool(HashIsCrouching, crouching);
        }

        private void TrySetFloat(int hash, float val)
        {
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Float)
                {
                    _animator.SetFloat(hash, val);
                    return;
                }
            }
        }

        private void TrySetBool(int hash, bool val)
        {
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Bool)
                {
                    _animator.SetBool(hash, val);
                    return;
                }
            }
        }
    }
}
