// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// NumberFormat: culture-independent shortest round-trip text and parsing that is the same on Mono and .NET.

using System;
using System.Collections.Generic;
using System.Globalization;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class NumberFormatTests
    {
        private static readonly string[] Cultures = { "invariant", "de-DE", "tr-TR", "fr-FR", "ar-SA" };

        private static void InEveryCulture(Action action)
        {
            action();
            foreach (var culture in Cultures)
            {
                if (culture == "invariant") continue;
                MathTestHelpers.WithCulture(culture, action);
            }
        }

        private static long Bits(double d) => BitConverter.DoubleToInt64Bits(d);

        private static bool SameBits(double a, double b) => Bits(a) == Bits(b) || (double.IsNaN(a) && double.IsNaN(b));

        // ---- Format(double) ------------------------------------------------------------------------------

        public static IEnumerable<object[]> DoubleTable() => new[]
        {
            new object[] { 0.0, "0" },
            new object[] { -0.0, "0" },
            new object[] { 1.0, "1" },
            new object[] { -1.0, "-1" },
            new object[] { 0.1, "0.1" },
            new object[] { -0.1, "-0.1" },
            new object[] { 1.0 / 3, "0.3333333333333333" },
            new object[] { 2.0 / 3, "0.6666666666666666" },
            new object[] { 0.1 + 0.2, "0.30000000000000004" },
            new object[] { 1e-6, "1E-06" },
            new object[] { 1e-5, "1E-05" },
            new object[] { 0.0001, "0.0001" },
            new object[] { 0.00001234, "1.234E-05" },
            new object[] { 1e14, "100000000000000" },
            new object[] { 1e15, "1E+15" },
            new object[] { 1e16, "1E+16" },
            new object[] { 1e21, "1E+21" },
            new object[] { 123456789012345.0, "123456789012345" },
            new object[] { 1234567890123456.0, "1234567890123456" },
            new object[] { 12345678901234567.0, "12345678901234568" },
            new object[] { 100.0, "100" },
            new object[] { 1e100, "1E+100" },
            new object[] { 1.5e300, "1.5E+300" },
            new object[] { double.MaxValue, "1.7976931348623157E+308" },
            new object[] { double.MinValue, "-1.7976931348623157E+308" },
            new object[] { double.Epsilon, "4.94065645841247E-324" },
            new object[] { -double.Epsilon, "-4.94065645841247E-324" },
            new object[] { 2.2250738585072014E-308, "2.2250738585072014E-308" },
            new object[] { System.Math.PI, "3.141592653589793" },
            new object[] { System.Math.E, "2.718281828459045" },
            new object[] { System.Math.PI / 2, "1.5707963267948966" },
            new object[] { 9007199254740993.0, "9007199254740992" },
            new object[] { 9007199254740991.0, "9007199254740991" },
            new object[] { 4.35, "4.35" },
            new object[] { 2.675, "2.675" },
            new object[] { 1.005, "1.005" },
            new object[] { 0.5, "0.5" },
            new object[] { 1234.5678, "1234.5678" },
            new object[] { -555.814, "-555.814" },
            new object[] { 5e-324, "4.94065645841247E-324" },
            new object[] { double.PositiveInfinity, "Infinity" },
            new object[] { double.NegativeInfinity, "-Infinity" },
            new object[] { double.NaN, "NaN" },
        };

        [Theory]
        [MemberData(nameof(DoubleTable))]
        public void Format_Double_GivesTheExactText_AndParsesBackBitExactly(double value, string expected)
        {
            InEveryCulture(() =>
            {
                var text = NumberFormat.Format(value);
                Assert.Equal(expected, text);
                if (double.IsNaN(value)) return;
                // "-0" prints as "0": the sign of zero is the one thing the text does not keep.
                if (value == 0) { Assert.True(NumberFormat.TryParse(text, out var zero)); Assert.Equal(0.0, zero); return; }
                Assert.True(NumberFormat.TryParse(text, out var back));
                Assert.Equal(Bits(value), Bits(back));
            });
        }

        [Fact]
        public void Format_Double_UsesTheShortestOfFifteenToSeventeenDigits()
        {
            // 15 digits suffice: 0.1; 16 are needed: 1/3; 17 are needed: 0.1 + 0.2.
            Assert.Equal(1, NumberFormat.Format(0.1).Length - 2);
            Assert.Equal(16, NumberFormat.Format(1.0 / 3).Length - 2);
            Assert.Equal(17, NumberFormat.Format(0.1 + 0.2).Length - 2);
        }

        [Fact]
        public void Format_Double_RoundTripsRandomBitPatterns()
        {
            var rng = new Random(2024);
            var buffer = new byte[8];
            for (int i = 0; i < 5000; i++)
            {
                rng.NextBytes(buffer);
                double d = BitConverter.ToDouble(buffer, 0);
                if (double.IsNaN(d) || double.IsInfinity(d) || d == 0) continue;
                var text = NumberFormat.Format(d);
                Assert.True(NumberFormat.TryParse(text, out var back), text);
                Assert.Equal(Bits(d), Bits(back));
                Assert.DoesNotContain(",", text);
            }
        }

        [Fact]
        public void Format_Double_RoundTripsRandomDecimalsAsTheyWereWritten()
        {
            var rng = new Random(77);
            for (int i = 0; i < 2000; i++)
            {
                int digits = rng.Next(1, 7);
                double d = System.Math.Round((rng.NextDouble() - 0.5) * 2000, digits);
                var written = d.ToString("R", CultureInfo.InvariantCulture);
                Assert.Equal(written.Contains("E") ? NumberFormat.Format(d) : written, NumberFormat.Format(d));
            }
        }

        [Fact]
        public void Format_Double_NeverContainsAGroupOrDecimalCommaInAnyCulture()
        {
            InEveryCulture(() =>
            {
                foreach (var d in new[] { 1234567.891, -0.001234, 1e-10, 12345.5 })
                {
                    var t = NumberFormat.Format(d);
                    Assert.DoesNotContain(",", t);
                    Assert.DoesNotContain(" ", t);
                    Assert.Equal(d, double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture));
                }
            });
        }

        // ---- Format(float) -------------------------------------------------------------------------------

        public static IEnumerable<object[]> FloatTable() => new[]
        {
            new object[] { 0f, "0" },
            new object[] { -0f, "0" },
            new object[] { 1f, "1" },
            new object[] { -1f, "-1" },
            new object[] { 0.1f, "0.1" },
            new object[] { 0.2f, "0.2" },
            new object[] { 0.5f, "0.5" },
            new object[] { 1f / 3f, "0.33333334" },
            new object[] { (float)System.Math.E, "2.7182817" },
            new object[] { (float)System.Math.PI, "3.1415927" },
            new object[] { 1e-6f, "1E-06" },
            new object[] { 1e10f, "1E+10" },
            new object[] { 16777216f, "16777216" },
            new object[] { 16777217f, "16777216" },
            new object[] { 123456.789f, "123456.79" },
            new object[] { 100f, "100" },
            new object[] { 100000f, "100000" },
            new object[] { 1000000f, "1E+06" },
            new object[] { 1e-3f, "0.001" },
            new object[] { 0.75f, "0.75" },
            new object[] { 255f / 256f, "0.99609375" },
            new object[] { float.MaxValue, "3.4028235E+38" },
            new object[] { float.MinValue, "-3.4028235E+38" },
            new object[] { float.Epsilon, "1.4013E-45" },
            new object[] { 1.17549435E-38f, "1.1754944E-38" },
            new object[] { float.PositiveInfinity, "Infinity" },
            new object[] { float.NegativeInfinity, "-Infinity" },
            new object[] { float.NaN, "NaN" },
        };

        [Theory]
        [MemberData(nameof(FloatTable))]
        public void Format_Float_GivesTheExactText_AndParsesBackBitExactly(float value, string expected)
        {
            InEveryCulture(() =>
            {
                var text = NumberFormat.Format(value);
                Assert.Equal(expected, text);
                if (float.IsNaN(value) || value == 0f) return;
                Assert.True(float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var back), text);
                Assert.Equal(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(back));
            });
        }

        [Fact]
        public void Format_Float_RoundTripsRandomBitPatterns()
        {
            var rng = new Random(31);
            var buffer = new byte[4];
            for (int i = 0; i < 5000; i++)
            {
                rng.NextBytes(buffer);
                float f = BitConverter.ToSingle(buffer, 0);
                if (float.IsNaN(f) || float.IsInfinity(f) || f == 0f) continue;
                var text = NumberFormat.Format(f);
                Assert.True(float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var back), text);
                Assert.Equal(BitConverter.SingleToInt32Bits(f), BitConverter.SingleToInt32Bits(back));
                // shortest of G6..G9
                Assert.True(CountDigits(text) <= 9, text);
            }
        }

        private static int CountDigits(string text)
        {
            int e = text.IndexOf('E');
            var mantissa = e >= 0 ? text.Substring(0, e) : text;
            int digits = 0;
            bool leading = true;
            foreach (var c in mantissa)
            {
                if (c < '0' || c > '9') continue;
                if (leading && c == '0') continue;
                leading = false;
                digits++;
            }
            return digits;
        }

        [Fact]
        public void Format_Float_IsNotLongerThanNecessary()
        {
            // 0.1f needs one digit, not the nine of the exact binary value.
            Assert.Equal("0.1", NumberFormat.Format(0.1f));
            for (int i = 1; i <= 100; i++)
            {
                float f = i / 10f;
                Assert.Equal((i / 10.0).ToString("R", CultureInfo.InvariantCulture), NumberFormat.Format(f));
            }
        }

        // ---- TryParse ------------------------------------------------------------------------------------

        public static IEnumerable<object[]> ParseTable() => new[]
        {
            new object[] { "0", 0.0 },
            new object[] { "1", 1.0 },
            new object[] { "-1", -1.0 },
            new object[] { "+5", 5.0 },
            new object[] { "1.5", 1.5 },
            new object[] { ".5", 0.5 },
            new object[] { "5.", 5.0 },
            new object[] { "-.5", -0.5 },
            new object[] { "1e3", 1000.0 },
            new object[] { "1E3", 1000.0 },
            new object[] { "1e+3", 1000.0 },
            new object[] { "1e-3", 0.001 },
            new object[] { "1.5E+2", 150.0 },
            new object[] { " 3.5 ", 3.5 },
            new object[] { "\t3.5\n", 3.5 },
            new object[] { "  -2.25e1  ", -22.5 },
            new object[] { "0.1", 0.1 },
            new object[] { "4.35", 4.35 },
            new object[] { "1.7976931348623157E+308", double.MaxValue },
            new object[] { "-1.7976931348623157E+308", double.MinValue },
            new object[] { "4.94065645841247E-324", double.Epsilon },
            new object[] { "5e-324", double.Epsilon },
            new object[] { "1e-400", 0.0 },
            new object[] { "inf", double.PositiveInfinity },
            new object[] { "INF", double.PositiveInfinity },
            new object[] { "Inf", double.PositiveInfinity },
            new object[] { "+inf", double.PositiveInfinity },
            new object[] { "-inf", double.NegativeInfinity },
            new object[] { "infinity", double.PositiveInfinity },
            new object[] { "Infinity", double.PositiveInfinity },
            new object[] { "-Infinity", double.NegativeInfinity },
            new object[] { "+INFINITY", double.PositiveInfinity },
            new object[] { "  -inf  ", double.NegativeInfinity },
            new object[] { "1e400", double.PositiveInfinity },
            new object[] { "-1e400", double.NegativeInfinity },
            new object[] { "1e999999999999", double.PositiveInfinity },
            new object[] { "-1e999999999999", double.NegativeInfinity },
            new object[] { "1" + new string('0', 400), double.PositiveInfinity },
        };

        [Theory]
        [MemberData(nameof(ParseTable))]
        public void TryParse_Table(string text, double expected)
        {
            InEveryCulture(() =>
            {
                Assert.True(NumberFormat.TryParse(text, out var value), text);
                Assert.Equal(Bits(expected), Bits(value));
            });
        }

        [Theory]
        [InlineData("NaN")]
        [InlineData("nan")]
        [InlineData("NAN")]
        [InlineData("+nan")]
        [InlineData("-nan")]
        [InlineData("  nan  ")]
        public void TryParse_NaN(string text)
        {
            InEveryCulture(() =>
            {
                Assert.True(NumberFormat.TryParse(text, out var value));
                Assert.True(double.IsNaN(value));
            });
        }

        [Theory]
        [InlineData("-0")]
        [InlineData("-0.0")]
        [InlineData("  -0  ")]
        [InlineData("-0e5")]
        [InlineData("-1e-400")]
        [InlineData("-.0")]
        public void TryParse_KeepsTheSignOfNegativeZero(string text)
        {
            InEveryCulture(() =>
            {
                Assert.True(NumberFormat.TryParse(text, out var value));
                Assert.Equal(0.0, value);
                Assert.True(double.IsNegative(value), text);
            });
        }

        [Theory]
        [InlineData("0")]
        [InlineData("+0")]
        [InlineData("0.0")]
        [InlineData("1e-400")]
        public void TryParse_PositiveZero_HasNoSign(string text)
        {
            Assert.True(NumberFormat.TryParse(text, out var value));
            Assert.False(double.IsNegative(value));
        }

        [Theory]
        [InlineData("1,5")]
        [InlineData("1,000")]
        [InlineData("1,000.5")]
        [InlineData("0,5")]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t\n")]
        [InlineData("0x10")]
        [InlineData("0X1F")]
        [InlineData("abc")]
        [InlineData("1abc")]
        [InlineData("abc1")]
        [InlineData("1 2")]
        [InlineData("1e")]
        [InlineData("1e+")]
        [InlineData("e5")]
        [InlineData("-")]
        [InlineData("+")]
        [InlineData(".")]
        [InlineData("--1")]
        [InlineData("+-1")]
        [InlineData("- 1")]
        [InlineData("- inf")]
        [InlineData("infinit")]
        [InlineData("infx")]
        [InlineData("na")]
        [InlineData("nann")]
        [InlineData("1..2")]
        [InlineData("1.2.3")]
        [InlineData("1_000")]
        [InlineData("1/2")]
        [InlineData("1;2")]
        [InlineData("∞")]
        [InlineData("(1)")]
        [InlineData("$1")]
        [InlineData("1%")]
        public void TryParse_InvalidText_ReturnsFalse(string text)
        {
            InEveryCulture(() =>
            {
                Assert.False(NumberFormat.TryParse(text, out var value), text);
                Assert.Equal(0.0, value);
            });
        }

        [Fact]
        public void TryParse_Null_ReturnsFalse()
        {
            Assert.False(NumberFormat.TryParse(null, out var value));
            Assert.Equal(0.0, value);
        }

        [Fact]
        public void TryParse_IgnoresTheCurrentCulture()
        {
            foreach (var culture in new[] { "de-DE", "tr-TR", "fr-FR", "ar-SA", "ru-RU" })
            {
                MathTestHelpers.WithCulture(culture, () =>
                {
                    Assert.True(NumberFormat.TryParse("1234.5", out var v));
                    Assert.Equal(1234.5, v);
                    Assert.False(NumberFormat.TryParse("1234,5", out _));
                    Assert.True(NumberFormat.TryParse("INF", out var inf));
                    Assert.True(double.IsPositiveInfinity(inf));
                });
            }
        }

        [Fact]
        public void TryParse_FormatOfAnyDoubleParsesBack_InAnyCulture()
        {
            var values = new[]
            {
                0.1, 1.0 / 3, 0.1 + 0.2, 1e-6, 1e15, 1e21, double.MaxValue, double.MinValue, double.Epsilon,
                System.Math.PI, System.Math.E, 9007199254740993.0, 4.35, 2.675, -123.456e-7,
            };
            InEveryCulture(() =>
            {
                foreach (var v in values)
                {
                    Assert.True(NumberFormat.TryParse(NumberFormat.Format(v), out var back));
                    Assert.Equal(Bits(v), Bits(back));
                }
            });
        }

        // ---- Through the math types ----------------------------------------------------------------------

        [Fact]
        public void MathTypes_UseTheSameText()
        {
            InEveryCulture(() =>
            {
                Assert.Equal("0.30000000000000004 1E-06", new Vector2d(0.1 + 0.2, 1e-6).ToString());
                Assert.Equal("0.30000000000000004 1E-06 1E+21", new Vector3d(0.1 + 0.2, 1e-6, 1e21).ToString());
                Assert.Equal("1.5707963267948966", new Angle(System.Math.PI / 2).ToString());
                Assert.Equal("0.1 2.7182817 0.33333334 1", new Color(0.1f, (float)System.Math.E, 1f / 3f, 1f).ToString());
            });
        }
    }
}
