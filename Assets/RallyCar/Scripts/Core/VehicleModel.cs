using UnityEngine;

namespace RallyCar
{
    public class WheelState
    {
        // Set by the caller each step.
        public bool Grounded;
        public float Load;       // N
        public float VLong;      // m/s, in the wheel's own (steered) frame
        public float VLat;       // m/s, positive to the right
        public float Grip = 1f;  // surface multiplier

        // Produced by the model.
        public float Omega;      // rad/s
        public float ForceLong;  // N
        public float ForceLat;   // N
        public float Slip;       // combined slip, about 1 at the grip peak
        public float SlideSpeed; // m/s between tyre and snow
    }

    /// <summary>
    /// Four-wheel-drive snow handling: combined-slip tyres, drivetrain, brakes and hydraulic handbrake.
    /// It has no scene dependencies. Wheel order: front-left, front-right, rear-left, rear-right.
    /// </summary>
    public class VehicleModel
    {
        public const float WheelRadius = 0.33f;

        const float WheelInertia = 1.3f;
        const float BaseGrip = 0.82f;       // studded tyres on packed snow
        const float PeakSlip = 0.16f;       // slip at which grip peaks
        const float SlipFloorSpeed = 3f;    // keeps slip finite near standstill
        const float BrakeForceLimit = 1.02f;
        const float HandbrakeTorque = 2600f;
        const float RearGripUnderHandbrake = 0.72f;
        const float MaxSteerLow = 36f;
        const float MaxSteerHigh = 15f;
        const float MaxSteerAssist = 30f;

        public readonly WheelState[] Wheels = { new WheelState(), new WheelState(), new WheelState(), new WheelState() };
        public readonly Drivetrain Drivetrain = new Drivetrain();

        /// <summary>Front wheel angle in degrees, positive to the right.</summary>
        public float SteerAngle { get; private set; }
        /// <summary>Angle between where the car points and where it travels, in degrees.</summary>
        public float DriftAngle { get; private set; }
        /// <summary>0 = none, 1 = the car counter-steers strongly by itself.</summary>
        public float SteerAssist = 0.6f;

        public void Reset()
        {
            Drivetrain.Reset();
            SteerAngle = 0f;
            DriftAngle = 0f;
            foreach (WheelState w in Wheels)
            {
                w.Omega = w.ForceLat = w.ForceLong = w.Slip = w.SlideSpeed = 0f;
            }
        }

        /// <summary>Call before measuring wheel velocities, because those depend on the steered direction.</summary>
        public void UpdateSteering(float dt, float steerInput, float bodyVLong, float bodyVLat)
        {
            float speed = Mathf.Sqrt(bodyVLong * bodyVLong + bodyVLat * bodyVLat);
            DriftAngle = speed > 2.5f && bodyVLong > 0f ? Mathf.Atan2(bodyVLat, bodyVLong) * Mathf.Rad2Deg : 0f;

            float limit = Mathf.Lerp(MaxSteerLow, MaxSteerHigh, Mathf.Clamp01(speed / 38f));
            float assist = Mathf.Clamp(DriftAngle * SteerAssist, -MaxSteerAssist, MaxSteerAssist);
            float target = Mathf.Clamp(steerInput * limit + assist, -MaxSteerLow, MaxSteerLow);
            float maxStep = 190f * dt;
            SteerAngle += Mathf.Clamp(target - SteerAngle, -maxStep, maxStep);
        }

