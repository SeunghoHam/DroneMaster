using UnityEngine;

namespace DroneMaster.Flight
{
    /// <summary>Accepts commands from a single pilot. Unattended drones hold position once stopped.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class DroneMotor : MonoBehaviour
    {
        private const float DeadZone = 0.001f;
        private const float MaxHeadingLead = 170f;

        [Header("Heading and turn inertia")]
        [SerializeField, Min(0.001f)] private float degreesPerPixel = 0.052f;
        [SerializeField, Range(7f, 20f)] private float yawResponse = 14.93f;
        [SerializeField, Min(0.01f)] private float lowSpeedHalfLife = 0.05f;
        [SerializeField, Min(0.01f)] private float cruiseHalfLife = 0.22f;

        [Header("Tilt and leveling")]
        [SerializeField, Range(5f, 45f)] private float maximumTilt = 24f;
        [SerializeField, Range(2f, 12f)] private float attitudeResponse = 7f;
        [SerializeField, Range(2f, 12f)] private float returnResponse = 7f;
        [SerializeField, Range(0.2f, 1f)] private float returnDamping = 0.475f;

        [Header("Horizontal flight")]
        [SerializeField, Min(1f)] private float cruiseSpeed = 31f;
        [SerializeField, Min(0.1f)] private float launchAcceleration = 26f;
        [SerializeField, Range(0f, 1f)] private float initialThrust = 0.35f;
        [SerializeField, Min(0.02f)] private float approachTime = 0.22f;
        [SerializeField, Min(0.1f)] private float lateralGrip = 1.7f;
        [SerializeField, Min(0.1f)] private float coastDeceleration = 20.4f;
        [SerializeField, Min(0.1f)] private float reverseDeceleration = 34f;

        [Header("Brakes")]
        [SerializeField, Min(0.1f)] private float brakeDeceleration = 60f;
        [SerializeField, Range(0f, 20f)] private float brakeTilt = 11f;
        [SerializeField, Range(5f, 16f)] private float brakeResponse = 13f;
        [SerializeField, Min(0.1f)] private float brakeFadeSpeed = 10f;

        [Header("Vertical flight")]
        [SerializeField, Min(0.1f)] private float climbSpeed = 6f;
        [SerializeField, Min(0.1f)] private float descentSpeed = 4.5f;
        [SerializeField, Min(0.1f)] private float verticalAcceleration = 10f;

        [Header("Position hold")]
        [SerializeField, Min(0.1f)] private float returnSpeed = 4f;
        [SerializeField, Min(0.1f)] private float returnAcceleration = 12f;

        private Rigidbody body;
        private Pose spawn;
        private Vector3 holdPosition;
        private Vector2 stick;
        private float lift;
        private bool braking;
        private float targetHeading;
        private bool wasSteering;
        private float previousHeading;
        private float bankLag;
        private Vector3 returnAxis;

        public bool IsControlled { get; private set; }
        public bool IsHoldingPosition { get; private set; }
        public float Speed => body.linearVelocity.magnitude;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 2.2f;
            body.linearDamping = body.angularDamping = 0f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            spawn = new Pose(body.position, body.rotation);
            SetControl(false);
        }

        public void BeginControl()
        {
            SetControl(true);
            body.WakeUp();
        }

        public void EndControl()
        {
            if (IsControlled) SetControl(false);
        }

        internal void ReleaseForSwitch()
        {
            // Preserve the heading and leveling response exactly as when the pilot lets go.
            SetInput(Vector2.zero, 0f, 0f, false);
            IsControlled = false;
        }

        public void ResetToSpawn()
        {
            body.position = spawn.position;
            body.rotation = spawn.rotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            SetControl(IsControlled);
            body.WakeUp();
        }

        private void SetControl(bool controlled)
        {
            IsControlled = controlled;
            IsHoldingPosition = !controlled && body.linearVelocity.sqrMagnitude < 0.0001f;
            holdPosition = body.position;
            targetHeading = body.rotation.eulerAngles.y;
            stick = Vector2.zero;
            lift = 0f;
            braking = !controlled;
            returnAxis = Vector3.zero;
            wasSteering = false;
            bankLag = 0f;
        }

