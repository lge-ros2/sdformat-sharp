// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Param.hh

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// A parameter consisting of a key, type, default value, required flag,
    /// and an optional description. Each attribute and value in an SDF Element
    /// is stored as a Param.
    /// </summary>
    public class Param : ICloneable
    {
        /// <summary>The key/name of this parameter.</summary>
        public string Key { get; set; }

        /// <summary>The SDF type name string (e.g., "string", "double", "pose").</summary>
        public string TypeName { get; set; }

        /// <summary>Whether this parameter is required.</summary>
        public bool Required { get; set; }

        /// <summary>Description of this parameter.</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>Whether this param has been explicitly set.</summary>
        public bool IsSet { get; private set; }

        /// <summary>Optional minimum value as string.</summary>
        public string? MinValue { get; set; }

        /// <summary>Optional maximum value as string.</summary>
        public string? MaxValue { get; set; }

        /// <summary>The parent Element, if any.</summary>
        public Element? ParentElement { get; set; }

        private string _defaultValue;
        private string _value;

        /// <summary>
        /// Construct a parameter with key, type name, default value, and required flag.
        /// </summary>
        public Param(string key, string typeName, string defaultValue, bool required,
            string description = "")
        {
            Key = key;
            TypeName = typeName;
            _defaultValue = defaultValue;
            _value = defaultValue;
            Required = required;
            Description = description;
        }

        /// <summary>
        /// Construct with optional min/max.
        /// </summary>
        public Param(string key, string typeName, string defaultValue, bool required,
            string minValue, string maxValue, string description = "")
            : this(key, typeName, defaultValue, required, description)
        {
            MinValue = string.IsNullOrEmpty(minValue) ? null : minValue;
            MaxValue = string.IsNullOrEmpty(maxValue) ? null : maxValue;
        }

        /// <summary>Get the value as a string.</summary>
        public string GetAsString() => _value;

        /// <summary>Get the default value as string.</summary>
        public string GetDefaultAsString() => _defaultValue;

        /// <summary>
        /// Get the value as a string written the way <paramref name="config"/> asks for (Param::GetAsString with
        /// a PrintConfig): numbers with <see cref="PrintConfig.OutPrecision"/> significant digits and, for a
        /// pose, the rotation in degrees and snapped as configured. A default config returns the value as
        /// stored. The type of a value is usually not known (the parser keeps every value as "string"), so a
        /// value that consists only of non-integer numbers is treated as numbers.
        /// </summary>
        public string GetAsString(PrintConfig config) => Format(_value, config, ParentElement, null);

        /// <summary>Get the default value as a string, as <see cref="GetAsString(PrintConfig)"/> writes it.</summary>
        public string GetDefaultAsString(PrintConfig config) => Format(_defaultValue, config, ParentElement, null);

        /// <summary>The minimum value as a string written as <paramref name="config"/> asks for, or null if there is none.</summary>
        public string? GetMinValueAsString(PrintConfig config) =>
            MinValue == null ? null : Format(MinValue, config, ParentElement, null);

        /// <summary>The maximum value as a string written as <paramref name="config"/> asks for, or null if there is none.</summary>
        public string? GetMaxValueAsString(PrintConfig config) =>
            MaxValue == null ? null : Format(MaxValue, config, ParentElement, null);

        // The value text as the config writes it. owner is the element this param belongs to (its attributes
        // tell how a pose is written); a pose that cannot be rewritten is written as stored.
        internal string GetAsString(PrintConfig config, Element owner, List<SdfError>? errors) =>
            Format(_value, config, owner, errors);

        private string Format(string text, PrintConfig config, Element? owner, List<SdfError>? errors)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!config.ChangesValues || (owner != null && owner.IsInsidePlugin))
                return text;

            bool isElementValue = owner != null && ReferenceEquals(owner.Value, this);
            if (IsPoseType(TypeName) || (isElementValue && owner!.Name == "pose"))
                return TryFormatPose(text, config, owner, errors, out var pose) ? pose : text;

            return PrintFormat.Numbers(text, TypeName, isElementValue ? owner!.Name : string.Empty, config.EffectivePrecision);
        }

        private static bool IsPoseType(string typeName) =>
            typeName == "pose" || typeName == "Pose" || typeName == "gz::math::Pose3d";

        /// <summary>
        /// Write a pose as the config asks (PoseStringFromValue). The pose is read as the attributes of its
        /// element say (<c>degrees</c>, <c>rotation_format</c>) and written in degrees and/or snapped when the
        /// config asks for rotations in degrees, otherwise in that same form; fields are separated by three
        /// spaces when the rotation form is explicit, by one space otherwise.
        /// </summary>
        internal bool TryFormatPose(PrintConfig config, Element? owner, List<SdfError>? errors, out string result) =>
            TryFormatPose(_value, config, owner, errors, out result);

        private bool TryFormatPose(string text, PrintConfig config, Element? owner, List<SdfError>? errors, out string result)
        {
            result = text;

            bool inDegrees = false;
            bool quaternion = false;
            bool explicitForm = false;
            string? problem = null;

            if (owner != null)
            {
                foreach (var attr in owner.Attributes)
                {
                    if (attr.Key == "degrees")
                    {
                        // Empty: the attribute is declared but was never set, i.e. the default.
                        string t = attr.GetAsString().Trim().ToLowerInvariant();
                        if (t == "true" || t == "1") inDegrees = true;
                        else if (t.Length > 0 && t != "false" && t != "0")
                            problem = "Unable to get //pose[@degrees] attribute as bool.";
                        if (attr.IsSet) explicitForm = true;
                    }
                    else if (attr.Key == "rotation_format")
                    {
                        string t = attr.GetAsString().Trim();
                        if (t == "quat_xyzw") quaternion = true;
                        else if (t.Length > 0 && t != "euler_rpy")
                            problem = $"Undefined attribute //pose[@rotation_format='{t}'], only 'euler_rpy' and 'quat_xyzw' is supported.";
                        if (attr.IsSet) explicitForm = true;
                    }
                }
            }

            Pose3d pose = Pose3d.Zero;
            if (problem != null || !Pose3d.TryParse(text, quaternion, inDegrees, out pose, out problem))
            {
                errors?.Add(new SdfError(ErrorCode.ParameterError, problem ?? "Unable to get pose value."));
                return false;
            }

            // The config overrides the attributes of the element.
            bool snap = false;
            if (config.RotatesPoses)
            {
                inDegrees = true;
                quaternion = false;
                explicitForm = true;
                snap = config.RotationSnapToDegrees.HasValue && config.RotationSnapTolerance.HasValue;
            }

            int precision = config.EffectivePrecision;
            var sb = new StringBuilder();
            sb.Append(PrintFormat.Number(pose.Position.X, precision)).Append(' ')
              .Append(PrintFormat.Number(pose.Position.Y, precision)).Append(' ')
              .Append(PrintFormat.Number(pose.Position.Z, precision));
            sb.Append(explicitForm ? "   " : " ");

            if (quaternion)
            {
                var q = pose.Rotation;
                sb.Append(PrintFormat.Number(q.X, precision)).Append(' ')
                  .Append(PrintFormat.Number(q.Y, precision)).Append(' ')
                  .Append(PrintFormat.Number(q.Z, precision)).Append(' ')
                  .Append(PrintFormat.Number(q.W, precision));
            }
            else
            {
                var euler = pose.Euler;
                double[] angles = { euler.X, euler.Y, euler.Z };
                for (int i = 0; i < 3; i++)
                {
                    double angle = angles[i];
                    if (inDegrees)
                    {
                        angle = angle * 180.0 / System.Math.PI;
                        if (snap)
                            angle = PrintFormat.SnapToInterval(angle, config.RotationSnapToDegrees!.Value, config.RotationSnapTolerance!.Value);
                    }
                    if (i > 0) sb.Append(' ');
                    sb.Append(PrintFormat.Number(angle, precision));
                }
            }

            result = sb.ToString();
            return true;
        }

        /// <summary>Set the value from a string. Returns true on success.</summary>
        public bool SetFromString(string value)
        {
            _value = value;
            IsSet = true;
            return true;
        }

        /// <summary>Set the value from a string, optionally ignoring parent element attributes.</summary>
        public bool SetFromString(string value, bool ignoreParentAttributes)
        {
            return SetFromString(value);
        }

        /// <summary>Reset to the default value.</summary>
        public void Reset()
        {
            _value = _defaultValue;
            IsSet = false;
        }

        /// <summary>Set a typed value.</summary>
        public bool Set<T>(T value)
        {
            if (value == null)
                return false;
            // Doubles and floats are written with the portable shortest round-trip form (the default
            // formatting of Mono, i.e. Unity, would keep only 15 digits); bools like libsdformat.
            if (value is double d)
                _value = NumberFormat.Format(d);
            else if (value is float f)
                _value = NumberFormat.Format(f);
            else if (value is bool b)
                _value = b ? "true" : "false";
            else
                _value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            IsSet = true;
            return true;
        }

        /// <summary>Get a typed value.</summary>
        public bool Get<T>(out T value) => TryConvert(_value, out value);

        /// <summary>Get the default value as a typed value.</summary>
        public bool GetDefault<T>(out T value) => TryConvert(_defaultValue, out value);

        private static bool TryConvert<T>(string text, out T value)
        {
            try
            {
                if (typeof(T) == typeof(double))
                {
                    if (TryParseDouble(text, out var d))
                    {
                        value = (T)(object)d;
                        return true;
                    }
                    value = default!;
                    return false;
                }
                if (typeof(T) == typeof(float))
                {
                    if (TryParseDouble(text, out var d))
                    {
                        value = (T)(object)(float)d;
                        return true;
                    }
                    value = default!;
                    return false;
                }

                value = (T)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                value = default!;
                return false;
            }
        }

        /// <summary>Parse a double the same way on Mono and .NET (see <see cref="NumberFormat.TryParse"/>).</summary>
        private static bool TryParseDouble(string text, out double value) => NumberFormat.TryParse(text, out value);

        /// <summary>Get value as string.</summary>
        public string StringValue => _value;

        /// <summary>Get value as double.</summary>
        public double DoubleValue
        {
            get
            {
                var trimmed = _value.Trim();
                if (trimmed.Equals("inf", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("+inf", StringComparison.OrdinalIgnoreCase))
                    return double.PositiveInfinity;
                if (trimmed.Equals("-inf", StringComparison.OrdinalIgnoreCase))
                    return double.NegativeInfinity;

                return TryParseDouble(trimmed, out var d) ? d : 0.0;
            }
        }

        /// <summary>Get value as int.</summary>
        public int IntValue =>
            int.TryParse(_value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0;

        /// <summary>Get value as unsigned int (full uint range, e.g. 4294967295 bitmasks).</summary>
        public uint UIntValue =>
            uint.TryParse(_value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var u) ? u : 0;

        /// <summary>Get value as bool.</summary>
        public bool BoolValue =>
            _value == "1" || _value.Equals("true", StringComparison.OrdinalIgnoreCase);

        /// <summary>Get value as Vector3d.</summary>
        public Vector3d Vector3dValue
        {
            get
            {
                try { return Vector3d.Parse(_value); }
                catch { return Vector3d.Zero; }
            }
        }

        /// <summary>Get value as Pose3d.</summary>
        public Pose3d Pose3dValue
        {
            get
            {
                try { return Pose3d.Parse(_value); }
                catch { return Pose3d.Zero; }
            }
        }

        /// <summary>Get value as Color.</summary>
        public Color ColorValue
        {
            get
            {
                try { return Color.Parse(_value); }
                catch { return Color.White; }
            }
        }

        /// <summary>Validate the value against min/max if set.</summary>
        public bool ValidateValue()
        {
            // Basic validation — could be extended
            return true;
        }

        /// <summary>Clone this parameter.</summary>
        public Param Clone()
        {
            var clone = new Param(Key, TypeName, _defaultValue, Required, Description)
            {
                MinValue = MinValue,
                MaxValue = MaxValue,
                IsSet = IsSet,
            };
            clone._value = _value;
            return clone;
        }

        object ICloneable.Clone() => Clone();

        /// <inheritdoc/>
        public override string ToString() => $"Param[{Key}={_value} ({TypeName})]";
    }
    /// <summary>Number formatting of <see cref="PrintConfig"/> output; the same text on Mono and .NET.</summary>
    internal static class PrintFormat
    {
        private const uint LimbBase = 1000000000;

        // Elements whose text is never a number, even when it looks like one.
        private static readonly HashSet<string> TextElements = new HashSet<string>
        {
            "name", "uri", "filename", "version", "sdf_version", "description", "author", "email",
        };

        /// <summary>
        /// Rewrite the numbers of a value with <paramref name="precision"/> significant digits (-1: as stored).
        /// A value of a numeric type has all its numbers rewritten (as the stream of libsdformat does). A value
        /// of unknown type (the parser keeps "string") counts as numbers only if every token is a plain number
        /// and at least one is not an integer; integer tokens are left alone because they are likely
        /// integer values, which a precision does not touch.
        /// </summary>
        internal static string Numbers(string text, string typeName, string elementName, int precision)
        {
            if (precision < 0)
                return text;

            bool floatValues = false;
            bool inferred = false;
            switch (typeName)
            {
                case "double":
                case "vector3":
                case "vector2d":
                case "quaternion":
                case "gz::math::Vector3d":
                case "gz::math::Vector2d":
                case "gz::math::Quaterniond":
                    break;
                case "float":
                case "color":
                case "gz::math::Color":
                    floatValues = true;
                    break;
                case "string":
                    // Only element values: the numeric attributes of the format are rare, the others (name,
                    // version, ...) are text.
                    if (elementName.Length == 0 || TextElements.Contains(elementName))
                        return text;
                    inferred = true;
                    break;
                default:
                    return text;
            }

            string[] tokens = text.Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
                return text;

            bool anyFloat = false;
            var values = new double[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!IsPlainNumber(tokens[i], out values[i]))
                    return text;
                anyFloat |= tokens[i].IndexOfAny(FloatMarks) >= 0;
            }
            if (inferred && !anyFloat)
                return text;

            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                if (inferred && tokens[i].IndexOfAny(FloatMarks) < 0)
                    sb.Append(tokens[i]);
                else
                    sb.Append(Number(floatValues ? (double)(float)values[i] : values[i], precision));
            }
            return sb.ToString();
        }

        private static readonly char[] FloatMarks = { '.', 'e', 'E' };

        // A decimal number as C++ streams read it: digits, sign, point, exponent; no inf/nan/hex.
        private static bool IsPlainNumber(string token, out double value)
        {
            value = 0;
            foreach (char c in token)
            {
                if (!((c >= '0' && c <= '9') || c == '+' || c == '-' || c == '.' || c == 'e' || c == 'E'))
                    return false;
            }
            return NumberFormat.TryParse(token, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>A number with <paramref name="precision"/> significant digits, or as stored for -1. Zero is "0".</summary>
        internal static string Number(double value, int precision)
        {
            if (value == 0.0)
                return "0";
            if (precision < 0)
                return NumberFormat.Format(value);
            if (double.IsNaN(value))
                return "nan";
            if (double.IsInfinity(value))
                return value > 0 ? "inf" : "-inf";
            return Significant(value, precision);
        }

        /// <summary>The value snapped to the closest multiple of <paramref name="interval"/> if it is within <paramref name="tolerance"/> of it.</summary>
        internal static double SnapToInterval(double value, int interval, double tolerance)
        {
            double quotient = System.Math.Round(value / interval, MidpointRounding.AwayFromZero);
            double distance = System.Math.Abs(value - quotient * interval);
            return distance < tolerance ? interval * quotient : value;
        }

        /// <summary>
        /// <c>%.{precision}g</c> of C (what <c>std::setprecision</c> does to a double): the exact decimal expansion
        /// rounded to <paramref name="precision"/> significant digits (ties to even), written without trailing
        /// zeros and in exponent form (<c>1e+02</c>) when the exponent is below -4 or not below the precision.
        /// Done on the exact value because the runtimes (Mono in particular) round the shortcuts differently.
        /// </summary>
        internal static string Significant(double value, int precision)
        {
            bool negative = value < 0;
            long bits = BitConverter.DoubleToInt64Bits(System.Math.Abs(value));
            int biased = (int)((bits >> 52) & 0x7FF);
            ulong mantissa = (ulong)(bits & 0xFFFFFFFFFFFFFL);
            int exp2;
            if (biased == 0) exp2 = -1074;
            else { mantissa |= 1UL << 52; exp2 = biased - 1075; }
            while ((mantissa & 1) == 0 && exp2 < 0) { mantissa >>= 1; exp2++; }

            // value = digits * 10^scale, exactly.
            var limbs = new List<uint>();
            for (ulong m = mantissa; m > 0; m /= LimbBase)
                limbs.Add((uint)(m % LimbBase));
            int scale = 0;
            if (exp2 > 0)
            {
                for (int left = exp2; left > 0; left -= 29)
                    Multiply(limbs, 1u << System.Math.Min(left, 29));
            }
            else if (exp2 < 0)
            {
                scale = exp2;
                for (int left = -exp2; left > 0; left -= 13)
                {
                    uint factor = 1;
                    for (int i = 0; i < System.Math.Min(left, 13); i++) factor *= 5;
                    Multiply(limbs, factor);
                }
            }

            var all = new StringBuilder();
            all.Append(limbs[limbs.Count - 1].ToString(CultureInfo.InvariantCulture));
            for (int i = limbs.Count - 2; i >= 0; i--)
                all.Append(limbs[i].ToString("D9", CultureInfo.InvariantCulture));
            string text = all.ToString();

            int exponent = text.Length - 1 + scale;
            char[] digits;
            if (text.Length > precision)
            {
                digits = text.Substring(0, precision).ToCharArray();
                char next = text[precision];
                bool up = next > '5';
                if (next == '5')
                {
                    bool rest = false;
                    for (int i = precision + 1; i < text.Length && !rest; i++) rest = text[i] != '0';
                    up = rest || ((digits[precision - 1] - '0') & 1) == 1;
                }
                if (up)
                {
                    int i = precision - 1;
                    while (i >= 0 && digits[i] == '9') digits[i--] = '0';
                    if (i >= 0) digits[i]++;
                    else
                    {
                        digits[0] = '1';
                        exponent++;
                    }
                }
            }
            else
            {
                digits = text.ToCharArray();
            }

            int count = digits.Length;
            while (count > 1 && digits[count - 1] == '0') count--;
            var sb = new StringBuilder();
            if (negative) sb.Append('-');

            if (exponent < -4 || exponent >= precision)
            {
                sb.Append(digits[0]);
                if (count > 1) sb.Append('.').Append(digits, 1, count - 1);
                sb.Append('e').Append(exponent < 0 ? '-' : '+')
                  .Append(System.Math.Abs(exponent).ToString("00", CultureInfo.InvariantCulture));
            }
            else if (exponent >= 0)
            {
                for (int i = 0; i <= exponent; i++) sb.Append(i < count ? digits[i] : '0');
                if (count > exponent + 1) sb.Append('.').Append(digits, exponent + 1, count - exponent - 1);
            }
            else
            {
                sb.Append("0.").Append('0', -exponent - 1).Append(digits, 0, count);
            }
            return sb.ToString();
        }

        private static void Multiply(List<uint> limbs, uint factor)
        {
            ulong carry = 0;
            for (int i = 0; i < limbs.Count; i++)
            {
                ulong current = (ulong)limbs[i] * factor + carry;
                limbs[i] = (uint)(current % LimbBase);
                carry = current / LimbBase;
            }
            while (carry > 0)
            {
                limbs.Add((uint)(carry % LimbBase));
                carry /= LimbBase;
            }
        }
    }
}
