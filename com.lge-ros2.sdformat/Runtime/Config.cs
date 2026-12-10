// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - ParserConfig.hh, OutputConfig.hh, PrintConfig.hh

#nullable enable

using System;
using System.Collections.Generic;

namespace SDFormat
{
    /// <summary>
    /// Configuration options for the SDF parser.
    /// </summary>
    public class ParserConfig
    {
        private static readonly ParserConfig _globalConfig = new();

        /// <summary>Get the global parser config (modifiable).</summary>
        public static ParserConfig GlobalConfig => _globalConfig;

        /// <summary>Map of URI scheme to filesystem paths for resolution.</summary>
        public Dictionary<string, List<string>> UriPathMap { get; private set; } = new();

        /// <summary>Callback function to locate files by URI.</summary>
        public Func<string, string>? FindFileCallback { get; set; }

        /// <summary>Policy for warnings.</summary>
        public EnforcementPolicy WarningsPolicy { get; set; } = EnforcementPolicy.Warn;

        /// <summary>Policy for unrecognized elements.</summary>
        public EnforcementPolicy UnrecognizedElementsPolicy { get; set; } = EnforcementPolicy.Warn;

        private EnforcementPolicy? _deprecatedElementsPolicy;

        /// <summary>
        /// Policy for deprecated elements. Unless set explicitly it follows <see cref="WarningsPolicy"/>
        /// (ParserConfig::DeprecatedElementsPolicy); <see cref="ResetDeprecatedElementsPolicy"/> goes back to that.
        /// </summary>
        public EnforcementPolicy DeprecatedElementsPolicy
        {
            get => _deprecatedElementsPolicy ?? WarningsPolicy;
            set => _deprecatedElementsPolicy = value;
        }

        /// <summary>Make <see cref="DeprecatedElementsPolicy"/> follow <see cref="WarningsPolicy"/> again.</summary>
        public void ResetDeprecatedElementsPolicy() => _deprecatedElementsPolicy = null;

        /// <summary>
        /// Auto-inertial calculation configuration (libsdformat's default is <c>SaveCalculation</c>). The
        /// setting is stored for API parity only: this port does not calculate auto inertials.
        /// </summary>
        public ConfigureResolveAutoInertials CalculateInertialConfiguration { get; set; } =
            ConfigureResolveAutoInertials.SaveCalculation;

        /// <summary>Auto-inertial calculation failure policy.</summary>
        public CalculateInertialFailurePolicyType CalculateInertialFailurePolicy { get; set; } =
            CalculateInertialFailurePolicyType.Err;

        /// <summary>Whether to preserve fixed joints in URDF conversion.</summary>
        public bool UrdfPreserveFixedJoint { get; set; }

        /// <summary>Whether to store resolved URIs.</summary>
        public bool StoreResolvedUris { get; set; }

        /// <summary>
        /// Add search paths for a URI prefix, e.g. <c>AddUriPath("model://", "/models")</c> (libsdformat's
        /// ParserConfig::AddURIPath). <paramref name="path"/> may hold several directories separated by
        /// <see cref="System.IO.Path.PathSeparator"/>; only the ones that exist are added, and a prefix
        /// searches its directories in the order they were added.
        /// </summary>
        public void AddUriPath(string uri, string path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            foreach (var part in path.Split(System.IO.Path.PathSeparator))
            {
                if (part.Length == 0 || !System.IO.Directory.Exists(part))
                    continue;

                if (!UriPathMap.TryGetValue(uri, out var paths))
                {
                    paths = new List<string>();
                    UriPathMap[uri] = paths;
                }
                paths.Add(part);
            }
        }

        /// <summary>
        /// A copy that shares no mutable state with this config (the copy constructor of libsdformat's
        /// ParserConfig): the URI map is copied deeply, the find-file callback is shared.
        /// </summary>
        public ParserConfig Clone()
        {
            var copy = (ParserConfig)MemberwiseClone();
            copy.UriPathMap = new Dictionary<string, List<string>>();
            foreach (var pair in UriPathMap)
                copy.UriPathMap[pair.Key] = new List<string>(pair.Value);
            return copy;
        }
    }

    /// <summary>
    /// Configuration options for outputting SDF elements.
    /// </summary>
    public class OutputConfig
    {
        private static readonly OutputConfig _globalConfig = new();

        /// <summary>Get the global output config (modifiable).</summary>
        public static OutputConfig GlobalConfig => _globalConfig;

        /// <summary>Whether to use include tags when converting to element tree.</summary>
        public bool ToElementUseIncludeTag { get; set; } = true;

