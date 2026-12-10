// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0

#nullable enable

using System;

namespace SDFormat.Math
{
    /// <summary>
    /// Culture-invariant number text that is the same on every runtime.
    /// </summary>
    /// <remarks>
    /// The default double/float formatting and "R" differ between .NET Core 3.0+ (shortest round-trip) and Mono,
    /// which Unity runs: Mono prints 15 significant digits by default, losing precision (1/3 -> 0.333333333333333),
    /// and its "R" is not the shortest form (1e15 -> 1E+15, pi -> 3.1415926535897931). This picks the shortest of
    /// G15/G16/G17 (G6..G9 for float) that parses back to the same value, so both runtimes write the same text and
    /// the value is never lost. Negative zero is written as "0".
    /// </remarks>
    public static class NumberFormat
    {
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>Shortest of G15/G16/G17 that round-trips; non-finite values as the invariant culture writes them.</summary>
        public static string Format(double value)
        {
            if (value == 0.0) return "0";
            if (double.IsNaN(value) || double.IsInfinity(value)) return value.ToString(Inv);
            for (int precision = 15; precision < 17; precision++)
            {
                var text = value.ToString(PrecisionFormats[precision], Inv);
                if (double.TryParse(text, System.Globalization.NumberStyles.Float, Inv, out var back) && back == value)
                    return text;
            }
            return value.ToString("G17", Inv);
        }

        /// <summary>Shortest of G6..G9 that round-trips as a float.</summary>
        public static string Format(float value)
        {
            if (value == 0f) return "0";
            if (float.IsNaN(value) || float.IsInfinity(value)) return value.ToString(Inv);
            // Digits come from the exact double value: Mono's float formatting rounds wrongly at 8 digits
            // ((float)Math.E -> 2.7182818 instead of 2.7182817).
            double wide = value;
            for (int precision = 6; precision < 9; precision++)
            {
                var text = wide.ToString(PrecisionFormats[precision], Inv);
                if (float.TryParse(text, System.Globalization.NumberStyles.Float, Inv, out var back) && back == value)
                    return text;
            }
            return wide.ToString("G9", Inv);
        }

        /// <summary>
        /// Culture-invariant double parse that behaves the same on Mono and .NET Core 3.0+: out-of-range text is
        /// ±infinity (Mono throws), "-0" keeps its sign (Mono drops it), and "inf"/"nan" with an optional sign are
        /// accepted, as std::stod does.
        /// </summary>
        public static bool TryParse(string? text, out double value)
        {
            value = 0.0;
            if (text == null) return false;
            var t = text.Trim();
            var negative = t.StartsWith("-", StringComparison.Ordinal);
            var unsigned = t.StartsWith("-", StringComparison.Ordinal) || t.StartsWith("+", StringComparison.Ordinal)
                ? t.Substring(1) : t;
            if (unsigned.Equals("inf", StringComparison.OrdinalIgnoreCase) ||
                unsigned.Equals("infinity", StringComparison.OrdinalIgnoreCase))
            {
                value = negative ? double.NegativeInfinity : double.PositiveInfinity;
                return true;
            }
            if (unsigned.Equals("nan", StringComparison.OrdinalIgnoreCase))
            {
                value = double.NaN;
                return true;
            }
            try
            {
                value = double.Parse(t, System.Globalization.NumberStyles.Float, Inv);
            }
            catch (OverflowException)
            {
                value = negative ? double.NegativeInfinity : double.PositiveInfinity;
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
            if (value == 0.0 && negative) value = -0.0;
            return true;
        }

        /// <summary>
        /// Parse one number token for the vector, quaternion and color parsers: <see cref="TryParse(string?, out double)"/>
        /// semantics (invariant, no thousands separators, overflow is infinity), <see cref="FormatException"/> otherwise.
        /// </summary>
        internal static double ParseToken(string token)
        {
            if (!TryParse(token, out var value))
                throw new FormatException($"'{token}' is not a number");
            return value;
        }

        /// <summary>As <see cref="ParseToken"/>, for float components (parsed directly, not via double, to avoid double rounding).</summary>
        internal static float ParseFloatToken(string token)
        {
            if (float.TryParse(token, System.Globalization.NumberStyles.Float, Inv, out var f))
                return f == 0f && token.TrimStart().StartsWith("-", StringComparison.Ordinal) ? -0f : f;
            return (float)ParseToken(token);
        }

        /// <summary>Split on any white space (spaces, tabs, line breaks), dropping empty entries.</summary>
        internal static string[] SplitWhiteSpace(string text) =>
            text.Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        /// Hash of a double in which 0.0 and -0.0 agree, as <c>==</c> does (Mono hashes the bits, .NET Core normalizes).
        /// </summary>
        internal static int Hash(double value) => (value + 0.0).GetHashCode();

        private static readonly string[] PrecisionFormats =
        {
            "G0", "G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9",
            "G10", "G11", "G12", "G13", "G14", "G15", "G16", "G17",
        };
    }

