// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Quaterniond products, rotation of vectors, inverse, normalization, equality and text.
// (Euler conversion is in QuaternionEulerTests.) Expected values follow gz-math Quaternion_TEST.cc.

using System;
using System.Collections.Generic;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class QuaternionTests
    {
        private const double Pi = MathTestHelpers.Pi;
        private const double HalfPi = MathTestHelpers.HalfPi;

        private static Quaterniond AxisAngle(Vector3d axis, double angle)
        {
            var a = axis.Normalized();
            double s = System.Math.Sin(angle / 2);
            return new Quaterniond(System.Math.Cos(angle / 2), a.X * s, a.Y * s, a.Z * s);
        }

        private static Quaterniond Random(Random rng)
        {
            var q = new Quaterniond(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5);
            return q.Normalized();
        }

        // ---- Construction --------------------------------------------------------------------------------

        [Fact]
        public void Identity_And_Constructor()
        {
            Assert.Equal(new Quaterniond(1, 0, 0, 0), Quaterniond.Identity);
            var q = new Quaterniond(0.1, 0.2, 0.3, 0.4);
            Assert.Equal((0.1, 0.2, 0.3, 0.4), (q.W, q.X, q.Y, q.Z));
            q.W = 1;
            q.X = 2;
            q.Y = 3;
            q.Z = 4;
            Assert.Equal(new Quaterniond(1, 2, 3, 4), q);
        }

        [Theory]
        [InlineData(0.0, 0.0, 0.0)]
        [InlineData(0.5, 0.0, 0.0)]
        [InlineData(0.0, 0.5, 0.0)]
        [InlineData(0.0, 0.0, 0.5)]
        [InlineData(-1.2, 0.0, 0.0)]
        [InlineData(0.0, -1.2, 0.0)]
        [InlineData(0.0, 0.0, -1.2)]
        public void FromEuler_SingleAxis_MatchesAxisAngle(double roll, double pitch, double yaw)
        {
            var q = Quaterniond.FromEuler(roll, pitch, yaw);
            var expected = roll != 0 ? AxisAngle(Vector3d.UnitX, roll)
                : pitch != 0 ? AxisAngle(Vector3d.UnitY, pitch)
                : yaw != 0 ? AxisAngle(Vector3d.UnitZ, yaw)
                : Quaterniond.Identity;
            MathTestHelpers.AssertQuaternion(expected.W, expected.X, expected.Y, expected.Z, q, 1e-15);
        }

        [Fact]
        public void FromEuler_ThreeAxes_IsYawTimesPitchTimesRoll()
        {
            // gz-math: the rotations are applied about fixed axes, roll first then pitch then yaw (R = Rz Ry Rx).
            var rng = new Random(2);
            for (int i = 0; i < 50; i++)
            {
                double r = rng.NextDouble() * 4 - 2, p = rng.NextDouble() * 3 - 1.5, y = rng.NextDouble() * 4 - 2;
                var composed = AxisAngle(Vector3d.UnitZ, y) * AxisAngle(Vector3d.UnitY, p) * AxisAngle(Vector3d.UnitX, r);
                var q = Quaterniond.FromEuler(r, p, y);
                MathTestHelpers.AssertQuaternion(composed.W, composed.X, composed.Y, composed.Z, q, 1e-14);
            }
        }

        [Fact]
        public void FromEuler_KnownValues()
        {
            // gz-math Quaternion_TEST: Quaterniond(0, 0, pi/2) -> (cos(pi/4), 0, 0, sin(pi/4)).
            double c = System.Math.Sqrt(0.5);
            MathTestHelpers.AssertQuaternion(c, 0, 0, c, Quaterniond.FromEuler(0, 0, HalfPi), 1e-15);
            MathTestHelpers.AssertQuaternion(c, c, 0, 0, Quaterniond.FromEuler(HalfPi, 0, 0), 1e-15);
            MathTestHelpers.AssertQuaternion(c, 0, c, 0, Quaterniond.FromEuler(0, HalfPi, 0), 1e-15);
            MathTestHelpers.AssertQuaternion(0, 0, 0, 1, Quaterniond.FromEuler(0, 0, Pi), 1e-15);
            MathTestHelpers.AssertQuaternion(-1, 0, 0, 0, Quaterniond.FromEuler(0, 0, 2 * Pi), 1e-15);
        }

        // ---- Multiplication ------------------------------------------------------------------------------

        [Fact]
        public void Product_OfUnitAxesFollowsHamiltonRules()
        {
            var i = new Quaterniond(0, 1, 0, 0);
            var j = new Quaterniond(0, 0, 1, 0);
            var k = new Quaterniond(0, 0, 0, 1);
            var minusOne = new Quaterniond(-1, 0, 0, 0);
            Assert.Equal(k, i * j);
            Assert.Equal(i, j * k);
            Assert.Equal(j, k * i);
            Assert.Equal(new Quaterniond(0, 0, 0, -1), j * i);
            Assert.Equal(new Quaterniond(0, -1, 0, 0), k * j);
            Assert.Equal(new Quaterniond(0, 0, -1, 0), i * k);
            Assert.Equal(minusOne, i * i);
            Assert.Equal(minusOne, j * j);
            Assert.Equal(minusOne, k * k);
            Assert.Equal(minusOne, i * j * k);
        }

        [Fact]
        public void Product_KnownValue()
        {
            var p = new Quaterniond(1, 2, 3, 4) * new Quaterniond(5, 6, 7, 8);
            Assert.Equal(new Quaterniond(-60, 12, 30, 24), p);
        }

        [Fact]
        public void Product_WithIdentity_ChangesNothing()
        {
            var q = new Quaterniond(0.1, -0.2, 0.3, -0.4);
            Assert.Equal(q, q * Quaterniond.Identity);
            Assert.Equal(q, Quaterniond.Identity * q);
            Assert.Equal(Quaterniond.Identity, Quaterniond.Identity * Quaterniond.Identity);
        }

        [Fact]
        public void Product_IsNotCommutative()
        {
            var yaw = Quaterniond.FromEuler(0, 0, HalfPi);
            var roll = Quaterniond.FromEuler(HalfPi, 0, 0);
            var a = yaw * roll;
            var b = roll * yaw;
            Assert.NotEqual(a, b);
            // a applies the roll first: x -> x -> y, y -> z -> z.
            MathTestHelpers.AssertVector(0, 1, 0, a.RotateVector(Vector3d.UnitX));
            MathTestHelpers.AssertVector(0, 0, 1, a.RotateVector(Vector3d.UnitY));
            // b applies the yaw first: x -> y -> z, y -> -x -> -x.
            MathTestHelpers.AssertVector(0, 0, 1, b.RotateVector(Vector3d.UnitX));
            MathTestHelpers.AssertVector(-1, 0, 0, b.RotateVector(Vector3d.UnitY));
        }

        [Fact]
        public void Product_IsAssociative()
        {
            var rng = new Random(3);
            for (int i = 0; i < 100; i++)
            {
                Quaterniond a = Random(rng), b = Random(rng), c = Random(rng);
                var l = (a * b) * c;
                var r = a * (b * c);
                MathTestHelpers.AssertQuaternion(l.W, l.X, l.Y, l.Z, r, 1e-14);
            }
        }

        [Fact]
        public void Product_OfUnitQuaternions_IsAUnitQuaternion()
        {
            var rng = new Random(4);
            for (int i = 0; i < 100; i++)
                Assert.Equal(1.0, (Random(rng) * Random(rng)).Length(), 14);
        }

        [Fact]
        public void Product_ScalesLengthsMultiplicatively()
        {
            var a = new Quaterniond(1, 2, 3, 4);
            var b = new Quaterniond(-2, 0.5, 1, 7);
            Assert.Equal(a.Length() * b.Length(), (a * b).Length(), 12);
        }

        [Fact]
        public void Product_WithZeroQuaternion_IsZero()
        {
            var zero = new Quaterniond(0, 0, 0, 0);
            Assert.Equal(zero, new Quaterniond(1, 2, 3, 4) * zero);
            Assert.Equal(zero, zero * new Quaterniond(1, 2, 3, 4));
        }

        // ---- RotateVector --------------------------------------------------------------------------------

        [Theory]
        // roll (about x)
        [InlineData(HalfPi, 0.0, 0.0, 0, 1, 0, 0, 0, 1)]
        [InlineData(HalfPi, 0.0, 0.0, 0, 0, 1, 0, -1, 0)]
        [InlineData(-HalfPi, 0.0, 0.0, 0, 1, 0, 0, 0, -1)]
        [InlineData(Pi, 0.0, 0.0, 1, 2, 3, 1, -2, -3)]
        // pitch (about y)
        [InlineData(0.0, HalfPi, 0.0, 0, 0, 1, 1, 0, 0)]
        [InlineData(0.0, HalfPi, 0.0, 1, 0, 0, 0, 0, -1)]
        [InlineData(0.0, -HalfPi, 0.0, 1, 0, 0, 0, 0, 1)]
        [InlineData(0.0, Pi, 0.0, 1, 2, 3, -1, 2, -3)]
        // yaw (about z)
        [InlineData(0.0, 0.0, HalfPi, 1, 0, 0, 0, 1, 0)]
        [InlineData(0.0, 0.0, HalfPi, 0, 1, 0, -1, 0, 0)]
        [InlineData(0.0, 0.0, -HalfPi, 1, 0, 0, 0, -1, 0)]
        [InlineData(0.0, 0.0, Pi, 1, 2, 3, -1, -2, 3)]
        [InlineData(0.0, 0.0, 2 * Pi, 1, 2, 3, 1, 2, 3)]
        [InlineData(0.0, 0.0, 0.0, 1, 2, 3, 1, 2, 3)]
        // the axis itself is fixed
        [InlineData(0.7, 0.0, 0.0, 5, 0, 0, 5, 0, 0)]
        [InlineData(0.0, 0.7, 0.0, 0, 5, 0, 0, 5, 0)]
        [InlineData(0.0, 0.0, 0.7, 0, 0, 5, 0, 0, 5)]
        public void RotateVector_AxisRotations(double roll, double pitch, double yaw,
            double x, double y, double z, double ex, double ey, double ez)
        {
            var q = Quaterniond.FromEuler(roll, pitch, yaw);
            MathTestHelpers.AssertVector(ex, ey, ez, q.RotateVector(new Vector3d(x, y, z)), 1e-14);
        }

        [Fact]
        public void RotateVector_ComposedRotation_EqualsSequentialRotations()
        {
            var rng = new Random(6);
            for (int i = 0; i < 100; i++)
            {
                Quaterniond a = Random(rng), b = Random(rng);
                var v = new Vector3d(rng.NextDouble() * 4 - 2, rng.NextDouble() * 4 - 2, rng.NextDouble() * 4 - 2);
                var sequential = a.RotateVector(b.RotateVector(v));
                var composed = (a * b).RotateVector(v);
                MathTestHelpers.AssertVector(sequential.X, sequential.Y, sequential.Z, composed, 1e-13);
            }
        }

        [Fact]
        public void RotateVector_PreservesLengthsAndAngles()
        {
            var rng = new Random(7);
            for (int i = 0; i < 100; i++)
            {
                var q = Random(rng);
                var a = new Vector3d(rng.NextDouble(), rng.NextDouble(), rng.NextDouble());
                var b = new Vector3d(rng.NextDouble(), rng.NextDouble(), rng.NextDouble());
                Assert.Equal(a.Length(), q.RotateVector(a).Length(), 13);
                Assert.Equal(a.Dot(b), q.RotateVector(a).Dot(q.RotateVector(b)), 13);
                // handedness: R(a x b) = R(a) x R(b)
                var lhs = q.RotateVector(a.Cross(b));
                var rhs = q.RotateVector(a).Cross(q.RotateVector(b));
                MathTestHelpers.AssertVector(lhs.X, lhs.Y, lhs.Z, rhs, 1e-13);
            }
        }

        [Fact]
        public void RotateVector_WithTheInverse_RestoresTheVector()
        {
            var rng = new Random(8);
            for (int i = 0; i < 100; i++)
            {
                var q = Random(rng);
                var v = new Vector3d(rng.NextDouble(), rng.NextDouble(), rng.NextDouble());
                var back = q.Inverse().RotateVector(q.RotateVector(v));
                MathTestHelpers.AssertVector(v.X, v.Y, v.Z, back, 1e-13);
            }
        }

        [Fact]
        public void RotateVector_OfTheZeroVector_IsZero()
        {
            Assert.Equal(Vector3d.Zero, Quaterniond.FromEuler(0.3, 0.2, 0.1).RotateVector(Vector3d.Zero));
        }

        [Theory]
        [InlineData(2.0)]
        [InlineData(0.1)]
        [InlineData(1e-3)]
        [InlineData(1e6)]
        [InlineData(-3.0)]
        public void RotateVector_WithANonUnitQuaternion_OnlyRotates(double scale)
        {
            // gz-math computes q * v * q^-1 with the true inverse, so the length of q does not matter.
            var unit = Quaterniond.FromEuler(0.4, -0.3, 1.2);
            var scaled = new Quaterniond(unit.W * scale, unit.X * scale, unit.Y * scale, unit.Z * scale);
            var v = new Vector3d(1, -2, 3);
            var expected = unit.RotateVector(v);
            MathTestHelpers.AssertVector(expected.X, expected.Y, expected.Z, scaled.RotateVector(v), 1e-9);
        }

        [Fact]
        public void RotateVector_WithTheZeroQuaternion_ReturnsTheVector()
        {
            var v = new Vector3d(1, 2, 3);
            Assert.Equal(v, new Quaterniond(0, 0, 0, 0).RotateVector(v));
            Assert.Equal(v, default(Quaterniond).RotateVector(v));
        }

        [Fact]
        public void RotateVector_WithAPureScalarQuaternion_ReturnsTheVector()
        {
            var v = new Vector3d(1, 2, 3);
            Assert.Equal(v, new Quaterniond(5, 0, 0, 0).RotateVector(v));
            Assert.Equal(v, new Quaterniond(-1, 0, 0, 0).RotateVector(v));
        }

        // ---- Inverse -------------------------------------------------------------------------------------

        [Fact]
        public void Inverse_OfAUnitQuaternion_IsTheConjugate()
        {
            var q = Quaterniond.FromEuler(0.3, 0.2, 0.1);
            var inv = q.Inverse();
            MathTestHelpers.AssertQuaternion(q.W, -q.X, -q.Y, -q.Z, inv, 1e-15);
        }

        [Fact]
        public void Inverse_OfANonUnitQuaternion_IsConjugateOverSquaredLength()
        {
            var inv = new Quaterniond(1, 2, 3, 4).Inverse();
            MathTestHelpers.AssertQuaternion(1.0 / 30, -2.0 / 30, -3.0 / 30, -4.0 / 30, inv, 1e-16);
        }

        [Theory]
        [InlineData(1, 2, 3, 4)]
        [InlineData(0.1, 0.0, 0.0, 0.0)]
        [InlineData(0, 0, 0, 5)]
        [InlineData(-3, 1, -1, 2)]
        [InlineData(100, -200, 300, -400)]
        public void Inverse_TimesTheQuaternion_IsTheIdentity(double w, double x, double y, double z)
        {
            var q = new Quaterniond(w, x, y, z);
            MathTestHelpers.AssertQuaternion(1, 0, 0, 0, q * q.Inverse(), 1e-14);
            MathTestHelpers.AssertQuaternion(1, 0, 0, 0, q.Inverse() * q, 1e-14);
        }

        [Fact]
        public void Inverse_OfIdentity_IsIdentity()
        {
            Assert.Equal(Quaterniond.Identity, Quaterniond.Identity.Inverse());
        }

        [Fact]
        public void Inverse_OfTheZeroQuaternion_IsTheIdentity()
        {
            Assert.Equal(Quaterniond.Identity, new Quaterniond(0, 0, 0, 0).Inverse());
            Assert.Equal(Quaterniond.Identity, default(Quaterniond).Inverse());
        }

        [Fact]
        public void Inverse_OfTheInverse_IsTheQuaternion()
        {
            var q = new Quaterniond(1, -2, 0.5, 3);
            MathTestHelpers.AssertQuaternion(q.W, q.X, q.Y, q.Z, q.Inverse().Inverse(), 1e-14);
        }

        // ---- Length / Normalized -------------------------------------------------------------------------

        [Theory]
        [InlineData(1, 0, 0, 0, 1.0)]
        [InlineData(1, 2, 3, 4, 5.477225575051661)]
        [InlineData(0, 0, 0, 0, 0.0)]
        [InlineData(0, 3, 4, 0, 5.0)]
        [InlineData(-1, -1, -1, -1, 2.0)]
        public void Length(double w, double x, double y, double z, double expected)
        {
            Assert.Equal(expected, new Quaterniond(w, x, y, z).Length(), 14);
        }

        [Fact]
        public void Normalized_ScalesToUnitLength()
        {
            var n = new Quaterniond(1, 2, 3, 4).Normalized();
            Assert.Equal(1.0, n.Length(), 15);
            double l = System.Math.Sqrt(30);
            MathTestHelpers.AssertQuaternion(1 / l, 2 / l, 3 / l, 4 / l, n, 1e-16);
            Assert.Equal(Quaterniond.Identity, new Quaterniond(7, 0, 0, 0).Normalized());
            Assert.Equal(new Quaterniond(-1, 0, 0, 0), new Quaterniond(-0.5, 0, 0, 0).Normalized());
        }

        [Fact]
        public void Normalized_OfAUnitQuaternion_IsTheSame()
        {
            var q = Quaterniond.FromEuler(0.2, 0.3, 0.4);
            MathTestHelpers.AssertQuaternion(q.W, q.X, q.Y, q.Z, q.Normalized(), 1e-15);
        }

        [Fact]
        public void Normalized_OfTheZeroQuaternion_IsTheIdentity()
        {
            Assert.Equal(Quaterniond.Identity, new Quaterniond(0, 0, 0, 0).Normalized());
            Assert.Equal(Quaterniond.Identity, new Quaterniond(-0.0, -0.0, -0.0, -0.0).Normalized());
        }

        [Fact]
        public void Normalized_OfNaN_IsTheIdentity()
        {
            // Sharp's `len > 0` is false for NaN; gz-math would propagate NaN.
            Assert.Equal(Quaterniond.Identity, new Quaterniond(double.NaN, 0, 0, 0).Normalized());
        }

        // ---- Equality ------------------------------------------------------------------------------------

        [Fact]
        public void Equality_IsExactComponentwise()
        {
            var q = new Quaterniond(0.5, 0.5, 0.5, 0.5);
            Assert.True(q == new Quaterniond(0.5, 0.5, 0.5, 0.5));
            Assert.False(q != new Quaterniond(0.5, 0.5, 0.5, 0.5));
            Assert.True(q != new Quaterniond(0.6, 0.5, 0.5, 0.5));
            Assert.True(q != new Quaterniond(0.5, 0.6, 0.5, 0.5));
            Assert.True(q != new Quaterniond(0.5, 0.5, 0.6, 0.5));
            Assert.True(q != new Quaterniond(0.5, 0.5, 0.5, 0.6));
            Assert.True(q.Equals(new Quaterniond(0.5, 0.5, 0.5, 0.5)));
            Assert.True(q.Equals((object)new Quaterniond(0.5, 0.5, 0.5, 0.5)));
            Assert.False(q.Equals((object)"0.5 0.5 0.5 0.5"));
            Assert.False(q.Equals(null));
            // gz-math's operator== is tolerant (1e-3 per component); sharp is exact.
            Assert.False(q == new Quaterniond(0.5005, 0.5, 0.5, 0.5));
        }

        [Fact]
        public void Equality_OfQAndMinusQ_IsFalse()
        {
            // q and -q are the same rotation. gz-math's operator== compares components, so it says "not equal" as
            // well; sharp matches that (rotation-equality needs the sign normalized by the caller).
            var q = Quaterniond.FromEuler(0.1, 0.2, 0.3);
            var neg = new Quaterniond(-q.W, -q.X, -q.Y, -q.Z);
            Assert.False(q == neg);
            Assert.True(q != neg);
            Assert.NotEqual(q.GetHashCode(), neg.GetHashCode());
            Assert.Equal(q.RotateVector(Vector3d.One), neg.RotateVector(Vector3d.One));
            Assert.Equal(q.ToEuler(), neg.ToEuler());
        }

        [Fact]
        public void Equality_OfNaN_IsFalse()
        {
            var n = new Quaterniond(double.NaN, 0, 0, 0);
            var m = n;
            Assert.False(n == m);
        }

        [Fact]
        public void Hash_IsConsistentWithEquality_IncludingNegativeZero()
        {
            var a = new Quaterniond(1, 0, 0, 0);
            var b = new Quaterniond(1, -0.0, -0.0, -0.0);
            Assert.True(a == b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            var set = new HashSet<Quaterniond> { a, b, Quaterniond.FromEuler(0, 0, 1) };
            Assert.Equal(2, set.Count);
        }

        // ---- Text ----------------------------------------------------------------------------------------

        [Theory]
        [InlineData(1, 0, 0, 0, "1 0 0 0")]
        [InlineData(0.5, -0.5, 0.5, -0.5, "0.5 -0.5 0.5 -0.5")]
        [InlineData(0.1, 0.2, 0.3, 0.4, "0.1 0.2 0.3 0.4")]
        [InlineData(1e-6, 1e21, -1e-300, 123456789012345678, "1E-06 1E+21 -1E-300 1.2345678901234568E+17")]
        public void ToString_IsShortestRoundTrip(double w, double x, double y, double z, string expected)
        {
            Assert.Equal(expected, new Quaterniond(w, x, y, z).ToString());
        }

        [Fact]
        public void ToString_ThenParse_RoundTripsBitExactly()
        {
            var rng = new Random(10);
            for (int i = 0; i < 200; i++)
            {
                var q = new Quaterniond(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5).Normalized();
                var back = Quaterniond.Parse(q.ToString());
                Assert.Equal(BitConverter.DoubleToInt64Bits(q.W), BitConverter.DoubleToInt64Bits(back.W));
                Assert.Equal(BitConverter.DoubleToInt64Bits(q.X), BitConverter.DoubleToInt64Bits(back.X));
                Assert.Equal(BitConverter.DoubleToInt64Bits(q.Y), BitConverter.DoubleToInt64Bits(back.Y));
                Assert.Equal(BitConverter.DoubleToInt64Bits(q.Z), BitConverter.DoubleToInt64Bits(back.Z));
            }
        }

        [Theory]
        [InlineData("1 2 3 4", 1, 2, 3, 4)]
        [InlineData("1\t2\n3\r\n4", 1, 2, 3, 4)]
        [InlineData("   1    2   3   4   ", 1, 2, 3, 4)]
        [InlineData("1e0 2E0 3e+0 4e-0", 1, 2, 3, 4)]
        [InlineData("1.5e-3 -2.5E+3 .5 -.5", 0.0015, -2500, 0.5, -0.5)]
        [InlineData("1 2 3 4 5 6", 1, 2, 3, 4)]
        public void Parse_TokenForms(string text, double w, double x, double y, double z)
        {
            Assert.Equal(new Quaterniond(w, x, y, z), Quaterniond.Parse(text));
        }

        [Theory]
        [InlineData("1 2 3")]
        [InlineData("1")]
        [InlineData("   ")]
        [InlineData("1 2 3 four")]
        [InlineData("1,5 2 3 4")]
        [InlineData("1,000 2 3 4")]
        [InlineData("0x1 2 3 4")]
        [InlineData("1;2;3;4")]
        public void Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Quaterniond.Parse(text));
        }

        [Fact]
        public void Parse_OutOfRangeIsInfinity_AndWordsAreAccepted()
        {
            var q = Quaterniond.Parse("1e400 -1e400 inf -inf");
            Assert.True(double.IsPositiveInfinity(q.W));
            Assert.True(double.IsNegativeInfinity(q.X));
            Assert.True(double.IsPositiveInfinity(q.Y));
            Assert.True(double.IsNegativeInfinity(q.Z));
            Assert.True(double.IsNaN(Quaterniond.Parse("nan 0 0 0").W));
        }

        [Fact]
        public void Parse_KeepsNegativeZero_ButPrintsZero()
        {
            var q = Quaterniond.Parse("-0 0 0 0");
            Assert.True(double.IsNegative(q.W));
            Assert.Equal("0 0 0 0", q.ToString());
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        [InlineData("fr-FR")]
        public void ParseAndToString_AreCultureIndependent(string culture)
        {
            MathTestHelpers.WithCulture(culture, () =>
            {
                var q = Quaterniond.Parse("0.5 -0.25 1000.5 1e-3");
                Assert.Equal(new Quaterniond(0.5, -0.25, 1000.5, 0.001), q);
                Assert.Equal("0.5 -0.25 1000.5 0.001", q.ToString());
                Assert.Throws<FormatException>(() => Quaterniond.Parse("0,5 0 0 0"));
            });
        }
    }
}