        /// <summary>A copy of this config.</summary>
        public OutputConfig Clone() => (OutputConfig)MemberwiseClone();
    }

    /// <summary>
    /// Configuration options for printing SDF elements as strings.
    /// </summary>
    public class PrintConfig
    {
        /// <summary>Whether to print rotations in degrees instead of radians.</summary>
        public bool RotationInDegrees { get; set; }

        /// <summary>Interval in degrees that rotations snap to (validated by <see cref="SetRotationSnapToDegrees(int, double)"/>).</summary>
        public int? RotationSnapToDegrees { get; set; }

        /// <summary>Tolerance in degrees within which rotations snap to <see cref="RotationSnapToDegrees"/>.</summary>
        public double? RotationSnapTolerance { get; set; }

        /// <summary>Whether to preserve include tags.</summary>
        public bool PreserveIncludes { get; set; }

        /// <summary>
        /// Output precision (significant digits, as <c>std::setprecision</c>) for the floating point numbers of
        /// <see cref="Element.ToString(string, PrintConfig)"/> and <see cref="Param.GetAsString(PrintConfig)"/>.
        /// -1 (the default) and <c>int.MaxValue</c> (libsdformat's default) mean maximum precision: the numbers
        /// are written as stored (shortest round-trip text); 0 behaves like 1.
        /// </summary>
        public int OutPrecision { get; set; } = -1;

        /// <summary>Whether poses are rewritten as euler angles in degrees (rotation in degrees and/or snapping).</summary>
        internal bool RotatesPoses => RotationInDegrees || (RotationSnapToDegrees.HasValue && RotationSnapTolerance.HasValue);

        /// <summary>The precision to format numbers with, or -1 for the numbers as stored.</summary>
        internal int EffectivePrecision =>
            OutPrecision < 0 || OutPrecision == int.MaxValue ? -1 : System.Math.Max(OutPrecision, 1);

        /// <summary>Whether this config changes how values are written (the default config does not).</summary>
        internal bool ChangesValues => RotatesPoses || EffectivePrecision >= 0;

        /// <summary>
        /// Snap rotations to multiples of <paramref name="interval"/> degrees when they are within
        /// <paramref name="tolerance"/> degrees of one. The interval must be in (0, 360], the tolerance in (0, 360]
        /// and smaller than the interval; otherwise nothing changes and false is returned.
        /// </summary>
        public bool SetRotationSnapToDegrees(int interval, double tolerance)
        {
            if (interval <= 0 || interval > 360)
                return false;
            if (!(tolerance > 0) || tolerance > 360 || tolerance >= interval)
                return false;

            RotationSnapToDegrees = interval;
            RotationSnapTolerance = tolerance;
            return true;
        }

        /// <summary>
        /// Like <see cref="SetRotationSnapToDegrees(int, double)"/>, additionally reporting why the values were
        /// rejected as a <see cref="ErrorCode.RotationSnapConfigError"/> in <paramref name="errors"/>.
        /// </summary>
        public bool SetRotationSnapToDegrees(int interval, double tolerance, List<SdfError> errors)
        {
            if (interval <= 0 || interval > 360)
            {
                errors.Add(new SdfError(ErrorCode.RotationSnapConfigError,
                    "Interval value to snap to must be larger than 0, and less than or equal to 360."));
                return false;
            }
            if (!(tolerance > 0) || tolerance > 360 || tolerance >= interval)
            {
                errors.Add(new SdfError(ErrorCode.RotationSnapConfigError,
                    "Tolerance must be larger than 0, less than or equal to 360, and less than the provided interval."));
                return false;
            }
            return SetRotationSnapToDegrees(interval, tolerance);
        }

        /// <summary>Whether two configs hold the same settings (PrintConfig::operator==).</summary>
        public bool Equals(PrintConfig? other) =>
            other != null &&
            RotationInDegrees == other.RotationInDegrees &&
            RotationSnapToDegrees == other.RotationSnapToDegrees &&
            RotationSnapTolerance == other.RotationSnapTolerance &&
            PreserveIncludes == other.PreserveIncludes &&
            OutPrecision == other.OutPrecision;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => Equals(obj as PrintConfig);

        /// <inheritdoc/>
        public override int GetHashCode() =>
            HashCode.Combine(RotationInDegrees, RotationSnapToDegrees, RotationSnapTolerance, PreserveIncludes, OutPrecision);

        /// <summary>A copy of this config.</summary>
        public PrintConfig Clone() => (PrintConfig)MemberwiseClone();
    }
}
