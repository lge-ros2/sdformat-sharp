// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Vector2d, Vector2i, Vector3d. Expected values follow gz-math (Vector3_TEST.cc, Vector2_TEST.cc).

using System;
using System.Collections.Generic;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class Vector3dTests
    {
        [Fact]
        public void Constants()
        {
            Assert.Equal(new Vector3d(0, 0, 0), Vector3d.Zero);
            Assert.Equal(new Vector3d(1, 1, 1), Vector3d.One);
            Assert.Equal(new Vector3d(1, 0, 0), Vector3d.UnitX);
            Assert.Equal(new Vector3d(0, 1, 0), Vector3d.UnitY);
            Assert.Equal(new Vector3d(0, 0, 1), Vector3d.UnitZ);
            Assert.Equal(Vector3d.Zero, default(Vector3d));
        }

        [Fact]
        public void ComponentsAreSettable()
        {
            var v = new Vector3d(1, 2, 3);
            v.X = 4;
            v.Y = 5;
            v.Z = 6;
            Assert.Equal(new Vector3d(4, 5, 6), v);
        }

        [Fact]
        public void Addition_Subtraction_Negation()
        {
            var a = new Vector3d(1, 2, 3);
            var b = new Vector3d(0.5, -4, 10);
            Assert.Equal(new Vector3d(1.5, -2, 13), a + b);
            Assert.Equal(new Vector3d(0.5, 6, -7), a - b);
            Assert.Equal(new Vector3d(-1, -2, -3), -a);
            Assert.Equal(a, a + Vector3d.Zero);
            Assert.Equal(Vector3d.Zero, a - a);
            Assert.Equal(a + b, b + a);
            Assert.Equal(Vector3d.Zero, a + (-a));
        }

        [Fact]
        public void ScalarMultiplication_IsCommutative()
        {
            var v = new Vector3d(1, -2, 3);
            Assert.Equal(new Vector3d(2.5, -5, 7.5), v * 2.5);
            Assert.Equal(new Vector3d(2.5, -5, 7.5), 2.5 * v);
            Assert.Equal(Vector3d.Zero, v * 0.0);
            Assert.Equal(v, v * 1.0);
            Assert.Equal(-v, v * -1.0);
        }

        [Fact]
        public void Dot_MatchesGzMath()
        {
            Assert.Equal(32.0, new Vector3d(1, 2, 3).Dot(new Vector3d(4, 5, 6)));
            Assert.Equal(0.0, Vector3d.UnitX.Dot(Vector3d.UnitY));
            Assert.Equal(1.0, Vector3d.UnitZ.Dot(Vector3d.UnitZ));
            Assert.Equal(-1.0, Vector3d.UnitZ.Dot(-Vector3d.UnitZ));
            Assert.Equal(0.0, new Vector3d(1, 2, 3).Dot(Vector3d.Zero));
        }

        [Fact]
        public void Cross_MatchesGzMath()
        {
            var a = new Vector3d(1, 2, 3);
            var b = new Vector3d(4, 5, 6);
            Assert.Equal(new Vector3d(-3, 6, -3), a.Cross(b));
            Assert.Equal(new Vector3d(3, -6, 3), b.Cross(a));
            Assert.Equal(Vector3d.UnitZ, Vector3d.UnitX.Cross(Vector3d.UnitY));
            Assert.Equal(Vector3d.UnitX, Vector3d.UnitY.Cross(Vector3d.UnitZ));
            Assert.Equal(Vector3d.UnitY, Vector3d.UnitZ.Cross(Vector3d.UnitX));
            Assert.Equal(-Vector3d.UnitZ, Vector3d.UnitY.Cross(Vector3d.UnitX));
            Assert.Equal(Vector3d.Zero, a.Cross(a));
            Assert.Equal(Vector3d.Zero, a.Cross(a * 3));
            Assert.Equal(Vector3d.Zero, a.Cross(Vector3d.Zero));
        }

        [Fact]
        public void Cross_IsPerpendicularToBothAndAntiCommutative()
        {
            var rng = new Random(1);
            for (int i = 0; i < 100; i++)
            {
                var a = new Vector3d(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5);
                var b = new Vector3d(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5);
                var c = a.Cross(b);
                Assert.Equal(0.0, c.Dot(a), 12);
                Assert.Equal(0.0, c.Dot(b), 12);
                Assert.Equal(-c, b.Cross(a));
                // Lagrange identity: |a x b|^2 = |a|^2 |b|^2 - (a.b)^2
                Assert.Equal(a.SquaredLength() * b.SquaredLength() - a.Dot(b) * a.Dot(b), c.SquaredLength(), 12);
            }
        }

        [Theory]
        [InlineData(0, 0, 0, 0)]
        [InlineData(3, 4, 0, 5)]
        [InlineData(2, 3, 6, 7)]
        [InlineData(3, 4, 12, 13)]
        [InlineData(-3, -4, -12, 13)]
        [InlineData(1, 1, 1, 1.7320508075688772)]
        public void Length_And_SquaredLength(double x, double y, double z, double length)
        {
            var v = new Vector3d(x, y, z);
            Assert.Equal(length, v.Length(), 14);
            Assert.Equal(x * x + y * y + z * z, v.SquaredLength());
        }

        [Fact]
        public void Normalized_ReturnsAUnitVectorInTheSameDirection()
        {
            var n = new Vector3d(3, 4, 12).Normalized();
            Assert.Equal(1.0, n.Length(), 14);
            Assert.Equal(3.0 / 13, n.X, 14);
            Assert.Equal(4.0 / 13, n.Y, 14);
            Assert.Equal(12.0 / 13, n.Z, 14);
            Assert.Equal(Vector3d.UnitY, new Vector3d(0, 7, 0).Normalized());
            Assert.Equal(-Vector3d.UnitX, new Vector3d(-1e-3, 0, 0).Normalized());
        }

        [Fact]
        public void Normalized_OfTheZeroVector_IsZero()
        {
            Assert.Equal(Vector3d.Zero, Vector3d.Zero.Normalized());
            Assert.Equal(Vector3d.Zero, new Vector3d(-0.0, -0.0, -0.0).Normalized());
        }

        [Fact]
        public void Normalized_OfNonFiniteVectors_IsZeroNotNaN()
        {
            Assert.Equal(Vector3d.Zero, new Vector3d(double.NaN, 0, 0).Normalized());
            Assert.Equal(Vector3d.Zero, new Vector3d(0, double.NaN, 1).Normalized());
        }

        [Fact]
        public void Equality_IsExact()
        {
            var a = new Vector3d(1, 2, 3);
            Assert.True(a == new Vector3d(1, 2, 3));
            Assert.False(a != new Vector3d(1, 2, 3));
            Assert.True(a != new Vector3d(1, 2, 3.0000000000000004));
            Assert.True(a != new Vector3d(2, 2, 3));
            Assert.True(a != new Vector3d(1, 3, 3));
            Assert.True(a.Equals(new Vector3d(1, 2, 3)));
            Assert.True(a.Equals((object)new Vector3d(1, 2, 3)));
            Assert.False(a.Equals((object)"1 2 3"));
            Assert.False(a.Equals(null));
            // gz-math: operator== is tolerant (1e-3).
            Assert.False(a == new Vector3d(1.0005, 2, 3));
        }

        [Fact]
        public void Equality_OfNaN_IsFalse()
        {
            var n = new Vector3d(double.NaN, 0, 0);
            var m = n;
            Assert.False(n == m);
            Assert.True(n != m);
        }

        [Fact]
        public void Equality_OfNegativeZeroAndZero_IsTrueWithTheSameHash()
        {
            var a = new Vector3d(0, 0, 0);
            var b = new Vector3d(-0.0, -0.0, -0.0);
            Assert.True(a == b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
        }

        [Fact]
        public void Hash_IsConsistentAndUsableAsADictionaryKey()
        {
            var set = new HashSet<Vector3d> { new Vector3d(1, 2, 3), new Vector3d(1, 2, 3), new Vector3d(3, 2, 1) };
            Assert.Equal(2, set.Count);
            Assert.Equal(new Vector3d(1, 2, 3).GetHashCode(), new Vector3d(1, 2, 3).GetHashCode());
        }

        [Fact]
        public void ToString_IsInvariantShortestRoundTrip()
        {
            Assert.Equal("1 2 3", new Vector3d(1, 2, 3).ToString());
            Assert.Equal("0.1 -0.5 1E-06", new Vector3d(0.1, -0.5, 1e-6).ToString());
            Assert.Equal("0 0 0", new Vector3d(-0.0, 0, -0.0).ToString());
            Assert.Equal("0.3333333333333333 0.30000000000000004 1E+21", new Vector3d(1.0 / 3, 0.1 + 0.2, 1e21).ToString());
        }

        [Theory]
        [InlineData("1 2 3", 1, 2, 3)]
        [InlineData("  1\t2   3  ", 1, 2, 3)]
        [InlineData("1\n2\r\n3", 1, 2, 3)]
        [InlineData("\n  0.5 \n -0.25 \n 1e2 \n", 0.5, -0.25, 100)]
        [InlineData("1e-3 2E+2 -3.5E1", 0.001, 200, -35)]
        [InlineData("+1 +2 +3", 1, 2, 3)]
        [InlineData(".5 -.5 5.", 0.5, -0.5, 5)]
        [InlineData("1 2 3 4", 1, 2, 3)]
        [InlineData("0 0 0", 0, 0, 0)]
        public void Parse_ReadsThreeNumbers(string text, double x, double y, double z)
        {
            Assert.Equal(new Vector3d(x, y, z), Vector3d.Parse(text));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("1")]
        [InlineData("1 2")]
        [InlineData("a b c")]
        [InlineData("1 2 c")]
        [InlineData("1,5 2 3")]
        [InlineData("1,000 2 3")]
        [InlineData("1;2;3")]
        [InlineData("0x10 0 0")]
        [InlineData("1 2 3x")]
        public void Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Vector3d.Parse(text));
        }

        [Fact]
        public void Parse_OutOfRangeIsInfinity_AndInfAndNanWordsAreAccepted()
        {
            var v = Vector3d.Parse("1e400 -1e400 inf");
            Assert.True(double.IsPositiveInfinity(v.X));
            Assert.True(double.IsNegativeInfinity(v.Y));
            Assert.True(double.IsPositiveInfinity(v.Z));
            var w = Vector3d.Parse("-Infinity +inf nan");
            Assert.True(double.IsNegativeInfinity(w.X));
            Assert.True(double.IsPositiveInfinity(w.Y));
            Assert.True(double.IsNaN(w.Z));
        }

        [Fact]
        public void Parse_KeepsTheSignOfNegativeZero_ButPrintsZero()
        {
            var v = Vector3d.Parse("-0 0 -0.0");
            Assert.True(double.IsNegative(v.X));
            Assert.False(double.IsNegative(v.Y));
            Assert.True(double.IsNegative(v.Z));
            Assert.Equal("0 0 0", v.ToString());
        }

        [Fact]
        public void ToString_ThenParse_RoundTripsBitExactly()
        {
            var rng = new Random(9);
            for (int i = 0; i < 300; i++)
            {
                var v = new Vector3d(
                    (rng.NextDouble() - 0.5) * System.Math.Pow(10, rng.Next(-12, 12)),
                    (rng.NextDouble() - 0.5) * System.Math.Pow(10, rng.Next(-12, 12)),
                    (rng.NextDouble() - 0.5) * System.Math.Pow(10, rng.Next(-12, 12)));
                var back = Vector3d.Parse(v.ToString());
                Assert.Equal(BitConverter.DoubleToInt64Bits(v.X), BitConverter.DoubleToInt64Bits(back.X));
                Assert.Equal(BitConverter.DoubleToInt64Bits(v.Y), BitConverter.DoubleToInt64Bits(back.Y));
                Assert.Equal(BitConverter.DoubleToInt64Bits(v.Z), BitConverter.DoubleToInt64Bits(back.Z));
            }
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        [InlineData("fr-FR")]
        public void ParseAndToString_AreCultureIndependent(string culture)
        {
            MathTestHelpers.WithCulture(culture, () =>
            {
                Assert.Equal(new Vector3d(1.5, -2.25, 1000.5), Vector3d.Parse("1.5 -2.25 1000.5"));
                Assert.Equal("1.5 -2.25 1000.5", new Vector3d(1.5, -2.25, 1000.5).ToString());
                Assert.Throws<FormatException>(() => Vector3d.Parse("1,5 2 3"));
            });
        }
    }

    public class Vector2dTests
    {
        [Fact]
        public void Constants()
        {
            Assert.Equal(new Vector2d(0, 0), Vector2d.Zero);
            Assert.Equal(new Vector2d(1, 1), Vector2d.One);
            Assert.Equal(Vector2d.Zero, default(Vector2d));
        }

        [Fact]
        public void ComponentsAreSettable()
        {
            var v = new Vector2d(1, 2);
            v.X = 3;
            v.Y = 4;
            Assert.Equal(new Vector2d(3, 4), v);
        }

        [Fact]
        public void Arithmetic()
        {
            var a = new Vector2d(1, 2);
            var b = new Vector2d(0.5, -4);
            Assert.Equal(new Vector2d(1.5, -2), a + b);
            Assert.Equal(new Vector2d(0.5, 6), a - b);
            Assert.Equal(new Vector2d(-1, -2), -a);
            Assert.Equal(new Vector2d(3, 6), a * 3);
            Assert.Equal(new Vector2d(3, 6), 3 * a);
            Assert.Equal(Vector2d.Zero, a - a);
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(3, 4, 5)]
        [InlineData(-3, 4, 5)]
        [InlineData(5, 12, 13)]
        [InlineData(1, 1, 1.4142135623730951)]
        public void Length_And_SquaredLength(double x, double y, double length)
        {
            var v = new Vector2d(x, y);
            Assert.Equal(length, v.Length(), 14);
            Assert.Equal(x * x + y * y, v.SquaredLength());
        }

        [Fact]
        public void Normalized()
        {
            var n = new Vector2d(3, 4).Normalized();
            Assert.Equal(0.6, n.X, 14);
            Assert.Equal(0.8, n.Y, 14);
            Assert.Equal(1.0, n.Length(), 14);
            Assert.Equal(Vector2d.Zero, Vector2d.Zero.Normalized());
            Assert.Equal(Vector2d.Zero, new Vector2d(double.NaN, 1).Normalized());
        }

        [Fact]
        public void Equality_And_Hash()
        {
            var a = new Vector2d(1, 2);
            Assert.True(a == new Vector2d(1, 2));
            Assert.True(a != new Vector2d(1, 3));
            Assert.True(a != new Vector2d(2, 2));
            Assert.True(a.Equals((object)new Vector2d(1, 2)));
            Assert.False(a.Equals((object)"1 2"));
            Assert.Equal(a.GetHashCode(), new Vector2d(1, 2).GetHashCode());
            Assert.True(new Vector2d(0, 0) == new Vector2d(-0.0, -0.0));
            Assert.Equal(new Vector2d(0, 0).GetHashCode(), new Vector2d(-0.0, -0.0).GetHashCode());
            Assert.False(new Vector2d(double.NaN, 0) == new Vector2d(double.NaN, 0));
        }

        [Fact]
        public void ToString_IsInvariantShortestRoundTrip()
        {
            Assert.Equal("1 2", new Vector2d(1, 2).ToString());
            Assert.Equal("0.1 -0.5", new Vector2d(0.1, -0.5).ToString());
            Assert.Equal("0 0", new Vector2d(-0.0, -0.0).ToString());
            Assert.Equal("0.30000000000000004 1E-06", new Vector2d(0.1 + 0.2, 1e-6).ToString());
            MathTestHelpers.WithCulture("de-DE", () => Assert.Equal("1.5 2.5", new Vector2d(1.5, 2.5).ToString()));
        }

        [Theory]
        [InlineData("1 2", 1, 2)]
        [InlineData("  1\t2  ", 1, 2)]
        [InlineData("1\n2", 1, 2)]
        [InlineData("1\r\n\t-2.5e1", 1, -25)]
        [InlineData("+.5 -5.", 0.5, -5)]
        [InlineData("1 2 3", 1, 2)]
        public void Parse_ReadsTwoNumbers(string text, double x, double y)
        {
            Assert.Equal(new Vector2d(x, y), Vector2d.Parse(text));
        }

        [Theory]
        [InlineData("")]
        [InlineData("1")]
        [InlineData("a b")]
        [InlineData("1 b")]
        [InlineData("1,5 2")]
        [InlineData("1,000 2")]
        [InlineData("0x1 2")]
        public void Parse_InvalidText_ThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => Vector2d.Parse(text));
        }

        [Fact]
        public void Parse_OutOfRange_IsInfinity()
        {
            var v = Vector2d.Parse("1e400 -1e400");
            Assert.True(double.IsPositiveInfinity(v.X));
            Assert.True(double.IsNegativeInfinity(v.Y));
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void ParseAndToString_AreCultureIndependent(string culture)
        {
            MathTestHelpers.WithCulture(culture, () =>
            {
                Assert.Equal(new Vector2d(0.5, 1234.5), Vector2d.Parse("0.5 1234.5"));
                Assert.Throws<FormatException>(() => Vector2d.Parse("0,5 1"));
            });
        }

        [Fact]
        public void ToString_ThenParse_RoundTrips()
        {
            var v = new Vector2d(1.0 / 3, -2.0 / 7);
            Assert.Equal(v, Vector2d.Parse(v.ToString()));
        }
    }

    public class Vector2iTests
    {
        [Fact]
        public void ConstructionAndConstants()
        {
            Assert.Equal(new Vector2i(0, 0), Vector2i.Zero);
            var v = new Vector2i(3, -4);
            Assert.Equal(3, v.X);
            Assert.Equal(-4, v.Y);
            v.X = 7;
            v.Y = 8;
            Assert.Equal(new Vector2i(7, 8), v);
        }

        [Fact]
        public void Arithmetic()
        {
            Assert.Equal(new Vector2i(4, 6), new Vector2i(1, 2) + new Vector2i(3, 4));
            Assert.Equal(new Vector2i(-2, -2), new Vector2i(1, 2) - new Vector2i(3, 4));
        }

        [Fact]
        public void Equality_Hash_ToString()
        {
            var a = new Vector2i(1, 2);
            Assert.True(a == new Vector2i(1, 2));
            Assert.True(a != new Vector2i(2, 2));
            Assert.True(a != new Vector2i(1, 3));
            Assert.True(a.Equals((object)new Vector2i(1, 2)));
            Assert.False(a.Equals((object)"1 2"));
            Assert.Equal(a.GetHashCode(), new Vector2i(1, 2).GetHashCode());
            Assert.Equal("1 -2", new Vector2i(1, -2).ToString());
            MathTestHelpers.WithCulture("ar-SA", () => Assert.Equal("1234 5", new Vector2i(1234, 5).ToString()));
        }
    }
}