        /// <summary>Call once per input frame. Mouse delta is displacement in pixels.</summary>
        public void SetInput(Vector2 move, float vertical, float mouseDeltaX, bool brake)
        {
            if (!IsControlled) return;
            stick = Vector2.ClampMagnitude(move, 1f);
            lift = Mathf.Clamp(vertical, -1f, 1f);
            braking = brake;
            float heading = body.rotation.eulerAngles.y;
            float lead = Mathf.DeltaAngle(heading, targetHeading) + mouseDeltaX * degreesPerPixel;
            targetHeading = Mathf.Repeat(heading + Mathf.Clamp(lead, -MaxHeadingLead, MaxHeadingLead), 360f);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 velocity = body.linearVelocity;
            // Let coasting or braking finish before storing the destination. Never recapture
            // that destination after an impact, even if the drone stops somewhere else.
            if (!IsControlled && !IsHoldingPosition && velocity.sqrMagnitude < 0.0001f)
            {
                holdPosition = body.position;
                IsHoldingPosition = true;
            }

            Vector3 offset = IsHoldingPosition ? holdPosition - body.position : Vector3.zero;
            Quaternion rotation = body.rotation;
            Vector3 up = rotation * Vector3.up;
            float heading = rotation.eulerAngles.y;
            float headingError = Mathf.DeltaAngle(heading, targetHeading);
            // Stop submitting forces once parked. A collision or new pilot can wake the body.
            if (IsHoldingPosition && offset.sqrMagnitude < 0.0001f &&
                velocity.sqrMagnitude < 0.000025f && body.angularVelocity.sqrMagnitude < 0.000025f
                && up.y > 0.999999f && Mathf.Abs(headingError) < 0.05f)
            {
                if (body.IsSleeping()) return;
                // An impulse queued since the last step has not changed velocity yet.
                // Putting the body to sleep here would discard that impact.
                if (body.GetAccumulatedForce(dt).sqrMagnitude == 0f &&
                    body.GetAccumulatedTorque(dt).sqrMagnitude == 0f)
                {
                    body.Sleep();
                    return;
                }
            }

            Vector3 horizontal = new(velocity.x, 0f, velocity.z);
            float strength = stick.magnitude;
            Vector3 bank = UpdateBank(heading, horizontal.magnitude, strength, dt);
            Stabilize(up, rotation * Vector3.forward, headingError, bank, horizontal, dt);

            Vector3 acceleration;
            if (IsHoldingPosition)
            {
                // Damped return in world space, with limits on both speed and thrust.
                Vector3 desired = Vector3.ClampMagnitude(2f * offset, returnSpeed);
                acceleration = Vector3.ClampMagnitude(8f * (desired - velocity), returnAcceleration);
            }
            else
            {
                acceleration = HorizontalAcceleration(horizontal, up, bank, strength, dt);
                acceleration.y = VerticalAcceleration(velocity.y, dt);
            }
            if (body.useGravity) acceleration -= Physics.gravity;
            body.AddForce(acceleration, ForceMode.Acceleration);
        }

        private float VerticalAcceleration(float speed, float dt)
        {
            // Neutral lift still stops vertical travel in one physics step, even while banking.
            if (lift == 0f) return -speed / dt;

            float target = lift * (lift > 0f ? climbSpeed : descentSpeed);
            float remaining = target - speed;

            // Brake to zero before building thrust in the opposite direction.
            if (speed * Mathf.Sign(lift) < -DeadZone)
                return Mathf.Clamp(-speed / dt, -verticalAcceleration, verticalAcceleration);
            if (remaining * lift <= 0f || Mathf.Abs(remaining) < .01f)
                return Mathf.Clamp(remaining / dt, -verticalAcceleration, verticalAcceleration);

            // Use speed instead of a timer so thrust cannot build up against a ceiling.
            float launch = Mathf.InverseLerp(0f, target * .3f, speed);
            float thrust = Mathf.SmoothStep(Mathf.Max(initialThrust, .01f), 1f, launch);
            float limit = verticalAcceleration * Mathf.Abs(lift) * thrust;
            return Mathf.Clamp(remaining / Mathf.Max(approachTime, dt), -limit, limit);
        }

        private Vector3 UpdateBank(float heading, float speed, float strength, float dt)
        {
            if (braking || strength < DeadZone)
            {
                wasSteering = false;
                return Vector3.zero;
            }

            // Only the thrust direction trails the nose. Momentum stays in world space.
            if (wasSteering)
            {
                float halfLife = Mathf.Lerp(lowSpeedHalfLife, cruiseHalfLife, speed / cruiseSpeed);
                float turn = Mathf.DeltaAngle(previousHeading, heading);
                bankLag = Mathf.Clamp((bankLag + turn) * Mathf.Pow(0.5f, dt / halfLife),
                    -MaxHeadingLead, MaxHeadingLead);
            }
            else bankLag = 0f;

            wasSteering = true;
            previousHeading = heading;
            return Quaternion.AngleAxis(heading - bankLag, Vector3.up) * new Vector3(stick.x, 0f, stick.y);
        }

