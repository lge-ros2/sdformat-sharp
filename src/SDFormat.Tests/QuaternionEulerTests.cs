// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Euler <-> quaternion conversion: Quaterniond.FromEuler / ToEuler.

using System;
using System.Collections.Generic;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class QuaternionEulerTests
    {
        private const double Pi = System.Math.PI;
        private const double HalfPi = System.Math.PI / 2;

        // ---- Helpers -------------------------------------------------------------------------------------

        /// <summary>Smallest angle between two angles, so +pi and -pi are 0 apart.</summary>
        private static double AngleDiff(double a, double b)
        {
            double d = (a - b) % (2 * Pi);
            if (d > Pi) d -= 2 * Pi;
            if (d < -Pi) d += 2 * Pi;
            return System.Math.Abs(d);
        }

        /// <summary>Rotation difference of two quaternions in radians, q and -q being the same rotation.</summary>
        private static double RotationAngle(Quaterniond a, Quaterniond b)
        {
            // Angle of a * b^-1; atan2 instead of acos(dot) which loses half the digits near 0.
            var r = a.Normalized() * b.Normalized().Inverse();
            double vec = System.Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z);
            return 2.0 * System.Math.Atan2(vec, System.Math.Abs(r.W));
        }

        private static void AssertSameRotation(Quaterniond expected, Quaterniond actual, double tolerance = 1e-12)
        {
            double angle = RotationAngle(expected, actual);
            Assert.True(angle <= tolerance, $"rotations differ by {angle} rad: {expected} vs {actual}");
        }

        private static void AssertEuler(double roll, double pitch, double yaw, Vector3d actual, double tolerance = 1e-12)
        {
            Assert.True(AngleDiff(roll, actual.X) <= tolerance, $"roll {actual.X}, expected {roll}");
            Assert.True(System.Math.Abs(pitch - actual.Y) <= tolerance, $"pitch {actual.Y}, expected {pitch}");
            Assert.True(AngleDiff(yaw, actual.Z) <= tolerance, $"yaw {actual.Z}, expected {yaw}");
        }

        private static bool IsNegativeZero(double v) => v == 0.0 && BitConverter.DoubleToInt64Bits(v) != 0L;

        /// <summary>Independent reference: R = Rz(yaw) * Ry(pitch) * Rx(roll) applied to a vector.</summary>
        private static Vector3d RotateReference(double roll, double pitch, double yaw, Vector3d v)
        {
            double x = v.X, y = v.Y, z = v.Z;
            // Rx
            double y1 = System.Math.Cos(roll) * y - System.Math.Sin(roll) * z;
            double z1 = System.Math.Sin(roll) * y + System.Math.Cos(roll) * z;
            y = y1; z = z1;
            // Ry
            double x2 = System.Math.Cos(pitch) * x + System.Math.Sin(pitch) * z;
            double z2 = -System.Math.Sin(pitch) * x + System.Math.Cos(pitch) * z;
            x = x2; z = z2;
            // Rz
            double x3 = System.Math.Cos(yaw) * x - System.Math.Sin(yaw) * y;
            double y3 = System.Math.Sin(yaw) * x + System.Math.Cos(yaw) * y;
            return new Vector3d(x3, y3, z);
        }

        /// <summary>The gz-math Quaternion::Euler() algorithm for the regular (non gimbal-lock) case.</summary>
        private static Vector3d GzMathEuler(Quaterniond input)
        {
            var q = input.Normalized();
            double squ = q.W * q.W, sqx = q.X * q.X, sqy = q.Y * q.Y, sqz = q.Z * q.Z;
            double sarg = -2 * (q.X * q.Z - q.W * q.Y);
            return new Vector3d(
                System.Math.Atan2(2 * (q.Y * q.Z + q.W * q.X), squ - sqx - sqy + sqz),
                System.Math.Asin(sarg),
                System.Math.Atan2(2 * (q.X * q.Y + q.W * q.Z), squ + sqx - sqy - sqz));
        }

        private static IEnumerable<double> Linspace(double from, double to, int count)
        {
            for (int i = 0; i < count; i++)
                yield return from + (to - from) * i / (count - 1);
        }

        private static Quaterniond RandomUnitQuaternion(Random rng)
        {
            // Marsaglia: normalized 4D gaussian, uniform on the sphere.
            double Gauss() => System.Math.Sqrt(-2 * System.Math.Log(1 - rng.NextDouble())) * System.Math.Cos(2 * Pi * rng.NextDouble());
            return new Quaterniond(Gauss(), Gauss(), Gauss(), Gauss()).Normalized();
        }

        public static IEnumerable<object[]> SingleAngles()
        {
            double[] angles =
            {
                0, 1e-12, -1e-12, 1e-6, -1e-6, 0.001, 0.1, -0.1, 0.5, -0.5, 1.0, -1.0, Pi / 4, -Pi / 4,
                1.5707, -1.5707, 2.0, -2.0, 3.0, -3.0, 3.14159, -3.14159, Pi - 1e-9, -Pi + 1e-9,
            };
            foreach (var a in angles) yield return new object[] { a };
        }

        // ---- Identity and known rotations ---------------------------------------------------------------

        [Fact]
        public void Identity_HasZeroAngles()
        {
            var e = Quaterniond.Identity.ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(0.0, e.Y);
            Assert.Equal(0.0, e.Z);
        }

        [Fact]
        public void FromEuler_ZeroAngles_IsIdentity()
        {
            Assert.Equal(Quaterniond.Identity, Quaterniond.FromEuler(0, 0, 0));
            Assert.Equal(Quaterniond.Identity, Quaterniond.FromEuler(Vector3d.Zero));
        }

        [Fact]
        public void Identity_ToEulerHasNoNegativeZero()
        {
            var e = Quaterniond.Identity.ToEuler();
            Assert.False(IsNegativeZero(e.X));
            Assert.False(IsNegativeZero(e.Y));
            Assert.False(IsNegativeZero(e.Z));
        }

        [Fact]
        public void NegativeZeroQuaternionComponents_GiveNoNegativeZeroAngles()
        {
            var e = new Quaterniond(1, -0.0, -0.0, -0.0).ToEuler();
            Assert.False(IsNegativeZero(e.X));
            Assert.False(IsNegativeZero(e.Y));
            Assert.False(IsNegativeZero(e.Z));

            var f = Quaterniond.FromEuler(-0.0, -0.0, -0.0).ToEuler();
            Assert.False(IsNegativeZero(f.X));
            Assert.False(IsNegativeZero(f.Y));
            Assert.False(IsNegativeZero(f.Z));
        }

        [Fact]
        public void DefaultQuaternion_IsTreatedAsIdentity()
        {
            var e = default(Quaterniond).ToEuler();
            Assert.Equal(new Vector3d(0, 0, 0), e);
        }

        [Fact]
        public void QuarterTurnAboutZ_IsYawHalfPi()
        {
            double s = System.Math.Sqrt(0.5);
            AssertEuler(0, 0, HalfPi, new Quaterniond(s, 0, 0, s).ToEuler());
        }

        [Fact]
        public void QuarterTurnAboutX_IsRollHalfPi()
        {
            double s = System.Math.Sqrt(0.5);
            AssertEuler(HalfPi, 0, 0, new Quaterniond(s, s, 0, 0).ToEuler());
        }

        [Fact]
        public void QuarterTurnAboutY_IsPitchHalfPi()
        {
            double s = System.Math.Sqrt(0.5);
            AssertEuler(0, HalfPi, 0, new Quaterniond(s, 0, s, 0).ToEuler());
        }

        [Fact]
        public void HalfTurnAboutZ_IsYawPi()
        {
            var e = new Quaterniond(0, 0, 0, 1).ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(0.0, e.Y);
            Assert.Equal(Pi, System.Math.Abs(e.Z), 12);
        }

        [Fact]
        public void HalfTurnAboutX_IsRollPi()
        {
            var e = new Quaterniond(0, 1, 0, 0).ToEuler();
            Assert.Equal(Pi, System.Math.Abs(e.X), 12);
            Assert.Equal(0.0, e.Y, 12);
            Assert.Equal(0.0, e.Z, 12);
        }

        [Fact]
        public void HalfTurnAboutY_ReportsEquivalentAngles()
        {
            // (0, pi, 0) is outside the pitch range; the equivalent is (pi, 0, pi).
            var q = new Quaterniond(0, 0, 1, 0);
            var e = q.ToEuler();
            Assert.InRange(e.Y, -HalfPi, HalfPi);
            AssertSameRotation(q, Quaterniond.FromEuler(e));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(0.3)]
        [InlineData(-1.2)]
        [InlineData(2.5)]
        public void FromEuler_SingleAxis_HasTheExpectedComponents(double angle)
        {
            var roll = Quaterniond.FromEuler(angle, 0, 0);
            Assert.Equal(System.Math.Cos(angle / 2), roll.W, 14);
            Assert.Equal(System.Math.Sin(angle / 2), roll.X, 14);
            Assert.Equal(0.0, roll.Y, 14);
            Assert.Equal(0.0, roll.Z, 14);

            var pitch = Quaterniond.FromEuler(0, angle, 0);
            Assert.Equal(System.Math.Cos(angle / 2), pitch.W, 14);
            Assert.Equal(System.Math.Sin(angle / 2), pitch.Y, 14);

            var yaw = Quaterniond.FromEuler(0, 0, angle);
            Assert.Equal(System.Math.Cos(angle / 2), yaw.W, 14);
            Assert.Equal(System.Math.Sin(angle / 2), yaw.Z, 14);
        }

        // ---- Convention: R = Rz(yaw) * Ry(pitch) * Rx(roll) ---------------------------------------------

        [Theory]
        [InlineData(0.1, 0.2, 0.3)]
        [InlineData(-1.0, 0.5, 2.0)]
        [InlineData(3.0, -1.2, -2.5)]
        [InlineData(0.0, 1.0, 0.0)]
        [InlineData(2.0, 0.0, 0.0)]
        [InlineData(0.0, 0.0, -2.0)]
        public void FromEuler_RotatesVectorsLikeTheZyxMatrixProduct(double roll, double pitch, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, pitch, yaw);
            foreach (var v in new[] { Vector3d.UnitX, Vector3d.UnitY, Vector3d.UnitZ, new Vector3d(1.5, -2.5, 0.75) })
            {
                var expected = RotateReference(roll, pitch, yaw, v);
                var actual = q.RotateVector(v);
                Assert.True((expected - actual).Length() < 1e-12, $"{v}: expected {expected}, got {actual}");
            }
        }

        [Fact]
        public void FromEuler_ComposesAsYawThenPitchThenRoll()
        {
            var composed = Quaterniond.FromEuler(0, 0, 0.7) * Quaterniond.FromEuler(0, 0.4, 0) * Quaterniond.FromEuler(0.2, 0, 0);
            AssertSameRotation(composed, Quaterniond.FromEuler(0.2, 0.4, 0.7));
        }

        [Fact]
        public void FromEuler_VectorOverloadMatchesComponents()
        {
            Assert.Equal(Quaterniond.FromEuler(0.1, -0.2, 0.3), Quaterniond.FromEuler(new Vector3d(0.1, -0.2, 0.3)));
        }

        [Fact]
        public void FromEuler_IsAUnitQuaternion()
        {
            foreach (var r in Linspace(-7, 7, 15))
                foreach (var p in Linspace(-7, 7, 15))
                    foreach (var y in Linspace(-7, 7, 15))
                        Assert.Equal(1.0, Quaterniond.FromEuler(r, p, y).Length(), 14);
        }

        // ---- Euler -> quaternion -> Euler ---------------------------------------------------------------

        [Theory]
        [MemberData(nameof(SingleAngles))]
        public void SingleAxisRoll_RoundTrips(double angle)
        {
            AssertEuler(angle, 0, 0, Quaterniond.FromEuler(angle, 0, 0).ToEuler());
        }

        [Theory]
        [MemberData(nameof(SingleAngles))]
        public void SingleAxisYaw_RoundTrips(double angle)
        {
            AssertEuler(0, 0, angle, Quaterniond.FromEuler(0, 0, angle).ToEuler());
        }

        [Theory]
        [MemberData(nameof(SingleAngles))]
        public void SingleAxisPitch_RoundTrips_WhenInRange(double angle)
        {
            // Pitch is only defined in [-pi/2, pi/2] and the pole itself is the gimbal-lock case.
            if (System.Math.Abs(angle) >= 1.5707 + 1e-9 && System.Math.Abs(angle) != 1.5707)
                return;
            AssertEuler(0, angle, 0, Quaterniond.FromEuler(0, angle, 0).ToEuler());
        }

        [Theory]
        [MemberData(nameof(SingleAngles))]
        public void SingleAxis_ProducesTheSameRotationAfterRoundTrip(double angle)
        {
            foreach (var q in new[]
            {
                Quaterniond.FromEuler(angle, 0, 0),
                Quaterniond.FromEuler(0, angle, 0),
                Quaterniond.FromEuler(0, 0, angle),
            })
            {
                AssertSameRotation(q, Quaterniond.FromEuler(q.ToEuler()));
            }
        }

        [Fact]
        public void RegularRange_RoundTripsToTheSameAngles()
        {
            // roll, yaw in (-pi, pi), pitch strictly inside (-pi/2, pi/2): rpy -> q -> rpy is the identity.
            foreach (var roll in Linspace(-3.1, 3.1, 25))
            foreach (var pitch in Linspace(-1.55, 1.55, 25))
            foreach (var yaw in Linspace(-3.1, 3.1, 25))
            {
                var e = Quaterniond.FromEuler(roll, pitch, yaw).ToEuler();
                AssertEuler(roll, pitch, yaw, e, 1e-11);
            }
        }

        [Fact]
        public void RandomAngles_RoundTripToTheSameAngles()
        {
            var rng = new Random(12345);
            for (int i = 0; i < 5000; i++)
            {
                double roll = (rng.NextDouble() * 2 - 1) * (Pi - 1e-6);
                double yaw = (rng.NextDouble() * 2 - 1) * (Pi - 1e-6);
                double pitch = (rng.NextDouble() * 2 - 1) * (HalfPi - 1e-3);
                AssertEuler(roll, pitch, yaw, Quaterniond.FromEuler(roll, pitch, yaw).ToEuler(), 1e-10);
            }
        }

        [Fact]
        public void RegularRange_AgreesWithTheGzMathAlgorithm()
        {
            var rng = new Random(777);
            for (int i = 0; i < 2000; i++)
            {
                var q = RandomUnitQuaternion(rng);
                var gz = GzMathEuler(q);
                if (System.Math.Abs(gz.Y) > HalfPi - 1e-4)
                    continue;
                var e = q.ToEuler();
                Assert.True(AngleDiff(gz.X, e.X) < 1e-9 && AngleDiff(gz.Z, e.Z) < 1e-9 && System.Math.Abs(gz.Y - e.Y) < 1e-9,
                    $"{q}: gz-math {gz}, got {e}");
            }
        }

        [Fact]
        public void RegularRange_AgreesWithTheGzMathAlgorithm_ForRpyInput()
        {
            foreach (var roll in Linspace(-3, 3, 9))
            foreach (var pitch in Linspace(-1.4, 1.4, 9))
            foreach (var yaw in Linspace(-3, 3, 9))
            {
                var q = Quaterniond.FromEuler(roll, pitch, yaw);
                var gz = GzMathEuler(q);
                var e = q.ToEuler();
                Assert.Equal(gz.X, e.X, 12);
                Assert.Equal(gz.Y, e.Y, 12);
                Assert.Equal(gz.Z, e.Z, 12);
            }
        }

        [Fact]
        public void Angles_StayInTheirRanges()
        {
            var rng = new Random(99);
            for (int i = 0; i < 3000; i++)
            {
                var e = RandomUnitQuaternion(rng).ToEuler();
                Assert.InRange(e.X, -Pi, Pi);
                Assert.InRange(e.Y, -HalfPi, HalfPi);
                Assert.InRange(e.Z, -Pi, Pi);
            }
        }

        // ---- Quaternion -> Euler -> quaternion ----------------------------------------------------------

        [Fact]
        public void RandomRotations_SurviveTheQuaternionEulerQuaternionCycle()
        {
            var rng = new Random(2024);
            for (int i = 0; i < 5000; i++)
            {
                var q = RandomUnitQuaternion(rng);
                AssertSameRotation(q, Quaterniond.FromEuler(q.ToEuler()), 1e-8);
            }
        }

        [Fact]
        public void EulerOfTheCycleIsStable()
        {
            // q -> rpy -> q' -> rpy' : the second rpy equals the first (no drift on repeated conversion).
            var rng = new Random(31337);
            for (int i = 0; i < 2000; i++)
            {
                var e1 = RandomUnitQuaternion(rng).ToEuler();
                var e2 = Quaterniond.FromEuler(e1).ToEuler();
                if (System.Math.Abs(e1.Y) > HalfPi - 1e-3)
                    continue;
                AssertEuler(e1.X, e1.Y, e1.Z, e2, 1e-9);
            }
        }

        [Fact]
        public void NearThePole_QuaternionEulerQuaternionCycleStaysAccurate()
        {
            var rng = new Random(5);
            double[] distances = { 0, 1e-15, 1e-13, 1e-11, 1e-10, 1e-9, 1e-8, 1e-7, 1e-6, 1e-5, 1e-4, 1e-3, 1e-2 };
            foreach (var sign in new[] { 1.0, -1.0 })
            foreach (var d in distances)
            {
                for (int i = 0; i < 20; i++)
                {
                    double roll = (rng.NextDouble() * 2 - 1) * Pi;
                    double yaw = (rng.NextDouble() * 2 - 1) * Pi;
                    var q = Quaterniond.FromEuler(roll, sign * (HalfPi - d), yaw);
                    var e = q.ToEuler();
                    Assert.InRange(e.Y, -HalfPi, HalfPi);
                    AssertSameRotation(q, Quaterniond.FromEuler(e), 5e-8);
                }
            }
        }

        // ---- Gimbal lock --------------------------------------------------------------------------------

        [Fact]
        public void PitchExactlyHalfPi_WithZeroRollAndYaw_ReportsZeroRollAndYaw()
        {
            var e = Quaterniond.FromEuler(0, HalfPi, 0).ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(HalfPi, e.Y);
            Assert.Equal(0.0, e.Z);
        }

        [Fact]
        public void PitchExactlyMinusHalfPi_WithZeroRollAndYaw_ReportsZeroRollAndYaw()
        {
            var e = Quaterniond.FromEuler(0, -HalfPi, 0).ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(-HalfPi, e.Y);
            Assert.Equal(0.0, e.Z);
        }

        [Theory]
        [InlineData(0.0, 0.7)]
        [InlineData(0.4, 0.0)]
        [InlineData(0.4, 0.7)]
        [InlineData(-1.0, 2.0)]
        [InlineData(3.0, -3.0)]
        [InlineData(2.0, 2.0)]
        public void PitchHalfPi_PutsRollMinusYawIntoYaw(double roll, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, HalfPi, yaw);
            var e = q.ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(HalfPi, e.Y);
            Assert.True(AngleDiff(yaw - roll, e.Z) < 1e-12, $"yaw {e.Z}, expected {yaw - roll}");
            AssertSameRotation(q, Quaterniond.FromEuler(e));
        }

        [Theory]
        [InlineData(0.0, 0.7)]
        [InlineData(0.4, 0.0)]
        [InlineData(0.4, 0.7)]
        [InlineData(-1.0, 2.0)]
        [InlineData(3.0, -3.0)]
        [InlineData(2.0, 2.0)]
        public void PitchMinusHalfPi_PutsRollPlusYawIntoYaw(double roll, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, -HalfPi, yaw);
            var e = q.ToEuler();
            Assert.Equal(0.0, e.X);
            Assert.Equal(-HalfPi, e.Y);
            Assert.True(AngleDiff(yaw + roll, e.Z) < 1e-12, $"yaw {e.Z}, expected {yaw + roll}");
            AssertSameRotation(q, Quaterniond.FromEuler(e));
        }

        [Theory]
        [InlineData(1.5707963267948966)]   // pi/2
        [InlineData(-1.5707963267948966)]
        [InlineData(1.5707963267948968)]   // one ulp beyond pi/2
        [InlineData(-1.5707963267948968)]
        [InlineData(1.5707963267948963)]   // one ulp below pi/2
        public void PitchAtTheGimbalBoundary_IsStable(double pitch)
        {
            foreach (var roll in new[] { 0.0, 0.3, -2.0 })
            foreach (var yaw in new[] { 0.0, 0.9, -3.0 })
            {
                var q = Quaterniond.FromEuler(roll, pitch, yaw);
                var e = q.ToEuler();
                Assert.InRange(e.Y, -HalfPi, HalfPi);
                Assert.Equal(System.Math.Sign(pitch) * HalfPi, e.Y, 12);
                AssertSameRotation(q, Quaterniond.FromEuler(e), 1e-12);

                // The reported angles are a fixed point of the conversion, not just equivalent.
                var again = Quaterniond.FromEuler(e).ToEuler();
                Assert.Equal(e.X, again.X, 12);
                Assert.Equal(e.Y, again.Y, 12);
                Assert.True(AngleDiff(e.Z, again.Z) < 1e-12);
            }
        }

        [Theory]
        [InlineData(0.1)]
        [InlineData(0.5)]
        [InlineData(1.0)]
        public void PitchBeyondHalfPi_ReportsTheEquivalentAngles(double excess)
        {
            double roll = 0.3, yaw = -0.4;
            var q = Quaterniond.FromEuler(roll, HalfPi + excess, yaw);
            var e = q.ToEuler();
            Assert.Equal(HalfPi - excess, e.Y, 12);
            Assert.True(AngleDiff(roll + Pi, e.X) < 1e-12);
            Assert.True(AngleDiff(yaw + Pi, e.Z) < 1e-12);
            AssertSameRotation(q, Quaterniond.FromEuler(e));
        }

        [Theory]
        [InlineData(0.1)]
        [InlineData(0.5)]
        [InlineData(1.0)]
        public void PitchBelowMinusHalfPi_ReportsTheEquivalentAngles(double excess)
        {
            double roll = -1.1, yaw = 2.2;
            var q = Quaterniond.FromEuler(roll, -HalfPi - excess, yaw);
            var e = q.ToEuler();
            Assert.Equal(-HalfPi + excess, e.Y, 12);
            AssertSameRotation(q, Quaterniond.FromEuler(e));
        }

        [Theory]
        [InlineData(1e-3)]
        [InlineData(1e-6)]
        [InlineData(1e-9)]
        [InlineData(1e-12)]
        public void PitchJustBelowAndAboveTheGimbalLock_IsAccurate(double delta)
        {
            foreach (var pitch in new[] { HalfPi - delta, HalfPi + delta, -HalfPi + delta, -HalfPi - delta })
            {
                var q = Quaterniond.FromEuler(0.6, pitch, -0.8);
                var e = q.ToEuler();
                Assert.InRange(e.Y, -HalfPi, HalfPi);
                AssertSameRotation(q, Quaterniond.FromEuler(e), 5e-8);
            }
        }

        // ---- Wrapping, normalization, sign --------------------------------------------------------------

        [Theory]
        [InlineData(4.0, 0.0, 0.0)]
        [InlineData(-4.0, 0.0, 0.0)]
        [InlineData(0.0, 0.0, 7.0)]
        [InlineData(0.0, 0.0, -7.0)]
        [InlineData(7.0, -1.0, 12.566370614359172)]
        [InlineData(100.0, 0.5, -100.0)]
        [InlineData(2 * Pi, 0.0, -2 * Pi)]
        [InlineData(3 * Pi, 0.2, 5 * Pi)]
        public void AnglesOutsideTheRange_AreWrappedAndKeepTheRotation(double roll, double pitch, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, pitch, yaw);
            var e = q.ToEuler();
            Assert.InRange(e.X, -Pi, Pi);
            Assert.InRange(e.Z, -Pi, Pi);
            AssertSameRotation(q, Quaterniond.FromEuler(e), 1e-11);
            Assert.True(AngleDiff(roll, e.X) < 1e-9);
            Assert.True(AngleDiff(yaw, e.Z) < 1e-9);
        }

        [Fact]
        public void PitchOutsideTheRange_IsFoldedIntoTheRange()
        {
            foreach (var pitch in new[] { 2.0, -2.0, 3.0, 4.0, -5.0, 7.0 })
            {
                var q = Quaterniond.FromEuler(0.2, pitch, 0.3);
                var e = q.ToEuler();
                Assert.InRange(e.Y, -HalfPi, HalfPi);
                AssertSameRotation(q, Quaterniond.FromEuler(e), 1e-11);
            }
        }

        [Theory]
        [InlineData(2.0)]
        [InlineData(0.5)]
        [InlineData(1e6)]
        [InlineData(1e-6)]
        public void NonUnitQuaternion_IsNormalizedBeforeConversion(double scale)
        {
            var unit = Quaterniond.FromEuler(0.3, -0.4, 0.5);
            var scaled = new Quaterniond(unit.W * scale, unit.X * scale, unit.Y * scale, unit.Z * scale);
            var a = unit.ToEuler();
            var b = scaled.ToEuler();
            Assert.Equal(a.X, b.X, 9);
            Assert.Equal(a.Y, b.Y, 9);
            Assert.Equal(a.Z, b.Z, 9);
        }

        [Fact]
        public void NonUnitQuaternionAtTheGimbalLock_IsNormalized()
        {
            var unit = Quaterniond.FromEuler(0.2, HalfPi, 0.9);
            var scaled = new Quaterniond(unit.W * 5, unit.X * 5, unit.Y * 5, unit.Z * 5);
            var a = unit.ToEuler();
            var b = scaled.ToEuler();
            Assert.Equal(a.X, b.X, 12);
            Assert.Equal(a.Y, b.Y, 12);
            Assert.Equal(a.Z, b.Z, 12);
        }

        [Fact]
        public void ZeroQuaternion_IsTreatedAsIdentity()
        {
            Assert.Equal(new Vector3d(0, 0, 0), new Quaterniond(0, 0, 0, 0).ToEuler());
        }

        [Fact]
        public void NegatedQuaternion_GivesTheSameAngles()
        {
            var rng = new Random(8);
            for (int i = 0; i < 2000; i++)
            {
                var q = RandomUnitQuaternion(rng);
                var n = new Quaterniond(-q.W, -q.X, -q.Y, -q.Z);
                var a = q.ToEuler();
                var b = n.ToEuler();
                Assert.Equal(a.X, b.X, 12);
                Assert.Equal(a.Y, b.Y, 12);
                Assert.Equal(a.Z, b.Z, 12);
            }
        }

        [Theory]
        [InlineData(0.0, HalfPi, 0.0)]
        [InlineData(0.0, -HalfPi, 0.0)]
        [InlineData(0.3, HalfPi, 2.9)]
        [InlineData(-3.0, -HalfPi, 3.0)]
        [InlineData(0.0, 0.0, Pi)]
        [InlineData(Pi, 0.0, 0.0)]
        [InlineData(1.0, HalfPi, 1.0)]
        public void NegatedQuaternion_GivesTheSameAngles_AtSpecialRotations(double roll, double pitch, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, pitch, yaw);
            var n = new Quaterniond(-q.W, -q.X, -q.Y, -q.Z);
            var a = q.ToEuler();
            var b = n.ToEuler();
            Assert.Equal(a.X, b.X, 12);
            Assert.Equal(a.Y, b.Y, 12);
            Assert.Equal(a.Z, b.Z, 12);
        }

        [Fact]
        public void QuaternionWithZeroScalarPart_AtTheGimbalLock_AgreesWithItsNegative()
        {
            // w == 0 with pitch +-pi/2: roll - yaw (or roll + yaw) is +-pi.
            foreach (var q in new[] { new Quaterniond(0, 1, 0, 0), new Quaterniond(0, -1, 0, 0) })
            {
                var a = q.ToEuler();
                var b = new Quaterniond(-q.W, -q.X, -q.Y, -q.Z).ToEuler();
                Assert.Equal(a.X, b.X, 12);
                Assert.Equal(a.Y, b.Y, 12);
                Assert.Equal(a.Z, b.Z, 12);
            }
        }

        // ---- Other quaternion operations used by the conversions ----------------------------------------

        [Fact]
        public void Inverse_ComposedWithTheQuaternion_IsIdentity()
        {
            var rng = new Random(3);
            for (int i = 0; i < 200; i++)
            {
                var q = RandomUnitQuaternion(rng);
                AssertSameRotation(Quaterniond.Identity, q * q.Inverse());
                AssertSameRotation(Quaterniond.Identity, q.Inverse() * q);
            }
        }

        [Fact]
        public void Product_OfRotationsAboutTheSameAxis_AddsTheAngles()
        {
            var q = Quaterniond.FromEuler(0, 0, 0.3) * Quaterniond.FromEuler(0, 0, 0.4);
            AssertEuler(0, 0, 0.7, q.ToEuler());
        }

        [Fact]
        public void Product_OfRollAndYaw_MatchesTheClosedForm()
        {
            // 90 degrees about x, then 90 degrees about the world z: result rpy is (pi/2, 0, pi/2).
            var q = Quaterniond.FromEuler(0, 0, HalfPi) * Quaterniond.FromEuler(HalfPi, 0, 0);
            AssertEuler(HalfPi, 0, HalfPi, q.ToEuler());
        }

        [Fact]
        public void ToString_IsInvariantAndRoundTrips()
        {
            var q = new Quaterniond(0.5, -0.5, 0.5, -0.5);
            Assert.Equal("0.5 -0.5 0.5 -0.5", q.ToString());
            Assert.Equal(q, Quaterniond.Parse(q.ToString()));
        }

        [Fact]
        public void ToString_WritesNegativeZeroAsZero()
        {
            Assert.Equal("1 0 0 0", new Quaterniond(1, -0.0, 0.0, -0.0).ToString());
        }

        [Theory]
        [InlineData("1 0 0 0", 1, 0, 0, 0)]
        [InlineData("  0.5\t-0.5\n0.5   -0.5 ", 0.5, -0.5, 0.5, -0.5)]
        [InlineData("1e-3 2E2 -3.5 +4", 0.001, 200, -3.5, 4)]
        public void Parse_ReadsFourNumbersSeparatedByWhiteSpace(string text, double w, double x, double y, double z)
        {
            Assert.Equal(new Quaterniond(w, x, y, z), Quaterniond.Parse(text));
        }

        [Theory]
        [InlineData("")]
        [InlineData("1 0 0")]
        [InlineData("a b c d")]
        public void Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Quaterniond.Parse(text));
        }
    }
}
