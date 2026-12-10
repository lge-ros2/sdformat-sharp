// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0

#nullable enable

using System;
using System.Globalization;

namespace SDFormat.Math
{
    /// <summary>
    /// A 3D pose composed of a position (Vector3d) and rotation (Quaterniond).
    /// Replaces gz::math::Pose3d.
    /// </summary>
    /// <remarks>
    /// The rotation is stored as a quaternion. A pose that was created from Euler angles
    /// (<see cref="Pose3d(double, double, double, double, double, double)"/>, <see cref="Parse(string)"/>) also
    /// remembers those angles, and <see cref="ToString"/> prints them exactly as given, so that text written
    /// by a person (<c>1.5707</c>) is not turned into a rounding artifact (<c>1.5706999999999998</c>) by a
    /// quaternion round trip. Replacing the rotation (<see cref="Rotation"/> setter, <c>*</c>,
    /// <see cref="Inverse"/>, the quaternion constructors) drops the remembered angles and
    /// <see cref="ToString"/> then prints <see cref="Quaterniond.ToEuler"/> of the quaternion. Equality and
    /// hashing only look at the quaternion.
    /// </remarks>
    public struct Pose3d : IEquatable<Pose3d>
    {
        private Quaterniond _rotation;
        private Vector3d _euler;
        private bool _hasEuler;

        /// <summary>The position component.</summary>
        public Vector3d Position { get; set; }

        /// <summary>
        /// The rotation component. Setting it replaces the rotation, so angles remembered from the
        /// construction are dropped.
        /// </summary>
        public Quaterniond Rotation
        {
            get => _rotation;
            set
            {
                _rotation = value;
                _euler = default;
                _hasEuler = false;
            }
        }

        /// <summary>
        /// The rotation as (roll, pitch, yaw) in radians: the angles this pose was created from if the
        /// rotation was not replaced since, otherwise <see cref="Quaterniond.ToEuler"/>.
        /// </summary>
        public Vector3d Euler => _hasEuler ? _euler : _rotation.ToEuler();

        public static readonly Pose3d Zero = new(Vector3d.Zero, Quaterniond.Identity);

        public Pose3d(Vector3d position, Quaterniond rotation)
        {
            Position = position;
            _rotation = rotation;
            _euler = default;
            _hasEuler = false;
        }

        public Pose3d(double x, double y, double z, double roll, double pitch, double yaw)
        {
            Position = new Vector3d(x, y, z);
            _rotation = Quaterniond.FromEuler(roll, pitch, yaw);
            _euler = new Vector3d(roll, pitch, yaw);
            _hasEuler = true;
        }

        public Pose3d(double x, double y, double z, double qw, double qx, double qy, double qz)
        {
            Position = new Vector3d(x, y, z);
            _rotation = new Quaterniond(qw, qx, qy, qz);
            _euler = default;
            _hasEuler = false;
        }

        /// <summary>
        /// Return the inverse of this pose.
        /// </summary>
        public Pose3d Inverse()
        {
            var invRot = Rotation.Inverse();
            return new Pose3d(invRot.RotateVector(-Position), invRot);
        }

        /// <summary>
        /// Compose two poses: result = this * other
        /// </summary>
        public static Pose3d operator *(Pose3d a, Pose3d b)
        {
            return new Pose3d(
                a.Position + a.Rotation.RotateVector(b.Position),
                a.Rotation * b.Rotation);
        }

        public static bool operator ==(Pose3d a, Pose3d b) => a.Equals(b);
        public static bool operator !=(Pose3d a, Pose3d b) => !a.Equals(b);

        public bool Equals(Pose3d other) =>
            Position.Equals(other.Position) && Rotation.Equals(other.Rotation);
        public override bool Equals(object? obj) => obj is Pose3d p && Equals(p);
        public override int GetHashCode() => HashCode.Combine(Position, Rotation);