        public void Step(float dt, float throttle, float brake, float handbrake, float bodySpeed)
        {
            bool rearOpen = handbrake > 0.1f; // the handbrake opens the centre clutch, as on a real rally car
            int firstRear = 2;

            float drivenOmega = rearOpen
                ? (Wheels[0].Omega + Wheels[1].Omega) * 0.5f
                : (Wheels[0].Omega + Wheels[1].Omega + Wheels[2].Omega + Wheels[3].Omega) * 0.25f;
            float driveTorque = Drivetrain.Step(dt, throttle, drivenOmega, bodySpeed, WheelRadius);
            float engineInertia = Drivetrain.InertiaPerWheel;

            for (int i = 0; i < 4; i++)
            {
                WheelState w = Wheels[i];
                bool rear = i >= firstRear;
                float torque = rear ? driveTorque * 0.27f : driveTorque * 0.23f;
                float inertia = WheelInertia + engineInertia;
                if (rearOpen)
                {
                    torque = rear ? 0f : driveTorque * 0.25f;
                    if (rear) inertia = WheelInertia;
                }

                float mu = w.Grounded ? BaseGrip * w.Grip : 0f;
                if (rear) mu *= Mathf.Lerp(1f, RearGripUnderHandbrake, handbrake);

                // Pressure limiting stands in for a skilled left foot: the brake stops the car without killing steering.
                float brakeTorque = brake * Mathf.Min(rear ? 1500f : 2400f, BrakeForceLimit * mu * w.Load * WheelRadius + 40f);
                if (rear) brakeTorque += handbrake * HandbrakeTorque;

                SolveWheel(w, dt, torque, brakeTorque, inertia, mu);
            }

            // Limited-slip differentials: front, rear, then centre.
            LockTogether(Wheels[0], Wheels[1], 0.12f);
            LockTogether(Wheels[2], Wheels[3], 0.25f);
            if (!rearOpen)
            {
                float front = (Wheels[0].Omega + Wheels[1].Omega) * 0.5f;
                float back = (Wheels[2].Omega + Wheels[3].Omega) * 0.5f;
                float shift = (back - front) * 0.5f * 0.12f;
                Wheels[0].Omega += shift; Wheels[1].Omega += shift;
                Wheels[2].Omega -= shift; Wheels[3].Omega -= shift;
            }
        }

        /// <summary>Semi-implicit solve of tyre force and wheel spin, stable at any slip and at standstill.</summary>
        static void SolveWheel(WheelState w, float dt, float torque, float brakeTorque, float inertia, float mu)
        {
            float reference = Mathf.Max(Mathf.Abs(w.VLong), SlipFloorSpeed);
            float slideLong = w.Omega * WheelRadius - w.VLong;
            float sx = slideLong / (reference * PeakSlip);
            float sy = -w.VLat / (reference * PeakSlip);
            float s = Mathf.Sqrt(sx * sx + sy * sy);

            // Secant stiffness: force per metre-per-second of slide.
            float shape = s > 0.001f ? GripCurve(s) / s : GripCurve(0.001f) / 0.001f;
            float stiffness = mu * w.Load * shape / (reference * PeakSlip);

            float a = inertia / dt;
            float omega = (a * w.Omega + torque + WheelRadius * stiffness * w.VLong)
                          / (a + WheelRadius * WheelRadius * stiffness);

            float brakeDelta = brakeTorque / (a + WheelRadius * WheelRadius * stiffness);
            omega = Mathf.Abs(omega) <= brakeDelta ? 0f : omega - Mathf.Sign(omega) * brakeDelta;

            w.Omega = omega;
            w.ForceLong = stiffness * (omega * WheelRadius - w.VLong);
            w.ForceLat = -stiffness * w.VLat;

            // Keep the combined force inside the friction circle.
            float max = mu * w.Load;
            float f = Mathf.Sqrt(w.ForceLong * w.ForceLong + w.ForceLat * w.ForceLat);
            if (f > max && f > 0.001f)
            {
                w.ForceLong *= max / f;
                w.ForceLat *= max / f;
            }

            float slide = omega * WheelRadius - w.VLong;
            w.Slip = w.Grounded ? s : 0f;
            w.SlideSpeed = w.Grounded ? Mathf.Sqrt(slide * slide + w.VLat * w.VLat) : 0f;
        }

        /// <summary>Rises to 1 at slip 1 and falls off gently: snow keeps giving grip in a slide.</summary>
        static float GripCurve(float s)
        {
            return Mathf.Sin(1.35f * Mathf.Atan(2.3f * s));
        }

        static void LockTogether(WheelState a, WheelState b, float amount)
        {
            float shift = (b.Omega - a.Omega) * 0.5f * amount;
            a.Omega += shift;
            b.Omega -= shift;
        }
    }
}
