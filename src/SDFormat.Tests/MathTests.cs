// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Pose3d composition, Color, Angle, Temperature, SdfTime and the other small types of Runtime/Math/MathTypes.cs.
// Expected values follow gz-math (Pose_TEST.cc, Color_TEST.cc, Angle_TEST.cc, Temperature_TEST.cc).

using System;
using System.Globalization;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    internal static class MathTestHelpers
    {
        public const double Pi = System.Math.PI;
        public const double HalfPi = System.Math.PI / 2;

        public static void WithCulture(string name, Action action)
        {
            var saved = CultureInfo.CurrentCulture;
            var savedUi = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(name);
                CultureInfo.CurrentUICulture = new CultureInfo(name);
                action();
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
                CultureInfo.CurrentUICulture = savedUi;
            }
        }

        public static void AssertVector(double x, double y, double z, Vector3d actual, double tolerance = 1e-12)
        {
            Assert.True(
                System.Math.Abs(x - actual.X) <= tolerance && System.Math.Abs(y - actual.Y) <= tolerance &&
                System.Math.Abs(z - actual.Z) <= tolerance,
                $"expected ({x:R}, {y:R}, {z:R}) +-{tolerance}, got ({actual.X:R}, {actual.Y:R}, {actual.Z:R})");
        }

        public static void AssertQuaternion(double w, double x, double y, double z, Quaterniond actual, double tolerance = 1e-12)
        {
            Assert.True(
                System.Math.Abs(w - actual.W) <= tolerance && System.Math.Abs(x - actual.X) <= tolerance &&
                System.Math.Abs(y - actual.Y) <= tolerance && System.Math.Abs(z - actual.Z) <= tolerance,
                $"expected ({w:R}, {x:R}, {y:R}, {z:R}) +-{tolerance}, got ({actual.W:R}, {actual.X:R}, {actual.Y:R}, {actual.Z:R})");
        }

        public static void AssertPose(Pose3d expected, Pose3d actual, double tolerance = 1e-12)
        {
            AssertVector(expected.Position.X, expected.Position.Y, expected.Position.Z, actual.Position, tolerance);
            // q and -q are the same rotation.
            var d = expected.Rotation * actual.Rotation.Inverse();
            Assert.True(System.Math.Abs(System.Math.Abs(d.W) - 1.0) <= tolerance,
                $"rotations differ: {expected.Rotation} vs {actual.Rotation}");
        }
    }

    public class MathPoseTests
    {
        private const double Pi = MathTestHelpers.Pi;
        private const double HalfPi = MathTestHelpers.HalfPi;

        private static Pose3d RandomPose(Random rng) => new Pose3d(
            rng.NextDouble() * 20 - 10, rng.NextDouble() * 20 - 10, rng.NextDouble() * 20 - 10,
            rng.NextDouble() * 2 * Pi - Pi, rng.NextDouble() * Pi - HalfPi, rng.NextDouble() * 2 * Pi - Pi);

        [Fact]
        public void Composition_OfYawedPoseAndTranslation_GivesGzMathValues()
        {
            // gz-math Pose_TEST "Pose3d pose1(1,2,3, 0,0,pi/2) * Pose3d(1,0,0)": x axis maps to the world y axis.
            var a = new Pose3d(1, 2, 3, 0, 0, HalfPi);
            var b = new Pose3d(1, 0, 0, 0, 0, 0);
            var c = a * b;
            MathTestHelpers.AssertVector(1, 3, 3, c.Position);
            Assert.Equal(HalfPi, c.Euler.Z, 12);
        }

        [Fact]
        public void Composition_IsNotCommutative()
        {
            var a = new Pose3d(1, 0, 0, 0, 0, HalfPi);
            var b = new Pose3d(0, 2, 0, 0, 0, 0);
            MathTestHelpers.AssertVector(-1, 0, 0, (a * b).Position);
            MathTestHelpers.AssertVector(1, 2, 0, (b * a).Position);
        }

        [Fact]
        public void Composition_WithRollAndPitch_RotatesTheTranslation()
        {
            var a = new Pose3d(0, 0, 0, HalfPi, 0, 0);          // roll 90: y -> z
            var b = new Pose3d(0, 1, 0, 0, 0, 0);
            MathTestHelpers.AssertVector(0, 0, 1, (a * b).Position);
            var c = new Pose3d(0, 0, 0, 0, HalfPi, 0);          // pitch 90: z -> x
            MathTestHelpers.AssertVector(1, 0, 0, (c * new Pose3d(0, 0, 1, 0, 0, 0)).Position);
        }

        [Fact]
        public void Composition_AppliesToPointsLikeSequentialTransforms()
        {
            var rng = new Random(11);
            for (int i = 0; i < 100; i++)
            {
                var a = RandomPose(rng);
                var b = RandomPose(rng);
                var p = new Vector3d(rng.NextDouble(), rng.NextDouble(), rng.NextDouble());
                var viaB = b.Position + b.Rotation.RotateVector(p);
                var sequential = a.Position + a.Rotation.RotateVector(viaB);
                var composed = a * b;
                var direct = composed.Position + composed.Rotation.RotateVector(p);
                MathTestHelpers.AssertVector(sequential.X, sequential.Y, sequential.Z, direct, 1e-10);
            }
        }

        [Fact]
        public void Composition_IsAssociative_ForRandomPoses()
        {
            var rng = new Random(12);
            for (int i = 0; i < 100; i++)
            {
                var a = RandomPose(rng);
                var b = RandomPose(rng);
                var c = RandomPose(rng);
                MathTestHelpers.AssertPose((a * b) * c, a * (b * c), 1e-10);
            }
        }

        [Fact]
        public void Composition_WithTheInverse_IsTheIdentity_ForRandomPoses()
        {
            var rng = new Random(13);
            for (int i = 0; i < 100; i++)
            {
                var a = RandomPose(rng);
                MathTestHelpers.AssertPose(Pose3d.Zero, a * a.Inverse(), 1e-10);
                MathTestHelpers.AssertPose(Pose3d.Zero, a.Inverse() * a, 1e-10);
                MathTestHelpers.AssertPose(a, a.Inverse().Inverse(), 1e-10);
            }
        }

        [Fact]
        public void Inverse_OfATranslatedAndRotatedPose_MatchesTheClosedForm()
        {
            // pose (1, 2, 3) yawed by 90 degrees: inverse rotates by -90 and the translation by that.
            var inv = new Pose3d(1, 2, 3, 0, 0, HalfPi).Inverse();
            MathTestHelpers.AssertVector(-2, 1, -3, inv.Position);
            Assert.Equal(-HalfPi, inv.Euler.Z, 12);
        }

        [Fact]
        public void Inverse_MapsTheWorldPointOfAFrameBackToItsLocalPoint()
        {
            var pose = new Pose3d(5, -1, 2, 0.2, -0.4, 1.1);
            var local = new Vector3d(0.3, 0.2, -0.7);
            var world = pose.Position + pose.Rotation.RotateVector(local);
            var back = pose.Inverse();
            var recovered = back.Position + back.Rotation.RotateVector(world);
            MathTestHelpers.AssertVector(local.X, local.Y, local.Z, recovered, 1e-12);
        }

        [Fact]
        public void Inverse_WithANonUnitRotation_StillRotatesOnly()
        {
            var q = Quaterniond.FromEuler(0.1, 0.2, 0.3);
            var scaled = new Quaterniond(q.W * 3, q.X * 3, q.Y * 3, q.Z * 3);
            var unit = new Pose3d(new Vector3d(1, 2, 3), q).Inverse();
            var nonUnit = new Pose3d(new Vector3d(1, 2, 3), scaled).Inverse();
            MathTestHelpers.AssertVector(unit.Position.X, unit.Position.Y, unit.Position.Z, nonUnit.Position, 1e-12);
        }

        [Fact]
        public void Composition_WithANonUnitRotation_StillRotatesOnly()
        {
            var q = Quaterniond.FromEuler(0.1, 0.2, 0.3);
            var scaled = new Quaterniond(q.W * 0.25, q.X * 0.25, q.Y * 0.25, q.Z * 0.25);
            var b = new Pose3d(1, 2, 3, 0, 0, 0);
            var unit = new Pose3d(Vector3d.Zero, q) * b;
            var nonUnit = new Pose3d(Vector3d.Zero, scaled) * b;
            MathTestHelpers.AssertVector(unit.Position.X, unit.Position.Y, unit.Position.Z, nonUnit.Position, 1e-12);
        }

        [Fact]
        public void TransformingThePoints_OfAnAxisAlignedBoxByTheZeroPose_ChangesNothing()
        {
            var p = new Vector3d(1.5, -2.5, 3.5);
            var q = Pose3d.Zero.Position + Pose3d.Zero.Rotation.RotateVector(p);
            Assert.Equal(p, q);
        }

        [Fact]
        public void Equality_IsExactOnPositionAndQuaternion()
        {
            var a = new Pose3d(1, 2, 3, 0.1, 0.2, 0.3);
            var b = new Pose3d(1, 2, 3, 0.1, 0.2, 0.3);
            Assert.True(a == b);
            Assert.False(a != b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.True(a.Equals((object)b));
            Assert.False(a.Equals("pose"));
            // gz-math compares with a tolerance (1e-3 position, 1e-6 rotation); sharp is exact.
            Assert.False(a == new Pose3d(1, 2, 3 + 1e-9, 0.1, 0.2, 0.3));
            Assert.False(a == new Pose3d(1, 2, 3, 0.1, 0.2, 0.3 + 1e-9));
        }

        [Fact]
        public void Equality_OfAQuaternionAndItsNegative_IsFalse()
        {
            // Same rotation, but gz-math compares components too (Quaternion::operator==), so they differ there as well.
            var q = Quaterniond.FromEuler(0.1, 0.2, 0.3);
            var neg = new Quaterniond(-q.W, -q.X, -q.Y, -q.Z);
            Assert.False(new Pose3d(Vector3d.Zero, q) == new Pose3d(Vector3d.Zero, neg));
        }

        [Fact]
        public void Hash_TreatsNegativeZeroLikeZero()
        {
            var a = new Pose3d(new Vector3d(0, 0, 0), new Quaterniond(1, 0, 0, 0));
            var b = new Pose3d(new Vector3d(-0.0, -0.0, -0.0), new Quaterniond(1, -0.0, -0.0, -0.0));
            Assert.True(a == b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
        }

        // ---- Color ---------------------------------------------------------------------------------------

        [Fact]
        public void Color_Constants()
        {
            Assert.Equal(new Color(1, 1, 1, 1), Color.White);
            Assert.Equal(new Color(0, 0, 0, 1), Color.Black);
        }

        [Fact]
        public void Color_ConstructorDefaultsAlphaToOne()
        {
            var c = new Color(0.1f, 0.2f, 0.3f);
            Assert.Equal(1f, c.A);
            Assert.Equal(0.1f, c.R);
            Assert.Equal(0.2f, c.G);
            Assert.Equal(0.3f, c.B);
        }

        [Fact]
        public void Color_PropertiesAreSettable()
        {
            var c = new Color { R = 0.5f, G = 0.25f, B = 0.125f, A = 0.75f };
            Assert.Equal("0.5 0.25 0.125 0.75", c.ToString());
        }

        [Theory]
        [InlineData("0.1 0.2 0.3 0.4", 0.1f, 0.2f, 0.3f, 0.4f)]
        [InlineData("0.1 0.2 0.3", 0.1f, 0.2f, 0.3f, 1f)]
        [InlineData("  1 0 0 \t 0.5  ", 1f, 0f, 0f, 0.5f)]
        [InlineData("1\n0\r\n0\n1", 1f, 0f, 0f, 1f)]
        [InlineData("1e-1 2E-1 +3e-1 4e-1", 0.1f, 0.2f, 0.3f, 0.4f)]
        [InlineData("0.1 0.2 0.3 0.4 0.5", 0.1f, 0.2f, 0.3f, 0.4f)]
        public void Color_Parse_AcceptsThreeToFourOrMoreComponents(string text, float r, float g, float b, float a)
        {
            Assert.Equal(new Color(r, g, b, a), Color.Parse(text));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("1")]
        [InlineData("1 0")]
        [InlineData("a b c")]
        [InlineData("1 0 x")]
        [InlineData("1 0 0 y")]
        [InlineData("1,5 0 0")]
        [InlineData("0x1 0 0")]
        public void Color_Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Color.Parse(text));
        }

        [Fact]
        public void Color_Parse_DoesNotClampOutOfRangeValues()
        {
            // Divergence from gz-math, whose Color::Set clamps to [0, 1]; sharp keeps what the file says.
            var c = Color.Parse("2 -1 0.5 3");
            Assert.Equal(new Color(2f, -1f, 0.5f, 3f), c);
        }

        [Fact]
        public void Color_Parse_ThousandsSeparatorsAreNotAccepted()
        {
            Assert.Throws<FormatException>(() => Color.Parse("1,000 0 0"));
        }

        [Fact]
        public void Color_Parse_OverflowIsInfinityAndInfWordsAreAccepted()
        {
            var c = Color.Parse("1e50 -1e50 inf -inf");
            Assert.True(float.IsPositiveInfinity(c.R));
            Assert.True(float.IsNegativeInfinity(c.G));
            Assert.True(float.IsPositiveInfinity(c.B));
            Assert.True(float.IsNegativeInfinity(c.A));
            Assert.True(float.IsNaN(Color.Parse("nan 0 0").R));
        }

        [Fact]
        public void Color_Parse_KeepsTheSignOfNegativeZero()
        {
            var c = Color.Parse("-0 0 0");
            Assert.True(float.IsNegative(c.R));
            Assert.False(float.IsNegative(c.G));
            Assert.Equal("0 0 0 1", c.ToString());
        }

        [Fact]
        public void Color_Parse_ReadsTheNearestFloat_NotAFloatRoundedTwice()
        {
            // 1.00000005960464477539 is the midpoint between 1 and the next float; the text is just above it.
            Assert.Equal(1.0000001f, Color.Parse("1.0000000596046449 0 0").R);
            Assert.Equal(1f, Color.Parse("1.0000000596046447 0 0").R);
        }

        [Theory]
        [InlineData(0.1f, "0.1")]
        [InlineData(0.2f, "0.2")]
        [InlineData(1f / 3f, "0.33333334")]
        [InlineData(2.7182817f, "2.7182817")]
        [InlineData(0.75f, "0.75")]
        [InlineData(1e-6f, "1E-06")]
        [InlineData(100f, "100")]
        [InlineData(-0.5f, "-0.5")]
        public void Color_ToString_FormatsComponentsAsShortestFloats(float value, string text)
        {
            Assert.Equal($"{text} 0 0 1", new Color(value, 0, 0, 1).ToString());
        }

        [Fact]
        public void Color_ToString_RoundTripsThroughParse()
        {
            var rng = new Random(5);
            for (int i = 0; i < 200; i++)
            {
                var c = new Color((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                Assert.Equal(c, Color.Parse(c.ToString()));
            }
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void Color_ParseAndPrint_AreCultureIndependent(string culture)
        {
            MathTestHelpers.WithCulture(culture, () =>
            {
                var c = Color.Parse("0.1 0.25 0.5 0.75");
                Assert.Equal("0.1 0.25 0.5 0.75", c.ToString());
                Assert.Throws<FormatException>(() => Color.Parse("0,1 0 0"));
            });
        }

        [Fact]
        public void Color_Equality()
        {
            var a = new Color(0.1f, 0.2f, 0.3f, 0.4f);
            var b = new Color(0.1f, 0.2f, 0.3f, 0.4f);
            Assert.True(a == b);
            Assert.False(a != b);
            Assert.True(a.Equals(b));
            Assert.True(a.Equals((object)b));
            Assert.False(a.Equals((object)"color"));
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.True(a != new Color(0.1f, 0.2f, 0.3f, 0.5f));
            Assert.True(a != new Color(0.1f, 0.2f, 0.4f, 0.4f));
            Assert.True(a != new Color(0.1f, 0.3f, 0.3f, 0.4f));
            Assert.True(a != new Color(0.2f, 0.2f, 0.3f, 0.4f));
            Assert.Equal(new Color(0, 0, 0, 0).GetHashCode(), new Color(-0f, -0f, -0f, -0f).GetHashCode());
        }

        // ---- Angle ---------------------------------------------------------------------------------------

        [Fact]
        public void Angle_Zero_And_Radians()
        {
            Assert.Equal(0.0, Angle.Zero.Radians);
            Assert.Equal(1.25, new Angle(1.25).Radians);
            Assert.Equal(Angle.Zero, default(Angle));
        }

        [Theory]
        [InlineData(0.0, 0.0)]
        [InlineData(180.0, Pi)]
        [InlineData(90.0, HalfPi)]
        [InlineData(-90.0, -HalfPi)]
        [InlineData(360.0, 2 * Pi)]
        [InlineData(45.0, Pi / 4)]
        [InlineData(1.0, Pi / 180)]
        [InlineData(720.0, 4 * Pi)]
        public void Angle_FromDegrees_ConvertsToRadians(double degrees, double radians)
        {
            Assert.Equal(radians, Angle.FromDegrees(degrees).Radians, 14);
            Assert.Equal(degrees, new Angle(radians).Degrees, 12);
        }

        [Fact]
        public void Angle_DegreesRadians_RoundTrip()
        {
            var rng = new Random(7);
            for (int i = 0; i < 100; i++)
            {
                double deg = rng.NextDouble() * 1000 - 500;
                Assert.Equal(deg, Angle.FromDegrees(deg).Degrees, 10);
            }
        }

        [Fact]
        public void Angle_DoesNotNormalize()
        {
            // gz-math Angle::Normalize() exists but sharp keeps the value as given (3 turns stay 3 turns).
            Assert.Equal(6 * Pi, new Angle(6 * Pi).Radians);
            Assert.Equal(-540.0, Angle.FromDegrees(-540).Degrees, 10);
        }

        [Fact]
        public void Angle_Arithmetic()
        {
            var a = new Angle(1.5);
            var b = new Angle(0.25);
            Assert.Equal(new Angle(1.75), a + b);
            Assert.Equal(new Angle(1.25), a - b);
            Assert.Equal(new Angle(-1.25), b - a);
        }

        [Fact]
        public void Angle_Comparison()
        {
            var a = new Angle(1.0);
            var b = new Angle(2.0);
            Assert.True(a < b);
            Assert.True(b > a);
            Assert.False(b < a);
            Assert.False(a > b);
            var same = new Angle(1.0);
            Assert.False(a < same);
            Assert.False(a > same);
            Assert.True(a == new Angle(1.0));
            Assert.True(a != b);
            Assert.True(a.CompareTo(b) < 0);
            Assert.True(b.CompareTo(a) > 0);
            Assert.Equal(0, a.CompareTo(new Angle(1.0)));
        }

        [Fact]
        public void Angle_Equality_IsExact()
        {
            // gz-math compares with a 1e-6 tolerance.
            Assert.False(new Angle(1.0) == new Angle(1.0 + 1e-9));
            Assert.True(new Angle(1.0).Equals((object)new Angle(1.0)));
            Assert.False(new Angle(1.0).Equals((object)1.0));
            Assert.Equal(new Angle(1.0).GetHashCode(), new Angle(1.0).GetHashCode());
            Assert.Equal(new Angle(0.0).GetHashCode(), new Angle(-0.0).GetHashCode());
        }

        [Fact]
        public void Angle_ToString_IsTheShortestRoundTripRadians()
        {
            Assert.Equal("1.5707963267948966", new Angle(HalfPi).ToString());
            Assert.Equal("0", new Angle(-0.0).ToString());
            Assert.Equal("0.1", new Angle(0.1).ToString());
            MathTestHelpers.WithCulture("de-DE", () => Assert.Equal("0.5", new Angle(0.5).ToString()));
        }

        // ---- Temperature ---------------------------------------------------------------------------------

        [Fact]
        public void Temperature_Kelvin_Celsius_Fahrenheit()
        {
            var t = new Temperature(300.0);
            Assert.Equal(300.0, t.Kelvin);
            Assert.Equal(26.85, t.Celsius, 10);
            Assert.Equal(80.33, t.Fahrenheit, 10);
        }

        [Theory]
        [InlineData(0.0, 273.15, 32.0)]
        [InlineData(100.0, 373.15, 212.0)]
        [InlineData(-273.15, 0.0, -459.67)]
        [InlineData(-40.0, 233.15, -40.0)]
        [InlineData(37.0, 310.15, 98.6)]
        public void Temperature_FromCelsius_MatchesKnownPoints(double celsius, double kelvin, double fahrenheit)
        {
            var t = Temperature.FromCelsius(celsius);
            Assert.Equal(kelvin, t.Kelvin, 10);
            Assert.Equal(celsius, t.Celsius, 10);
            Assert.Equal(fahrenheit, t.Fahrenheit, 10);
        }

        [Theory]
        [InlineData(32.0, 273.15)]
        [InlineData(212.0, 373.15)]
        [InlineData(-40.0, 233.15)]
        [InlineData(-459.67, 0.0)]
        public void Temperature_FromFahrenheit_MatchesKnownPoints(double fahrenheit, double kelvin)
        {
            var t = Temperature.FromFahrenheit(fahrenheit);
            Assert.Equal(kelvin, t.Kelvin, 10);
            Assert.Equal(fahrenheit, t.Fahrenheit, 10);
        }

        [Fact]
        public void Temperature_Equality_And_ToString()
        {
            var a = new Temperature(300.5);
            Assert.True(a == new Temperature(300.5));
            Assert.True(a != new Temperature(300.6));
            Assert.True(a.Equals(new Temperature(300.5)));
            Assert.True(a.Equals((object)new Temperature(300.5)));
            Assert.False(a.Equals((object)300.5));
            Assert.Equal(a.GetHashCode(), new Temperature(300.5).GetHashCode());
            Assert.Equal(new Temperature(0).GetHashCode(), new Temperature(-0.0).GetHashCode());
            Assert.Equal("300.5", a.ToString());
            Assert.Equal("0", new Temperature(-0.0).ToString());
            MathTestHelpers.WithCulture("tr-TR", () => Assert.Equal("300.5", a.ToString()));
        }

        // ---- AxisAlignedBox ------------------------------------------------------------------------------

        [Fact]
        public void AxisAlignedBox_SizeAndCenter()
        {
            var box = new AxisAlignedBox(new Vector3d(-1, -2, -3), new Vector3d(3, 2, 1));
            Assert.Equal(new Vector3d(-1, -2, -3), box.Min);
            Assert.Equal(new Vector3d(3, 2, 1), box.Max);
            Assert.Equal(new Vector3d(4, 4, 4), box.Size);
            Assert.Equal(new Vector3d(1, 0, -1), box.Center);
        }

        [Fact]
        public void AxisAlignedBox_PropertiesAreSettable_AndDefaultIsEmpty()
        {
            var box = default(AxisAlignedBox);
            Assert.Equal(Vector3d.Zero, box.Size);
            box.Min = new Vector3d(1, 1, 1);
            box.Max = new Vector3d(2, 4, 6);
            Assert.Equal(new Vector3d(1, 3, 5), box.Size);
            Assert.Equal(new Vector3d(1.5, 2.5, 3.5), box.Center);
        }

        // ---- Inertial / SphericalCoordinates -------------------------------------------------------------

        [Fact]
        public void Inertial_DefaultsAreZero()
        {
            var i = new Inertial();
            Assert.Equal(0.0, i.Mass);
            Assert.Equal(Pose3d.Zero, i.Pose);
            Assert.Equal(0.0, i.Ixx);
            Assert.Equal(0.0, i.Iyy);
            Assert.Equal(0.0, i.Izz);
            Assert.Equal(0.0, i.Ixy);
            Assert.Equal(0.0, i.Ixz);
            Assert.Equal(0.0, i.Iyz);
        }

        [Fact]
        public void Inertial_StoresItsValues()
        {
            var i = new Inertial
            {
                Mass = 2.5,
                Pose = new Pose3d(1, 2, 3, 0, 0, 0.5),
                Ixx = 1, Iyy = 2, Izz = 3, Ixy = 0.1, Ixz = 0.2, Iyz = 0.3,
            };
            Assert.Equal(2.5, i.Mass);
            Assert.Equal(new Pose3d(1, 2, 3, 0, 0, 0.5), i.Pose);
            Assert.Equal((1.0, 2.0, 3.0), (i.Ixx, i.Iyy, i.Izz));
            Assert.Equal((0.1, 0.2, 0.3), (i.Ixy, i.Ixz, i.Iyz));
        }

        [Fact]
        public void SphericalCoordinates_DefaultsAndValues()
        {
            var s = new SphericalCoordinates();
            Assert.Equal(SphericalCoordinates.SurfaceType.EarthWgs84, s.Surface);
            Assert.Equal("ENU", s.WorldFrameOrientation);
            Assert.Equal(0.0, s.LatitudeDeg);
            Assert.Equal(0.0, s.LongitudeDeg);
            Assert.Equal(0.0, s.ElevationM);
            Assert.Equal(0.0, s.HeadingDeg);
            s.WorldFrameOrientation = "NED";
            s.LatitudeDeg = 37.5;
            s.LongitudeDeg = -122.25;
            s.ElevationM = 12.0;
            s.HeadingDeg = 90.0;
            s.Surface = SphericalCoordinates.SurfaceType.EarthWgs84;
            Assert.Equal(("NED", 37.5, -122.25, 12.0, 90.0),
                (s.WorldFrameOrientation, s.LatitudeDeg, s.LongitudeDeg, s.ElevationM, s.HeadingDeg));
        }

        // ---- SdfTime -------------------------------------------------------------------------------------

        [Fact]
        public void SdfTime_ToDouble_And_ToString()
        {
            var t = new SdfTime(3, 500_000_000);
            Assert.Equal(3.5, t.ToDouble());
            Assert.Equal("3 500000000", t.ToString());
            Assert.Equal(0.0, default(SdfTime).ToDouble());
            Assert.Equal(1e-9, new SdfTime(0, 1).ToDouble(), 15);
            Assert.Equal(-1.5, new SdfTime(-2, 500_000_000).ToDouble());
            MathTestHelpers.WithCulture("de-DE", () => Assert.Equal("1 2", new SdfTime(1, 2).ToString()));
        }

        [Fact]
        public void SdfTime_Equality()
        {
            var a = new SdfTime(1, 2);
            Assert.True(a == new SdfTime(1, 2));
            Assert.True(a != new SdfTime(1, 3));
            Assert.True(a != new SdfTime(2, 2));
            Assert.True(a.Equals((object)new SdfTime(1, 2)));
            Assert.False(a.Equals((object)"1 2"));
            Assert.Equal(a.GetHashCode(), new SdfTime(1, 2).GetHashCode());
            a.Seconds = 5;
            a.Nanoseconds = 6;
            Assert.Equal(new SdfTime(5, 6), a);
        }
    }
}