        private Vector3 HorizontalAcceleration(Vector3 velocity, Vector3 up, Vector3 bank, float strength, float dt)
        {
            if (braking) return -Vector3.ClampMagnitude(velocity / dt, brakeDeceleration);
            Vector3 coast = -Vector3.ClampMagnitude(velocity / dt, coastDeceleration);
            if (strength < DeadZone) return coast;

            Vector3 direction = bank / strength;
            float along = Vector3.Dot(velocity, direction);
            Vector3 sideways = velocity - direction * along;
            float target = cruiseSpeed * strength;
            float limit;
            if (along < -0.01f)
                limit = Mathf.Lerp(coastDeceleration, reverseDeceleration, strength);
            else if (along > target)
                limit = coastDeceleration;
            else
            {
                float alignment = Vector3.Dot(up, direction) / Mathf.Sin(maximumTilt * strength * Mathf.Deg2Rad);
                limit = launchAcceleration * strength * Mathf.Lerp(initialThrust, 1f, alignment);
            }

            float drive = Mathf.Clamp((target - along) / Mathf.Max(approachTime, dt), -limit, limit);
            float grip = (1f - Mathf.Exp(-lateralGrip * dt)) / dt;
            float authority = target / Mathf.Max(DeadZone, velocity.magnitude * 0.25f);
            return Vector3.Lerp(coast, direction * drive - sideways * grip, authority);
        }

        private void Stabilize(Vector3 up, Vector3 forward, float headingError, Vector3 bank, Vector3 velocity, float dt)
        {
            Vector3 lean = braking ? -Vector3.ClampMagnitude(velocity / brakeFadeSpeed, 1f) : bank;
            float limit = braking ? Mathf.Min(brakeTilt, maximumTilt) : maximumTilt;
            Vector3 goalUp = Vector3.up;
            if (lean.sqrMagnitude >= DeadZone * DeadZone)
                goalUp = Quaternion.AngleAxis(limit * lean.magnitude, Vector3.Cross(Vector3.up, lean)) * Vector3.up;

            Quaternion.FromToRotation(up, goalUp).ToAngleAxis(out float degrees, out Vector3 axis);
            if (degrees > 180f) degrees -= 360f;
            Vector3 rate = body.angularVelocity;
            float response = braking ? brakeResponse : wasSteering ? attitudeResponse : returnResponse;
            Vector3 torque = axis * (degrees * Mathf.Deg2Rad * response * response)
                - DampedRate(up, rate) * (2f * response);

            // Correct yaw only about the tilted up axis so heading changes preserve world tilt.
            Vector3 yawAxis = Vector3.ProjectOnPlane(Vector3.up, forward);
            yawAxis /= Mathf.Max(0.01f, yawAxis.sqrMagnitude);
            float yawAcceleration = headingError * Mathf.Deg2Rad * yawResponse * yawResponse
                - Vector3.Dot(rate, yawAxis) * (2f * yawResponse);
            torque += Vector3.Cross(rate, up) * (Vector3.Dot(rate, up) * (1f - response * dt));
            float gain = Vector3.Dot(up, yawAxis);
            if (Mathf.Abs(gain) > 0.1f)
                torque += up * ((yawAcceleration - Vector3.Dot(torque, yawAxis)) / gain);
            body.AddTorque(torque, ForceMode.Acceleration);
        }

        private Vector3 DampedRate(Vector3 up, Vector3 rate)
        {
            Vector3 levelAxis = Vector3.Cross(up, Vector3.up);
            // Allow one small overshoot when releasing the stick, then restore full damping.
            if (braking) returnAxis = Vector3.zero;
            else if (wasSteering) returnAxis = levelAxis;
            else if (Vector3.Dot(returnAxis, levelAxis) <= 0f) returnAxis = Vector3.zero;
            else if (Vector3.Dot(rate, levelAxis) > 0f)
                rate -= Vector3.Project(rate, levelAxis) * (1f - returnDamping);
            return rate;
        }
    }
}