    /// <summary>
    /// An RGBA color with float components [0, 1]. Replaces gz::math::Color.
    /// </summary>
    public struct Color : IEquatable<Color>
    {
        public float R { get; set; }
        public float G { get; set; }
        public float B { get; set; }
        public float A { get; set; }

        public static readonly Color White = new(1f, 1f, 1f, 1f);
        public static readonly Color Black = new(0f, 0f, 0f, 1f);

        public Color(float r, float g, float b, float a = 1f)
        {
            R = r; G = g; B = b; A = a;
        }

        public static bool operator ==(Color a, Color b) => a.Equals(b);
        public static bool operator !=(Color a, Color b) => !a.Equals(b);

        public bool Equals(Color other) =>
            R == other.R && G == other.G && B == other.B && A == other.A;
        public override bool Equals(object? obj) => obj is Color c && Equals(c);
        public override int GetHashCode() => HashCode.Combine(R + 0f, G + 0f, B + 0f, A + 0f);
        public override string ToString() => $"{NumberFormat.Format(R)} {NumberFormat.Format(G)} {NumberFormat.Format(B)} {NumberFormat.Format(A)}";

        public static Color Parse(string s)
        {
            var parts = NumberFormat.SplitWhiteSpace(s);
            if (parts.Length < 3)
                throw new FormatException($"Cannot parse Color from '{s}'");
            float a = parts.Length >= 4 ? NumberFormat.ParseFloatToken(parts[3]) : 1f;
            return new Color(NumberFormat.ParseFloatToken(parts[0]), NumberFormat.ParseFloatToken(parts[1]), NumberFormat.ParseFloatToken(parts[2]), a);
        }
    }

    /// <summary>
    /// Represents an angle in radians. Replaces gz::math::Angle.
    /// </summary>
    public struct Angle : IEquatable<Angle>, IComparable<Angle>
    {
        /// <summary>The angle in radians.</summary>
        public double Radians { get; set; }

        public static readonly Angle Zero = new(0);

        public Angle(double radians) => Radians = radians;

        /// <summary>Create from degrees.</summary>
        public static Angle FromDegrees(double degrees) =>
            new(degrees * System.Math.PI / 180.0);

        /// <summary>Get value in degrees.</summary>
        public double Degrees => Radians * 180.0 / System.Math.PI;

        public static bool operator ==(Angle a, Angle b) => a.Radians == b.Radians;
        public static bool operator !=(Angle a, Angle b) => a.Radians != b.Radians;
        public static bool operator <(Angle a, Angle b) => a.Radians < b.Radians;
        public static bool operator >(Angle a, Angle b) => a.Radians > b.Radians;
        public static Angle operator +(Angle a, Angle b) => new(a.Radians + b.Radians);
        public static Angle operator -(Angle a, Angle b) => new(a.Radians - b.Radians);

        public bool Equals(Angle other) => Radians == other.Radians;
        public override bool Equals(object? obj) => obj is Angle a && Equals(a);
        public override int GetHashCode() => NumberFormat.Hash(Radians);
        public int CompareTo(Angle other) => Radians.CompareTo(other.Radians);
        public override string ToString() => NumberFormat.Format(Radians);
    }

