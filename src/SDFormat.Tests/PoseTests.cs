// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Pose3d: construction, parsing, formatting, operations, culture independence, error handling.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class PoseTests
    {
        private const double Pi = System.Math.PI;
        private const double HalfPi = System.Math.PI / 2;

        // ---- Helpers -------------------------------------------------------------------------------------

        private static double[] Numbers(string text) =>
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();

        private static void AssertNumbers(double[] expected, string actualText, double tolerance = 0)
        {
            var actual = Numbers(actualText);
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
                Assert.True(System.Math.Abs(expected[i] - actual[i]) <= tolerance,
                    $"value {i}: expected {expected[i]:R}, got {actual[i]:R} in '{actualText}'");
        }

        private static double RotationAngle(Quaterniond a, Quaterniond b)
        {
            var r = a.Normalized() * b.Normalized().Inverse();
            return 2.0 * System.Math.Atan2(System.Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z), System.Math.Abs(r.W));
        }

        private static void AssertSamePose(Pose3d expected, Pose3d actual, double tolerance = 1e-12)
        {
            Assert.True((expected.Position - actual.Position).Length() <= tolerance,
                $"positions differ: {expected.Position} vs {actual.Position}");
            double angle = RotationAngle(expected.Rotation, actual.Rotation);
            Assert.True(angle <= tolerance, $"rotations differ by {angle} rad: {expected} vs {actual}");
        }

        private static void WithCulture(string name, Action action)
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

        // ---- Authored text is preserved ------------------------------------------------------------------

        [Theory]
        [InlineData("0 0 0 0 0 0")]
        [InlineData("0.1 0.2 0.3 0.4 0.5 0.6")]
        [InlineData("-0.819931 1.234567 0 0 0 1.5707")]
        [InlineData("1 2 3 0 0 1.5707")]
        [InlineData("1 2 3 3.14159 -3.14159 3.14159")]
        [InlineData("555.814 -123.456789 0.5 0.1 0.2 0.3")]
        [InlineData("0.185 0 0.218 0 0 0")]
        [InlineData("-0.0225 0.0355 0.12 -1.5708 1.5708 -1.5708")]
        [InlineData("1.5707 1.5707 1.5707 1.5707 1.5707 1.5707")]
        [InlineData("1 2 3 0.7853981633974483 0.5235987755982988 1.0471975511965976")]
        [InlineData("0 0 0 0 0 1.5707963267948966")]
        [InlineData("0 0 0 0 1.5707963267948966 0")]
        [InlineData("0 0 0 0 -1.5707963267948966 0")]
        [InlineData("0 0 0 0 0 6.283185307179586")]
        [InlineData("0 0 0 4 5 6")]
        [InlineData("0 0 0 -4 -5 -6")]
        [InlineData("0.30000000000000004 0.1 0.2 0.30000000000000004 0 0")]
        [InlineData("123456789.123 -987654321.5 0 0 0 0")]
        [InlineData("0 0 0 1.5706999999999998 0 0")]
        public void ParseThenPrint_GivesTheSameText(string text)
        {
            Assert.Equal(text, Pose3d.Parse(text).ToString());
        }

        [Theory]
        [InlineData("-0.819931", "-0.819931")]
        [InlineData("1.5707", "1.5707")]
        [InlineData("3.14159", "3.14159")]
        [InlineData("555.814", "555.814")]
        [InlineData("0.1", "0.1")]
        [InlineData("0.7", "0.7")]
        [InlineData("2.675", "2.675")]
        public void EachNumber_IsPrintedExactlyAsAuthored_InEveryColumn(string number, string expected)
        {
            for (int column = 0; column < 6; column++)
            {
                var parts = Enumerable.Repeat("0", 6).ToArray();
                parts[column] = number;
                var pose = Pose3d.Parse(string.Join(" ", parts));
                parts[column] = expected;
                Assert.Equal(string.Join(" ", parts), pose.ToString());
            }
        }

        [Fact]
        public void RandomDecimals_WithFourToSixDigits_ArePrintedAsAuthored()
        {
            var rng = new Random(2468);
            for (int i = 0; i < 3000; i++)
            {
                var tokens = new string[6];
                for (int c = 0; c < 6; c++)
                {
                    int digits = rng.Next(4, 7);
                    double scale = c < 3 ? 600.0 : 4.0;
                    double v = System.Math.Round((rng.NextDouble() * 2 - 1) * scale, digits);
                    // Plain decimals only: no exponent form, no negative zero, at least 0.001 in magnitude.
                    tokens[c] = System.Math.Abs(v) < 0.001
                        ? "0"
                        : v.ToString("0.######", CultureInfo.InvariantCulture);
                }
                var text = string.Join(" ", tokens);
                Assert.Equal(text, Pose3d.Parse(text).ToString());
            }
        }

        [Theory]
        [InlineData("1e-6 0 0 0 0 0", 1e-6, 0, 0, 0, 0, 0)]
        [InlineData("-2.5E-3 1.0e+2 5e-324 1e-7 -3.0e-1 1.5E0", -2.5e-3, 100, 5e-324, 1e-7, -0.3, 1.5)]
        [InlineData("1e300 -1e-300 0 0 0 0", 1e300, -1e-300, 0, 0, 0, 0)]
        [InlineData("+1 .5 5. +.25 -.75 +2.", 1, 0.5, 5, 0.25, -0.75, 2)]
        public void ScientificAndShortHandNumbers_KeepTheirValue(string text, double x, double y, double z, double r, double p, double yaw)
        {
            var pose = Pose3d.Parse(text);
            AssertNumbers(new[] { x, y, z, r, p, yaw }, pose.ToString());
            Assert.Equal(new Vector3d(x, y, z), pose.Position);
            Assert.Equal(new Vector3d(r, p, yaw), pose.Euler);
        }

        [Fact]
        public void LargeCoordinates_ArePrintedLosslessly()
        {
            var pose = Pose3d.Parse("555.814 -4321.123456 100000.5 0 0 0");
            Assert.Equal("555.814 -4321.123456 100000.5 0 0 0", pose.ToString());
        }

        [Fact]
        public void Values_RequiringSeventeenDigits_RoundTripExactly()
        {
            double third = 1.0 / 3.0;
            var pose = new Pose3d(third, -third, 0.1 + 0.2, third, 0.0, -third);
            var back = Pose3d.Parse(pose.ToString());
            Assert.Equal(pose.Position, back.Position);
            Assert.Equal(pose.Euler, back.Euler);
        }

        [Theory]
        [InlineData("-0 -0 -0 -0 -0 -0")]
        [InlineData("-0.0 -0.00 -0e0 -0.000 -0 -0.0")]
        [InlineData("0 0 0 0 0 0")]
        public void NegativeZero_IsPrintedAsZero(string text)
        {
            Assert.Equal("0 0 0 0 0 0", Pose3d.Parse(text).ToString());
        }

        [Fact]
        public void NegativeZero_FromConstructorsAndQuaternions_IsPrintedAsZero()
        {
            Assert.Equal("0 0 0 0 0 0", new Pose3d(-0.0, -0.0, -0.0, -0.0, -0.0, -0.0).ToString());
            Assert.Equal("0 0 0 0 0 0", new Pose3d(-0.0, -0.0, -0.0, 1, -0.0, -0.0, -0.0).ToString());
            Assert.Equal("0 0 0 0 0 0", new Pose3d(new Vector3d(-0.0, 0, -0.0), Quaterniond.Identity).ToString());
        }

        [Fact]
        public void NegativeZero_DoesNotHideNextToNonZeroValues()
        {
            Assert.Equal("0 -1 0 0 -0.5 0", Pose3d.Parse("-0 -1 -0 -0 -0.5 -0").ToString());
        }

        [Theory]
        [InlineData("0 0 0 0 0 0")]
        [InlineData("  0.1\t0.2   0.3\t\t0.4 0.5 0.6  ")]
        [InlineData("\n 0.1 0.2 0.3\n 0.4 0.5 0.6\n")]
        [InlineData("0.1\r\n0.2\r\n0.3\r\n0.4\r\n0.5\r\n0.6")]
        [InlineData("\t0.1 \t 0.2 \t 0.3 \t 0.4 \t 0.5 \t 0.6\t")]
        public void WhiteSpaceBetweenValues_IsIrrelevant(string text)
        {
            var expected = Numbers(text);
            var pose = Pose3d.Parse(text);
            AssertNumbers(expected, pose.ToString());
            Assert.DoesNotContain("\t", pose.ToString());
            Assert.DoesNotContain("\n", pose.ToString());
            Assert.DoesNotContain("  ", pose.ToString());
        }

        [Fact]
        public void NoNegativeZeroRegression_PrintedPoseTokensNeverContainMinusZero()
        {
            var rng = new Random(11);
            for (int i = 0; i < 500; i++)
            {
                var q = new Quaterniond(rng.NextDouble() - 0.5, rng.Next(2) * -0.0, rng.Next(2) * -0.0, rng.Next(2) * -0.0);
                var text = new Pose3d(new Vector3d(-0.0 * rng.Next(2), 0, -0.0), q).ToString();
                Assert.DoesNotContain("-0 ", text + " ");
            }
        }

        // ---- Construction and the struct --------------------------------------------------------------------

        [Fact]
        public void DefaultPose_PrintsAsZeroPose()
        {
            Assert.Equal("0 0 0 0 0 0", default(Pose3d).ToString());
            Assert.Equal("0 0 0 0 0 0", Pose3d.Zero.ToString());
        }

        [Fact]
        public void DefaultPose_HasADefaultRotation_AndDoesNotThrow()
        {
            var pose = default(Pose3d);
            Assert.Equal(default(Quaterniond), pose.Rotation);
            Assert.Equal(new Vector3d(0, 0, 0), pose.Euler);
            Assert.Equal(pose, default(Pose3d));
            _ = pose.GetHashCode();
            var composed = pose * Pose3d.Zero;
            _ = composed.ToString();
        }

        [Fact]
        public void Zero_IsTheIdentityPose()
        {
            Assert.Equal(Vector3d.Zero, Pose3d.Zero.Position);
            Assert.Equal(Quaterniond.Identity, Pose3d.Zero.Rotation);
            Assert.Equal(Pose3d.Zero, new Pose3d(0, 0, 0, 0, 0, 0));
            Assert.Equal(Pose3d.Zero, Pose3d.Parse("0 0 0 0 0 0"));
            Assert.Equal(Pose3d.Zero, Pose3d.Parse("-0 -0 -0 -0 -0 -0"));
            Assert.Equal(Pose3d.Zero, new Pose3d(0, 0, 0, 1, 0, 0, 0));
        }

        [Fact]
        public void Euler_ReturnsTheAuthoredAngles_NotAWrappedVersion()
        {
            Assert.Equal(new Vector3d(4, -5, 6), Pose3d.Parse("0 0 0 4 -5 6").Euler);
            Assert.Equal(new Vector3d(4, -5, 6), new Pose3d(0, 0, 0, 4, -5, 6).Euler);
        }

        [Fact]
        public void Euler_OfAQuaternionPose_IsTheConvertedAngles()
        {
            var pose = new Pose3d(Vector3d.Zero, Quaterniond.FromEuler(0.1, 0.2, 0.3));
            var e = pose.Euler;
            Assert.Equal(0.1, e.X, 12);
            Assert.Equal(0.2, e.Y, 12);
            Assert.Equal(0.3, e.Z, 12);
        }

        [Fact]
        public void QuaternionConstructor_StoresTheQuaternion_AndPrintsConvertedAngles()
        {
            double s = System.Math.Sqrt(0.5);
            var pose = new Pose3d(1, 2, 3, s, 0, 0, s);
            Assert.Equal(new Quaterniond(s, 0, 0, s), pose.Rotation);
            AssertNumbers(new[] { 1, 2, 3, 0, 0, HalfPi }, pose.ToString(), 1e-12);
        }

        [Fact]
        public void PositionAndRotationConstructor_PrintsConvertedAngles()
        {
            var pose = new Pose3d(new Vector3d(1, 2, 3), Quaterniond.FromEuler(0, 0, 4.0));
            // 4 rad is outside (-pi, pi]; the quaternion form reports the equivalent angle.
            AssertNumbers(new[] { 1, 2, 3, 0, 0, 4.0 - 2 * Pi }, pose.ToString(), 1e-12);
        }

        [Fact]
        public void Equality_IgnoresHowTheRotationWasAuthored()
        {
            var authored = Pose3d.Parse("1 2 3 4 0 0");
            var fromQuaternion = new Pose3d(authored.Position, authored.Rotation);
            Assert.NotEqual(authored.ToString(), fromQuaternion.ToString());
            Assert.True(authored == fromQuaternion);
            Assert.False(authored != fromQuaternion);
            Assert.Equal(authored, fromQuaternion);
            Assert.Equal(authored.GetHashCode(), fromQuaternion.GetHashCode());
            Assert.True(authored.Equals((object)fromQuaternion));
        }

        [Fact]
        public void Equality_DistinguishesDifferentRotationsAndPositions()
        {
            var a = Pose3d.Parse("1 2 3 0.1 0.2 0.3");
            Assert.NotEqual(a, Pose3d.Parse("1 2 3 0.1 0.2 0.31"));
            Assert.NotEqual(a, Pose3d.Parse("1 2 3.5 0.1 0.2 0.3"));
            Assert.Equal(a, Pose3d.Parse("1 2 3 0.1 0.2 0.3"));
            Assert.False(a.Equals(null));
            Assert.False(a.Equals("1 2 3 0.1 0.2 0.3"));
        }

        [Fact]
        public void Pose_CopiesKeepTheAuthoredAngles()
        {
            var a = Pose3d.Parse("1 2 3 4 5 6");
            var b = a;
            Assert.Equal("1 2 3 4 5 6", b.ToString());
            var list = new List<Pose3d> { a };
            Assert.Equal("1 2 3 4 5 6", list[0].ToString());
        }

        [Fact]
        public void ChangingThePosition_KeepsTheAuthoredAngles()
        {
            var pose = Pose3d.Parse("1 2 3 4 5 6");
            pose.Position = new Vector3d(7, 8, 9);
            Assert.Equal("7 8 9 4 5 6", pose.ToString());
        }

        [Fact]
        public void SettingTheRotation_ReplacesTheAuthoredAngles()
        {
            var pose = Pose3d.Parse("1 2 3 4 0 0");
            pose.Rotation = Quaterniond.FromEuler(0.5, 0.0, 0.0);
            AssertNumbers(new[] { 1, 2, 3, 0.5, 0, 0 }, pose.ToString(), 1e-12);
        }

        [Fact]
        public void SettingTheRotationToTheSameQuaternion_AlsoDropsTheAuthoredAngles()
        {
            var pose = Pose3d.Parse("0 0 0 4 0 0");
            pose.Rotation = pose.Rotation;
            AssertNumbers(new[] { 0, 0, 0, 4.0 - 2 * Pi, 0, 0 }, pose.ToString(), 1e-12);
        }

        [Fact]
        public void SettingTheRotation_OfAPoseWithoutAuthoredAngles_Works()
        {
            var pose = default(Pose3d);
            pose.Rotation = Quaterniond.FromEuler(0, 0, 1);
            AssertNumbers(new[] { 0, 0, 0, 0, 0, 1.0 }, pose.ToString(), 1e-12);
        }

        // ---- Operations clear the authored rpy ------------------------------------------------------------

        [Fact]
        public void Product_PrintsConvertedAngles_NotTheAuthoredOnes()
        {
            var a = Pose3d.Parse("0 0 0 4 0 0");
            Assert.Equal("0 0 0 4 0 0", a.ToString());

            var product = a * Pose3d.Zero;
            AssertNumbers(new[] { 0, 0, 0, 4.0 - 2 * Pi, 0, 0 }, product.ToString(), 1e-12);
            Assert.Equal(a, product);
        }

        [Fact]
        public void Product_WithTheZeroPoseOnTheLeft_AlsoPrintsConvertedAngles()
        {
            var b = Pose3d.Parse("1 0 0 0 0 7");
            var product = Pose3d.Zero * b;
            AssertNumbers(new[] { 1, 0, 0, 0, 0, 7 - 2 * Pi }, product.ToString(), 1e-12);
        }

        [Fact]
        public void Inverse_PrintsConvertedAngles_NotTheAuthoredOnes()
        {
            var a = Pose3d.Parse("0 0 0 0 0 4");
            var inverse = a.Inverse();
            AssertNumbers(new[] { 0, 0, 0, 0, 0, -(4.0 - 2 * Pi) }, inverse.ToString(), 1e-12);
        }

        [Fact]
        public void Inverse_OfZero_IsZero()
        {
            Assert.Equal("0 0 0 0 0 0", Pose3d.Zero.Inverse().ToString());
        }

        [Theory]
        [InlineData("1 2 3 0.1 0.2 0.3")]
        [InlineData("-4 5 -6 1.5707 -0.3 3.14159")]
        [InlineData("0 0 1 3 1 -2")]
        [InlineData("10 -20 30 -1.2 1.5 2.9")]
        public void ComposedWithItsInverse_IsTheIdentity(string text)
        {
            var pose = Pose3d.Parse(text);
            AssertSamePose(Pose3d.Zero, pose * pose.Inverse());
            AssertSamePose(Pose3d.Zero, pose.Inverse() * pose);
        }

        [Fact]
        public void Product_TranslatesInTheFrameOfTheFirstPose()
        {
            // Turned 90 degrees about z, then 1 m forward in its own x: ends up 1 m along world y.
            var a = Pose3d.Parse("1 0 0 0 0 1.5707963267948966");
            var b = Pose3d.Parse("1 0 0 0 0 0");
            var c = a * b;
            Assert.Equal(1.0, c.Position.X, 12);
            Assert.Equal(1.0, c.Position.Y, 12);
            Assert.Equal(0.0, c.Position.Z, 12);
            Assert.Equal(HalfPi, c.Euler.Z, 12);
        }

        [Fact]
        public void Product_OfYawRotations_AddsTheYaw()
        {
            var c = Pose3d.Parse("0 0 0 0 0 0.3") * Pose3d.Parse("0 0 0 0 0 0.4");
            Assert.Equal(0.7, c.Euler.Z, 12);
            Assert.Equal(0.0, c.Euler.X, 12);
            Assert.Equal(0.0, c.Euler.Y, 12);
        }

        [Fact]
        public void Product_IsAssociative()
        {
            var a = Pose3d.Parse("1 2 3 0.1 0.2 0.3");
            var b = Pose3d.Parse("-1 0.5 2 1.1 -0.4 2.2");
            var c = Pose3d.Parse("0.3 -2 1 -2.5 0.9 0.1");
            AssertSamePose((a * b) * c, a * (b * c));
        }

        [Fact]
        public void Product_WithTheIdentity_IsTheSamePose()
        {
            var a = Pose3d.Parse("1 2 3 0.1 0.2 0.3");
            AssertSamePose(a, a * Pose3d.Zero);
            AssertSamePose(a, Pose3d.Zero * a);
        }

        [Fact]
        public void Inverse_OfATranslationOnly_NegatesIt()
        {
            var inverse = Pose3d.Parse("1 -2 3 0 0 0").Inverse();
            Assert.Equal(new Vector3d(-1, 2, -3), inverse.Position);
        }

        [Fact]
        public void Inverse_OfARotatedPose_RotatesTheTranslationBack()
        {
            // World pose: 2 m along x, facing +y. Its inverse expresses the world origin in that frame.
            var inverse = Pose3d.Parse("2 0 0 0 0 1.5707963267948966").Inverse();
            Assert.Equal(0.0, inverse.Position.X, 12);
            Assert.Equal(2.0, inverse.Position.Y, 12);
            Assert.Equal(-HalfPi, inverse.Euler.Z, 12);
        }

        [Fact]
        public void ResultOfAnOperation_ReloadsToTheSameRotation()
        {
            var product = Pose3d.Parse("1 2 3 0.1 0.2 0.3") * Pose3d.Parse("0.5 0.5 0 1 -1 2");
            var reloaded = Pose3d.Parse(product.ToString());
            AssertSamePose(product, reloaded);
            // And printing the reloaded pose gives the same text again.
            Assert.Equal(product.ToString(), reloaded.ToString());
        }

        [Fact]
        public void ResultOfAnOperation_AtTheGimbalLock_IsStableText()
        {
            var product = Pose3d.Zero * Pose3d.Parse("0 0 0 0.3 1.5707963267948966 0.4");
            var text = product.ToString();
            Assert.Equal(text, Pose3d.Parse(text).ToString());
            Assert.Equal(text, new Pose3d(Vector3d.Zero, Pose3d.Parse(text).Rotation).ToString());
        }

        // ---- Parse errors --------------------------------------------------------------------------------

        public static IEnumerable<object[]> InvalidPoseTexts() => new[]
        {
            "", " ", "\t\n", "0", "1 2 3", "1 2 3 4 5", "1 2 3 4 5 six", "a b c d e f", "1 2 3 4 5 6 7",
            "1 2 3 4 5 6 7 8 9", "nan 0 0 0 0 0", "NaN 0 0 0 0 0", "0 0 0 0 0 nan", "inf 0 0 0 0 0", "0 0 0 0 0 -inf",
            "Infinity 0 0 0 0 0", "0 0 0 -Infinity 0 0", "1,5 2 3 4 5 6", "1 2 3 4 5 6abc", "1..2 0 0 0 0 0",
            "0x10 0 0 0 0 0", "1 2 3 4 5 -", "1 2 3 4 5 1e", "1;2;3;4;5;6", "1/2 0 0 0 0 0",
            "∞ 0 0 0 0 0", "1e999999999999 0 0 0 0 0",
        }.Select(t => new object[] { t });

        [Theory]
        [MemberData(nameof(InvalidPoseTexts))]
        public void Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Pose3d.Parse(text));
        }

        [Theory]
        [MemberData(nameof(InvalidPoseTexts))]
        public void TryParse_InvalidText_ReturnsFalse(string text)
        {
            Assert.False(Pose3d.TryParse(text, out var pose));
            Assert.Equal(Pose3d.Zero, pose);
        }

        [Fact]
        public void TryParse_NullText_ReturnsFalse()
        {
            Assert.False(Pose3d.TryParse(null, out _));
        }

        [Fact]
        public void TryParse_ValidText_ReturnsThePose()
        {
            Assert.True(Pose3d.TryParse("1 2 3 0.1 0.2 0.3", out var pose));
            Assert.Equal("1 2 3 0.1 0.2 0.3", pose.ToString());
        }

        [Theory]
        [MemberData(nameof(InvalidPoseTexts))]
        public void ParamPose3dValue_InvalidText_FallsBackToTheZeroPose(string text)
        {
            var param = new Param("pose", "pose", "0 0 0 0 0 0", false);
            param.SetFromString(text);
            Assert.Equal(Pose3d.Zero, param.Pose3dValue);
        }

        [Fact]
        public void ParamPose3dValue_ValidText_ReturnsThePoseWithItsAuthoredAngles()
        {
            var param = new Param("pose", "pose", "0 0 0 0 0 0", false);
            param.SetFromString("\n 1 2 3\n 4 5 6\n");
            Assert.Equal("1 2 3 4 5 6", param.Pose3dValue.ToString());
        }

        [Fact]
        public void ParamPose3dValue_DefaultValue_IsTheZeroPose()
        {
            var param = new Param("pose", "pose", "0 0 0 0 0 0", false);
            Assert.Equal(Pose3d.Zero, param.Pose3dValue);
        }

        // ---- Culture -------------------------------------------------------------------------------------

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        [InlineData("fr-FR")]
        [InlineData("ar-SA")]
        [InlineData("ru-RU")]
        public void ParseAndPrint_AreCultureIndependent(string culture)
        {
            const string text = "-0.819931 1234.5 0.000123 1.5707 -3.14159 0.1";
            var invariant = Pose3d.Parse(text);
            WithCulture(culture, () =>
            {
                var pose = Pose3d.Parse(text);
                Assert.Equal(invariant, pose);
                Assert.Equal(text, pose.ToString());
                Assert.Equal(invariant.Rotation, pose.Rotation);
                Assert.DoesNotContain(",", (pose * Pose3d.Zero).ToString());
            });
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void QuaternionAndOperationResults_PrintInvariantly(string culture)
        {
            var a = Pose3d.Parse("1.5 -2.25 3.125 0.1 0.2 0.3");
            var b = Pose3d.Parse("0.5 0.25 0.125 -0.3 0.4 -0.5");
            var expectedProduct = (a * b).ToString();
            var expectedQuaternion = a.Rotation.ToString();
            WithCulture(culture, () =>
            {
                Assert.Equal(expectedProduct, (a * b).ToString());
                Assert.Equal(expectedQuaternion, a.Rotation.ToString());
                Assert.DoesNotContain(",", (a * b).ToString());
                Assert.DoesNotContain(",", a.Rotation.ToString());
                Assert.Equal(a.Rotation, Quaterniond.Parse(expectedQuaternion));
            });
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void ParseRejectsCultureSpecificDecimalCommas(string culture)
        {
            WithCulture(culture, () =>
            {
                Assert.Throws<FormatException>(() => Pose3d.Parse("0,5 0 0 0 0 0"));
                Assert.Equal(0.5, Pose3d.Parse("0.5 0 0 0 0 0").Position.X);
            });
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void ParamPose3dValue_IsCultureIndependent(string culture)
        {
            var param = new Param("pose", "pose", "0 0 0 0 0 0", false);
            param.SetFromString("1.5 2.5 3.5 0.25 0.5 0.75");
            WithCulture(culture, () => Assert.Equal("1.5 2.5 3.5 0.25 0.5 0.75", param.Pose3dValue.ToString()));
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void SerializedDocument_IsTheSameInAnyCulture(string culture)
        {
            const string xml = "<sdf version='1.12'><model name='m'><pose>-0.819931 1.5 0 0 0 1.5707</pose>" +
                "<link name='l'><pose degrees='true'>0.1 0.2 0.3 10 20 30</pose></link></model></sdf>";

            string Serialize()
            {
                var root = new Root();
                Assert.Empty(root.LoadSdfString(xml));
                return root.ToElement().ToString();
            }

            var expected = Serialize();
            WithCulture(culture, () => Assert.Equal(expected, Serialize()));
        }

        // ---- Parse tokens through the DOM load ------------------------------------------------------------

        [Theory]
        [InlineData("1 2 3 4 5")]
        [InlineData("1 2 3")]
        [InlineData("1 2 3 4 5 6 7")]
        [InlineData("nan 0 0 0 0 0")]
        [InlineData("0 0 0 inf 0 0")]
        [InlineData("a b c d e f")]
        [InlineData("1,5 0 0 0 0 0")]
        public void DomLoad_ReportsAnErrorForAnInvalidPose_AndKeepsTheZeroPose(string poseText)
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='1.12'><model name='m'><pose>{poseText}</pose><link name='l'/></model></sdf>");
            Assert.Contains(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void DomLoad_ErrorMessage_NamesTheValueCount()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.12'><model name='m'><pose>0 0 -8.5 0 0 </pose><link name='l'/></model></sdf>");
            var error = Assert.Single(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.Contains("6 values", error.Message);
            Assert.Contains("5 were found", error.Message);
        }

        [Fact]
        public void DomLoad_EmptyPoseElement_IsTheZeroPoseWithoutError()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.12'><model name='m'><pose/><link name='l'><pose></pose></link></model></sdf>");
            Assert.Empty(errors);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void DomLoad_ValidPoseWithNewlinesAndTabs_ReadsAllValues()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.12'><model name='m'><pose>\n\t1.5\t2.5   3.5\n 0.1 0.2\n 0.3\n</pose><link name='l'/></model></sdf>");
            Assert.Empty(errors);
            Assert.Equal("1.5 2.5 3.5 0.1 0.2 0.3", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void DomLoad_PosesInsidePlugins_AreNotValidated()
        {
            var root = new Root();
            var errors = root.LoadSdfString(
                "<sdf version='1.12'><model name='m'><link name='l'/>" +
                "<plugin name='p' filename='f'><pose>custom plugin content</pose><pose degrees='true'>1 2</pose></plugin></model></sdf>");
            Assert.Empty(errors);
        }
    }
}
