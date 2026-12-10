// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0

#nullable enable

using System;

namespace SDFormat.Math
{
    /// <summary>
    /// A quaternion for 3D rotations. Replaces gz::math::Quaterniond.
    /// Stored as (W, X, Y, Z) where W is the scalar component.
    /// </summary>
    public struct Quaterniond : IEquatable<Quaterniond>
    {
        public double W { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public static readonly Quaterniond Identity = new(1, 0, 0, 0);

        public Quaterniond(double w, double x, double y, double z)
        {
            W = w; X = x; Y = y; Z = z;
        }

        /// <summary>
        /// Construct from Euler angles (roll, pitch, yaw) in radians.
        /// </summary>
        public static Quaterniond FromEuler(double roll, double pitch, double yaw)
        {
            double cr = System.Math.Cos(roll * 0.5);
            double sr = System.Math.Sin(roll * 0.5);
            double cp = System.Math.Cos(pitch * 0.5);
            double sp = System.Math.Sin(pitch * 0.5);
            double cy = System.Math.Cos(yaw * 0.5);
            double sy = System.Math.Sin(yaw * 0.5);

            return new Quaterniond(
                cr * cp * cy + sr * sp * sy,
                sr * cp * cy - cr * sp * sy,
                cr * sp * cy + sr * cp * sy,
                cr * cp * sy - sr * sp * cy);
        }

        /// <summary>
        /// Construct from Euler angles vector (roll, pitch, yaw) in radians.
        /// </summary>
        public static Quaterniond FromEuler(Vector3d euler) =>
            FromEuler(euler.X, euler.Y, euler.Z);

        /// <summary>
        /// Below this value of cos(pitch) the rotation is treated as gimbal-locked (pitch = +-pi/2).
        /// Rounding noise of a unit quaternion is about 1e-16, so the roll/yaw of the regular branch
        /// (computed from values of that size) is accurate to about 1e-16 / cos(pitch); snapping to the
        /// gimbal branch costs at most cos(pitch) in the rotation. The two errors are equal at 1e-8.
        /// </summary>
        private const double GimbalLockThreshold = 1e-8;

        /// <summary>
        /// Get the Euler angles (roll, pitch, yaw) in radians, the inverse of <see cref="FromEuler(double, double, double)"/>.
        /// Roll and yaw are in [-pi, pi], pitch in [-pi/2, pi/2]; a non-unit quaternion is normalized first
        /// and <c>q</c> and <c>-q</c> give the same angles. The result never contains negative zero.
        /// </summary>
        /// <remarks>
        /// Follows gz-math <c>Quaternion::Euler()</c>, including its gimbal-lock branch: when the pitch
        /// is +-pi/2 only roll - yaw (pitch +pi/2) or roll + yaw (pitch -pi/2) is defined, so roll is
        /// reported as 0 and the rest goes into yaw. The pitch is computed with atan2 instead of asin so
        /// that it stays accurate next to +-pi/2, and the gimbal branch also covers rotations that are
        /// within rounding noise of the pole (a quaternion built from a pitch of exactly pi/2 is not
        /// exactly on it).
        /// </remarks>
        public Vector3d ToEuler()
        {
            var q = Normalized();
            double w = q.W, x = q.X, y = q.Y, z = q.Z;

            // Rotation matrix entries that determine the angles (ZYX convention).
            double sinp = 2.0 * (w * y - x * z);
            double r21 = 2.0 * (y * z + w * x);
            double r22 = w * w - x * x - y * y + z * z;
            double cosp = System.Math.Sqrt(r21 * r21 + r22 * r22);

            if (cosp < GimbalLockThreshold)
            {
                // Canonical hemisphere so that q and -q agree (atan2 of the negated pair differs by pi).
                if (w < 0 || (w == 0 && x < 0))
                {
                    w = -w;
                    x = -x;
                }

                double a = 2.0 * System.Math.Atan2(x, w);
                return sinp > 0
                    ? new Vector3d(0.0, System.Math.PI / 2, NoNegativeZero(-a))
                    : new Vector3d(0.0, -System.Math.PI / 2, NoNegativeZero(a));
            }

            double roll = System.Math.Atan2(r21, r22);
            double pitch = System.Math.Atan2(sinp, cosp);
            double yaw = System.Math.Atan2(2.0 * (x * y + w * z), w * w + x * x - y * y - z * z);

            return new Vector3d(NoNegativeZero(roll), NoNegativeZero(pitch), NoNegativeZero(yaw));
        }

        private static double NoNegativeZero(double value) => value == 0.0 ? 0.0 : value;

        public double Length() => System.Math.Sqrt(W * W + X * X + Y * Y + Z * Z);

        public Quaterniond Normalized()
        {
            double len = Length();
            return len > 0
                ? new Quaterniond(W / len, X / len, Y / len, Z / len)
                : Identity;
        }

        public Quaterniond Inverse()
        {
            double len2 = W * W + X * X + Y * Y + Z * Z;
            return len2 > 0
                ? new Quaterniond(W / len2, -X / len2, -Y / len2, -Z / len2)
                : Identity;
        }

        /// <summary>
        /// Rotate a vector by this quaternion: <c>q * v * q^-1</c> as in gz-math, so a quaternion that is not
        /// of unit length still only rotates (it does not scale).
        /// </summary>
        public Vector3d RotateVector(Vector3d v)
        {
            var q = this;
            var qVec = new Vector3d(q.X, q.Y, q.Z);
            var uv = qVec.Cross(v);
            var uuv = qVec.Cross(uv);
            var delta = 2.0 * (q.W * uv + uuv);
            // The expression above is exact for a unit quaternion. Otherwise it is |q|^2 times too large;
            // unit quaternions (up to rounding noise) keep their bit-identical result.
            double len2 = q.W * q.W + q.X * q.X + q.Y * q.Y + q.Z * q.Z;
            if (len2 > 0 && System.Math.Abs(len2 - 1.0) > 1e-12)
                delta = delta * (1.0 / len2);
            return v + delta;
        }

        public static Quaterniond operator *(Quaterniond a, Quaterniond b)
        {
            return new Quaterniond(
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);
        }

        public static bool operator ==(Quaterniond a, Quaterniond b) => a.Equals(b);
        public static bool operator !=(Quaterniond a, Quaterniond b) => !a.Equals(b);

        public bool Equals(Quaterniond other) =>
            W == other.W && X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is Quaterniond q && Equals(q);
        public override int GetHashCode() => HashCode.Combine(W + 0.0, X + 0.0, Y + 0.0, Z + 0.0);
        public override string ToString() =>
            NumberFormat.Format(W) + " " + NumberFormat.Format(X) + " " + NumberFormat.Format(Y) + " " + NumberFormat.Format(Z);

        public static Quaterniond Parse(string s)
        {
            var parts = NumberFormat.SplitWhiteSpace(s);
            if (parts.Length < 4)
                throw new FormatException($"Cannot parse Quaterniond from '{s}'");
            return new Quaterniond(
                NumberFormat.ParseToken(parts[0]), NumberFormat.ParseToken(parts[1]),
                NumberFormat.ParseToken(parts[2]), NumberFormat.ParseToken(parts[3]));
        }
    }
}
