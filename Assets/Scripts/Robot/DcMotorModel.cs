using System;

namespace FtcSim
{
    /// <summary>Linear DC motor: torque falls linearly from stall torque to zero at free speed.</summary>
    public class DcMotorModel
    {
        const float NominalVoltage = 12f;

        readonly float _stallTorque;   // at output shaft (after gearRatio)
        readonly float _freeOmega;     // rad/s at output shaft (after gearRatio)

        /// <summary>Commanded power, clamped to [-1, 1].</summary>
        public float Power
        {
            get => _power;
            set => _power = Math.Max(-1f, Math.Min(1f, value));
        }
        float _power;

        public bool Brake;
        public float Voltage = 12.5f;

        public DcMotorModel(MotorSpec spec, float gearRatio = 1f)
        {
            _stallTorque = spec.StallTorqueNm * gearRatio;
            _freeOmega = spec.FreeSpeedRpm * 2f * (float)Math.PI / 60f / gearRatio;
        }

        /// <summary>Torque (N·m) at the output shaft for the given output angular velocity (rad/s).</summary>
        public float Torque(float outputOmegaRadPerSec)
        {
            float damping = _stallTorque / _freeOmega * outputOmegaRadPerSec;
            if (_power == 0f) return Brake ? -damping : 0f;
            return _stallTorque * (_power * Voltage / NominalVoltage) - damping;
        }
    }
}