    /// <summary>
    /// Represents a temperature value in Kelvin. Replaces gz::math::Temperature.
    /// </summary>
    public struct Temperature : IEquatable<Temperature>
    {
        /// <summary>Temperature in Kelvin.</summary>
        public double Kelvin { get; set; }

        public Temperature(double kelvin) => Kelvin = kelvin;

        public double Celsius => Kelvin - 273.15;
        public static Temperature FromCelsius(double c) => new(c + 273.15);
        public double Fahrenheit => Celsius * 9.0 / 5.0 + 32;
        public static Temperature FromFahrenheit(double f) => new((f - 32) * 5.0 / 9.0 + 273.15);

        public static bool operator ==(Temperature a, Temperature b) => a.Kelvin == b.Kelvin;
        public static bool operator !=(Temperature a, Temperature b) => a.Kelvin != b.Kelvin;

        public bool Equals(Temperature other) => Kelvin == other.Kelvin;
        public override bool Equals(object? obj) => obj is Temperature t && Equals(t);
        public override int GetHashCode() => NumberFormat.Hash(Kelvin);
        public override string ToString() => NumberFormat.Format(Kelvin);
    }

    /// <summary>
    /// An axis-aligned bounding box. Replaces gz::math::AxisAlignedBox.
    /// </summary>
    public struct AxisAlignedBox
    {
        public Vector3d Min { get; set; }
        public Vector3d Max { get; set; }

        public AxisAlignedBox(Vector3d min, Vector3d max)
        {
            Min = min;
            Max = max;
        }

        public Vector3d Size => Max - Min;
        public Vector3d Center => (Min + Max) * 0.5;
    }

    /// <summary>
    /// Inertial properties (mass, pose, moment of inertia). Replaces gz::math::Inertiald.
    /// </summary>
    public class Inertial
    {
        /// <summary>Mass in kg.</summary>
        public double Mass { get; set; }

        /// <summary>Pose of the center of mass.</summary>
        public Pose3d Pose { get; set; } = Pose3d.Zero;

        /// <summary>Moment of inertia Ixx.</summary>
        public double Ixx { get; set; }
        /// <summary>Moment of inertia Iyy.</summary>
        public double Iyy { get; set; }
        /// <summary>Moment of inertia Izz.</summary>
        public double Izz { get; set; }
        /// <summary>Product of inertia Ixy.</summary>
        public double Ixy { get; set; }
        /// <summary>Product of inertia Ixz.</summary>
        public double Ixz { get; set; }
        /// <summary>Product of inertia Iyz.</summary>
        public double Iyz { get; set; }
    }

    /// <summary>
    /// Spherical coordinates. Replaces gz::math::SphericalCoordinates.
    /// </summary>
    public class SphericalCoordinates
    {
        /// <summary>Surface type.</summary>
        public enum SurfaceType
        {
            EarthWgs84
        }

        public SurfaceType Surface { get; set; } = SurfaceType.EarthWgs84;
        public string WorldFrameOrientation { get; set; } = "ENU";
        public double LatitudeDeg { get; set; }
        public double LongitudeDeg { get; set; }
        public double ElevationM { get; set; }
        public double HeadingDeg { get; set; }
    }

    /// <summary>
    /// SDF Time representation.
    /// </summary>
    public struct SdfTime : IEquatable<SdfTime>
    {
        public int Seconds { get; set; }
        public int Nanoseconds { get; set; }

        public SdfTime(int sec, int nsec) { Seconds = sec; Nanoseconds = nsec; }

        public double ToDouble() => Seconds + Nanoseconds / 1_000_000_000.0;

        public bool Equals(SdfTime other) =>
            Seconds == other.Seconds && Nanoseconds == other.Nanoseconds;
        public override bool Equals(object? obj) => obj is SdfTime t && Equals(t);
        public override int GetHashCode() => HashCode.Combine(Seconds, Nanoseconds);
        public override string ToString() => System.FormattableString.Invariant($"{Seconds} {Nanoseconds}");

        public static bool operator ==(SdfTime a, SdfTime b) => a.Equals(b);
        public static bool operator !=(SdfTime a, SdfTime b) => !a.Equals(b);
    }
}
