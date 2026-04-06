 using UnityEngine;
using UnityEngine.InputSystem;

/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]

    [RequireComponent(typeof(PlayerInput))]

    public class ThirdPersonController : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Move speed of the character in m/s")]
        public float MoveSpeed = 2.0f;

        [Tooltip("Sprint speed of the character in m/s")]
        public float SprintSpeed = 5.335f;

        [Tooltip("How fast the character turns to face movement direction")]
        [Range(0.0f, 0.3f)]
        public float RotationSmoothTime = 0.12f;

        [Tooltip("Acceleration and deceleration")]
        public float SpeedChangeRate = 10.0f;

        [Header("Dash")]
        [Tooltip("Speed during dash")]
        public float DashSpeed = 30.0f;

        [Tooltip("Duration of the dash in seconds")]
        public float DashDuration = 0.2f;

        public AudioClip LandingAudioClip;
        public AudioClip[] FootstepAudioClips;
        [Range(0, 1)] public float FootstepAudioVolume = 0.5f;

        [Space(10)]
        [Tooltip("The force the player can jump")]
        public float JumpForce = 30f;

        [Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
        public float Gravity = -15.0f;

        [Space(10)]
        [Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
        public float JumpTimeout = 1f;

        [Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        [Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
        public bool Grounded = true;

        [Tooltip("The distance of the grounded check.")]
        public float GroundedRadius = 0.3f;

        [Tooltip("What layers the character uses as ground")]
        public LayerMask GroundLayers;

        [Header("Cinemachine")]
        [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
        public GameObject CinemachineCameraTarget;

        [Tooltip("How far in degrees can you move the camera up")]
        public float TopClamp = 70.0f;

        [Tooltip("How far in degrees can you move the camera down")]
        public float BottomClamp = -30.0f;

        [Tooltip("Additional degress to override the camera. Useful for fine tuning camera position when locked")]
        public float CameraAngleOverride = 0.0f;

        [Tooltip("For locking the camera position on all axis")]
        public bool LockCameraPosition = false;

        public Vector2  MouseLookSensitivity = new Vector2(7.5f, 5.0f);
        public Vector2  ControllerLookSensitivity = new Vector2(1.5f, 1.0f);

        [Header("Acceleration")]
        public AnimationCurve accelerationCurve;
        public AnimationCurve dashCurve;
        public AnimationCurve jumpCurve;
        public AnimationCurve airJumpCurve;

        // cinemachine
        private float _cinemachineTargetYaw;
        private float _cinemachineTargetPitch;

        // Camera starting position and rotation
        private Vector3 _cameraStartingPosition;
        private Quaternion _cameraStartingRotation;

        // Variable to indicate if we are resetting the camera 
        public bool IsRespawning { get; set; } = false;

        // player
        private float _speed;
        private float _animationBlend;
        private float _targetRotation = 0.0f;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _terminalVelocity = 100.0f;
        private Vector3 _currentMoveDirection;
        private float airJumps = 0f;
        
        private float _previousTargetRotation = 0f;

        // movement
        private bool _forceStop = false;
        private float _accelerationProgress = 0f;
        private float accelerationTime = 0.2f;

        // dashing
        private bool _isDashing = false;
        private float dashTime = 1.5f;
        private float dashProgress = 0f;
        private float dashSpeed = 30f;

        // jumping
        private bool isJumping = false;
        private float jumpTime = 0.4f;
        private float airJumpTime = 0.5f;
        private float jumpProgress = 0f;

        // animation IDs
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;

        private PlayerInput _playerInput;
        
        private Animator _animator;
        private CharacterController _controller;
        private StarterAssetsInputs _input;
        private GameObject _mainCamera;

        private const float _threshold = 0.01f;

        private bool _hasAnimator;

        private bool IsCurrentDeviceMouse
        {
            get
            {
                return _playerInput.currentControlScheme == "KeyboardMouse";
            }
        }

        private void Awake()
        {
            // get a reference to our main camera
            if (_mainCamera == null) _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
        }

        private void Start()
        {
            _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;

            _hasAnimator = TryGetComponent(out _animator);
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
            _playerInput = GetComponent<PlayerInput>();
            
            AssignAnimationIDs();

            // Save the starting camera position and rotation
            _cameraStartingPosition = CinemachineCameraTarget.transform.position;
            _cameraStartingRotation = CinemachineCameraTarget.transform.rotation;

            // initialize acceleration variables
            _previousTargetRotation = transform.eulerAngles.y;

            // set default acceleration curve if not set
            if (accelerationCurve == null || accelerationCurve.length == 0)
            {
                accelerationCurve = new AnimationCurve();
                accelerationCurve.AddKey(0f, 0f);
                accelerationCurve.AddKey(0.4f, 0.05f); // slow start
                accelerationCurve.AddKey(0.7f, 0.8f);  // fast acceleration
                accelerationCurve.AddKey(1f, 1f);     // slow to max
            }
        }

        private void Update()
        {
            _hasAnimator = TryGetComponent(out _animator);

            JumpAndGravity();
            GroundedCheck();
            Move();
        }

        private void LateUpdate()
        {
            CameraRotation();
        }

        private void AssignAnimationIDs()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        }

        private void GroundedCheck()
        {
            Vector3 origin = transform.position + Vector3.up * 0.1f;

            float checkDistance = GroundedRadius;

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, checkDistance, GroundLayers, QueryTriggerInteraction.Ignore))
            {
                // Check slope angle to avoid walls
                float angle = Vector3.Angle(hit.normal, Vector3.up);

                Grounded = angle < 50f;
                airJumps = 0f;
            }
            else
            {
                Grounded = false;
            }

            if (_hasAnimator)
            {
                _animator.SetBool(_animIDGrounded, Grounded);
            }
        }

        private void CameraRotation()
        {
            // if respawning, reset to starting position and rotation
            if (IsRespawning)
            {
                _cinemachineTargetYaw = 0f; // Reset yaw to zero (or configure as needed)
                _cinemachineTargetPitch = 0f;

                // Reset Cinemachine Camera Target to its starting state
                CinemachineCameraTarget.transform.position = _cameraStartingPosition;
                CinemachineCameraTarget.transform.rotation = _cameraStartingRotation;

                IsRespawning = false; // Reset the respawning flag
                return;
            }

            // if there is an input and camera position is not fixed
            if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
            {
                Vector2 lookInput = _input.look;

                if (IsCurrentDeviceMouse)
                {
                    _cinemachineTargetYaw   += lookInput.x * MouseLookSensitivity.x;
                    _cinemachineTargetPitch += lookInput.y * MouseLookSensitivity.y;
                }
                else
                {
                    float deadzone = 0.1f;

                    if (lookInput.magnitude < deadzone) lookInput = Vector2.zero;

                    lookInput = new Vector2(
                        Mathf.Sign(lookInput.x) * Mathf.Pow(Mathf.Abs(lookInput.x), 1.05f),
                        Mathf.Sign(lookInput.y) * Mathf.Pow(Mathf.Abs(lookInput.y), 1.05f)
                    );

                    _cinemachineTargetYaw   += lookInput.x * ControllerLookSensitivity.x * Time.deltaTime;
                    _cinemachineTargetPitch += lookInput.y * ControllerLookSensitivity.y * Time.deltaTime;
                }
            }

            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

            CinemachineCameraTarget.transform.rotation = Quaternion.Euler(
                _cinemachineTargetPitch + CameraAngleOverride,
                _cinemachineTargetYaw,
                0.0f
            );
        }

        private void Move()
        {
            // set target speed based on move speed, sprint speed and if sprint is pressed
            float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;
            float inputMagnitude = 1f;

            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

            if (_input.dashPressed && !_isDashing && _speed > 0.1f) _isDashing = true;

            if (_input.move != Vector2.zero) _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + _mainCamera.transform.eulerAngles.y;

            if (_isDashing)
            {
                dashProgress += Time.deltaTime;
                float dashPos = Mathf.Clamp01(dashProgress / dashTime);
                float dashValue = dashCurve.Evaluate(dashPos);
                _speed = (dashValue * dashSpeed) + (targetSpeed / 2);

                if (dashValue >= 0.98)
                {
                    _isDashing = false;
                    dashProgress = 0f;
                }
            }
            else
            {
                float angleChange = Mathf.DeltaAngle(_targetRotation, _previousTargetRotation);
                if (Mathf.Abs(angleChange) > 100f && _speed > 0.1f)
                {
                    _forceStop = true;
                    _accelerationProgress = 0f;
                }
                else
                {
                    _forceStop = false;
                }

                if (_forceStop)
                {
                    accelerationTime = _input.sprint && _forceStop ? 0.8f : 0.3f;
                    
                    _speed = Mathf.Lerp(_speed, 0f, Time.deltaTime * SpeedChangeRate * 3f);
                    if (_speed < 0.1f)
                    {
                        _speed = 0f;
                        _forceStop = false;
                    }
                }
                else if (_input.move == Vector2.zero)
                {
                    _speed = Mathf.Lerp(_speed, 0f, Time.deltaTime * SpeedChangeRate);
                    _accelerationProgress = 0f;
                }
                else
                {
                    // accelerate using curve
                    _accelerationProgress += Time.deltaTime;
                    float t = Mathf.Clamp01(_accelerationProgress / accelerationTime);
                    float curveValue = accelerationCurve.Evaluate(t);
                    inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;
                    _speed = curveValue * targetSpeed * inputMagnitude;
                }
            }

            _previousTargetRotation = _targetRotation;

            _speed = Mathf.Round(_speed * 1000f) / 1000f;

            _animationBlend = Mathf.Lerp(_animationBlend, _speed, Time.deltaTime * SpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            if (_input.move != Vector2.zero && !_isDashing)
            {
                float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity, RotationSmoothTime);

                // rotate to face input direction relative to camera position
                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
            }

            Vector3 targetDirection = Quaternion.Euler(0.0f, _targetRotation, 0.0f) * Vector3.forward;

            if (Grounded)
            {
                _currentMoveDirection = targetDirection;
            }
            else
            {
                // Blend instead of snapping (air control)
                float airControl = 2f; // lower = less control
                _currentMoveDirection = Vector3.Lerp(_currentMoveDirection, targetDirection, Time.deltaTime * airControl);
            }

            // move the player
            _controller.Move(_currentMoveDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

            // update animator if using character
            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, inputMagnitude);
            }
        }

        private void JumpAndGravity()
        {
            if (Grounded)
            {
                // update animator if using character
                if (_hasAnimator)
                {
                    _animator.SetBool(_animIDJump, false);
                    _animator.SetBool(_animIDFreeFall, false);
                }

                // stop our velocity dropping infinitely when grounded
                if (_verticalVelocity < 0.0f) _verticalVelocity = -2f;
            }
            else
            {
                // update animator if using character
                if (_hasAnimator) _animator.SetBool(_animIDFreeFall, true);
            }

            if ((Grounded || airJumps < 2) && _input.jumpPressed && !isJumping) 
            {
                isJumping = true;
                if (!Grounded) airJumps += 1;
            }

            if (isJumping)
            {
                AnimationCurve thisJumpCurve = airJumps > 0 ? airJumpCurve : jumpCurve;
                float thisJumpTime = airJumps > 0 ? airJumpTime : jumpTime;

                jumpProgress += Time.deltaTime;
                float jumpPos = Mathf.Clamp01(jumpProgress / thisJumpTime);
                float jumpValue = thisJumpCurve.Evaluate(jumpPos);
                _verticalVelocity = (jumpValue * JumpForce);

                if (jumpProgress / jumpTime >= 0.99)
                {
                    isJumping = false;
                    jumpProgress = 0f;
                }
                
                if (_hasAnimator) _animator.SetBool(_animIDJump, true);
            }

            if (!isJumping) _verticalVelocity += Gravity * Time.deltaTime;
            if (_isDashing) _verticalVelocity = 0f;

            if (_verticalVelocity > _terminalVelocity) _verticalVelocity = _terminalVelocity;
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }

        private void OnDrawGizmosSelected()
        {
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            if (Grounded) Gizmos.color = transparentGreen;
            else Gizmos.color = transparentRed;
        }

        private void OnFootstep(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                if (FootstepAudioClips.Length > 0)
                {
                    var index = Random.Range(0, FootstepAudioClips.Length);
                    AudioSource.PlayClipAtPoint(FootstepAudioClips[index], transform.TransformPoint(_controller.center), FootstepAudioVolume);
                }
            }
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                AudioSource.PlayClipAtPoint(LandingAudioClip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
            }
        }
        public void ResetCameraRotation(float targetYaw)
        {
            // Reset the yaw and pitch to default values (targetYaw for Y rotation, and 0 for pitch)
            _cinemachineTargetYaw = targetYaw;
            _cinemachineTargetPitch = 0f;

            // Reset the camera target's rotation explicitly
            CinemachineCameraTarget.transform.rotation = Quaternion.Euler(_cinemachineTargetPitch, _cinemachineTargetYaw, 0f);

            Debug.Log($"Camera Yaw reset to {targetYaw} degrees.");
        }
    }
}