        /// <summary>
        /// Returns a string representation as "x y z roll pitch yaw" (radians), the form <see cref="Parse(string)"/>
        /// reads. Culture-invariant and lossless (shortest round-trip), negative zero is written as <c>0</c>.
        /// </summary>
        public override string ToString()
        {
            // Full round-trip precision on purpose. Rounding (e.g. 15 digits) can push a pitch of exactly
            // pi/2 past the gimbal-lock boundary, and the reload then reports an equivalent but different rpy.
            var euler = Euler;
            return string.Concat(
                FormatNumber(Position.X), " ", FormatNumber(Position.Y), " ", FormatNumber(Position.Z), " ",
                FormatNumber(euler.X), " ", FormatNumber(euler.Y), " ", FormatNumber(euler.Z));
        }

        // Same text on every runtime (Mono keeps only 15 digits by default); negative zero is written as "0".
        private static string FormatNumber(double value) => NumberFormat.Format(value);

        /// <summary>
        /// Parse from "x y z roll pitch yaw" format: exactly six finite numbers (radians) separated by
        /// white space (spaces, tabs, line breaks), invariant culture. The angles are kept as written.
        /// </summary>
        /// <exception cref="FormatException">The text is not six finite numbers.</exception>
        public static Pose3d Parse(string s)
        {
            if (!TryParse(s, quaternion: false, inDegrees: false, out var pose, out var error))
                throw new FormatException(error);
            return pose;
        }

        /// <summary>
        /// Try to parse "x y z roll pitch yaw" (see <see cref="Parse(string)"/>).
        /// </summary>
        public static bool TryParse(string? s, out Pose3d pose) =>
            TryParse(s, quaternion: false, inDegrees: false, out pose, out _);

        /// <summary>
        /// Parse the text of a &lt;pose&gt; element: six numbers (x y z roll pitch yaw, optionally with the
        /// angles in degrees) or, with <paramref name="quaternion"/>, seven (x y z qx qy qz qw; the quaternion
        /// is normalized, degrees do not apply). Numbers must be finite.
        /// </summary>
        internal static bool TryParse(string? text, bool quaternion, bool inDegrees, out Pose3d pose, out string error)
        {
            pose = Zero;
            error = string.Empty;

            if (quaternion && inDegrees)
            {
                error = "The attribute //pose[@degrees='true'] does not apply when parsing quaternions, " +
                    "//pose[@rotation_format='quat_xyzw'].";
                return false;
            }

            string[] parts = (text ?? string.Empty).Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries);
            int expected = quaternion ? 7 : 6;
            string format = quaternion ? "quat_xyzw" : "euler_rpy";
            if (parts.Length != expected)
            {
                error = $"The value for //pose[@rotation_format='{format}'] must have {expected} values, " +
                    $"but {parts.Length} were found in '{text}'.";
                return false;
            }

            var v = new double[expected];
            for (int i = 0; i < expected; i++)
            {
                if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                {
                    error = $"Invalid argument. Unable to set value [{text}] for pose.";
                    return false;
                }
                if (double.IsNaN(v[i]) || double.IsInfinity(v[i]))
                {
                    error = "Pose values must be finite.";
                    return false;
                }
            }

            if (quaternion)
            {
                // The file lists x y z, qx qy qz qw; the quaternion is stored w first. A zero quaternion
                // becomes the identity, as in gz-math.
                var q = new Quaterniond(v[6], v[3], v[4], v[5]).Normalized();
                pose = new Pose3d(new Vector3d(v[0], v[1], v[2]), q);
            }
            else if (inDegrees)
            {
                const double DegToRad = 0.017453292519943295;
                pose = new Pose3d(v[0], v[1], v[2], v[3] * DegToRad, v[4] * DegToRad, v[5] * DegToRad);
            }
            else
            {
                pose = new Pose3d(v[0], v[1], v[2], v[3], v[4], v[5]);
            }
            return true;
        }
    }
}
