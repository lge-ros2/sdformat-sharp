// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// ParserConfig, OutputConfig and PrintConfig, against libsdformat's ParserConfig_TEST.cc, OutputConfig_TEST.cc and
// PrintConfig_TEST.cc. The configs of this port are plain reference types, so the copy/move tests of the C++
// classes become Clone() tests.

using SDFormat;

namespace SDFormat.Tests
{
    public class ConfigTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "sdfsharp-config-" + Guid.NewGuid().ToString("N"));

        public ConfigTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string Sub(string name)
        {
            var path = Path.Combine(_dir, name);
            Directory.CreateDirectory(path);
            return path;
        }

        // ---- ParserConfig: defaults ----

        [Fact]
        public void ParserConfig_Defaults_MatchLibsdformat()
        {
            var config = new ParserConfig();

            Assert.Empty(config.UriPathMap);
            Assert.Null(config.FindFileCallback);
            Assert.Equal(EnforcementPolicy.Warn, config.WarningsPolicy);
            Assert.Equal(EnforcementPolicy.Warn, config.UnrecognizedElementsPolicy);
            Assert.Equal(EnforcementPolicy.Warn, config.DeprecatedElementsPolicy);
            Assert.Equal(CalculateInertialFailurePolicyType.Err, config.CalculateInertialFailurePolicy);
            Assert.Equal(ConfigureResolveAutoInertials.SaveCalculation, config.CalculateInertialConfiguration);
            Assert.False(config.UrdfPreserveFixedJoint);
            Assert.False(config.StoreResolvedUris);
        }

        [Fact]
        public void ParserConfig_GlobalConfig_IsASingletonThatIsNotTheDefaultOfANewConfig()
        {
            Assert.Same(ParserConfig.GlobalConfig, ParserConfig.GlobalConfig);
            Assert.NotSame(ParserConfig.GlobalConfig, new ParserConfig());
            Assert.Same(OutputConfig.GlobalConfig, OutputConfig.GlobalConfig);
            Assert.NotSame(OutputConfig.GlobalConfig, new OutputConfig());
        }

        // ---- ParserConfig: policies ----

        [Theory]
        [InlineData(EnforcementPolicy.Err)]
        [InlineData(EnforcementPolicy.Warn)]
        [InlineData(EnforcementPolicy.Log)]
        public void ParserConfig_Policies_AreStoredAsGiven(EnforcementPolicy policy)
        {
            var config = new ParserConfig
            {
                WarningsPolicy = policy,
                UnrecognizedElementsPolicy = policy,
            };
            Assert.Equal(policy, config.WarningsPolicy);
            Assert.Equal(policy, config.UnrecognizedElementsPolicy);
        }

        [Fact]
        public void ParserConfig_DeprecatedElementsPolicy_FollowsTheWarningsPolicyUntilSetExplicitly()
        {
            var config = new ParserConfig();

            config.WarningsPolicy = EnforcementPolicy.Err;
            Assert.Equal(EnforcementPolicy.Err, config.DeprecatedElementsPolicy);
            config.WarningsPolicy = EnforcementPolicy.Log;
            Assert.Equal(EnforcementPolicy.Log, config.DeprecatedElementsPolicy);

            // An explicit value overrides the link to the warnings policy ...
            config.DeprecatedElementsPolicy = EnforcementPolicy.Warn;
            config.WarningsPolicy = EnforcementPolicy.Err;
            Assert.Equal(EnforcementPolicy.Warn, config.DeprecatedElementsPolicy);

            // ... until it is reset.
            config.ResetDeprecatedElementsPolicy();
            Assert.Equal(EnforcementPolicy.Err, config.DeprecatedElementsPolicy);
        }

        [Fact]
        public void ParserConfig_DeprecatedElementsPolicy_ExplicitlySettingTheDefaultValueStillOverrides()
        {
            var config = new ParserConfig { DeprecatedElementsPolicy = EnforcementPolicy.Warn };
            config.WarningsPolicy = EnforcementPolicy.Err;
            Assert.Equal(EnforcementPolicy.Warn, config.DeprecatedElementsPolicy);
        }

        [Fact]
        public void ParserConfig_OtherSettings_AreStoredAsGiven()
        {
            var config = new ParserConfig
            {
                CalculateInertialConfiguration = ConfigureResolveAutoInertials.SaveCalculationInElement,
                CalculateInertialFailurePolicy = CalculateInertialFailurePolicyType.WarnAndUseDefaultInertial,
                UrdfPreserveFixedJoint = true,
                StoreResolvedUris = true,
            };

            Assert.Equal(ConfigureResolveAutoInertials.SaveCalculationInElement, config.CalculateInertialConfiguration);
            Assert.Equal(CalculateInertialFailurePolicyType.WarnAndUseDefaultInertial, config.CalculateInertialFailurePolicy);
            Assert.True(config.UrdfPreserveFixedJoint);
            Assert.True(config.StoreResolvedUris);
        }

        // ---- ParserConfig: find-file callback ----

        [Fact]
        public void ParserConfig_FindFileCallback_IsStoredAndInvokable()
        {
            var config = new ParserConfig
            {
                FindFileCallback = uri => uri.Replace("model://", "/models/"),
            };

            Assert.NotNull(config.FindFileCallback);
            Assert.Equal("/models/box/model.sdf", config.FindFileCallback!("model://box/model.sdf"));

            config.FindFileCallback = null;
            Assert.Null(config.FindFileCallback);
        }

        // ---- ParserConfig: URI paths ----

        [Fact]
        public void ParserConfig_AddUriPath_StoresExistingDirectories()
        {
            var config = new ParserConfig();
            var models = Sub("models");

            config.AddUriPath("model://", models);

            var entry = Assert.Single(config.UriPathMap);
            Assert.Equal("model://", entry.Key);
            Assert.Equal(new[] { models }, entry.Value);
        }

        [Fact]
        public void ParserConfig_AddUriPath_IgnoresMissingDirectoriesAndEmptyPaths()
        {
            var config = new ParserConfig();

            config.AddUriPath("model://", Path.Combine(_dir, "does-not-exist"));
            config.AddUriPath("model://", "");
            config.AddUriPath("model://", Path.PathSeparator.ToString());

            // Nothing valid: not even an empty entry is created for the prefix.
            Assert.Empty(config.UriPathMap);
        }

        [Fact]
        public void ParserConfig_AddUriPath_SplitsASearchPathAndKeepsValidParts()
        {
            var config = new ParserConfig();
            var a = Sub("a");
            var b = Sub("b");
            var missing = Path.Combine(_dir, "missing");

            config.AddUriPath("model://", string.Join(Path.PathSeparator.ToString(), a, missing, "", b));

            Assert.Equal(new[] { a, b }, config.UriPathMap["model://"]);
        }

        [Fact]
        public void ParserConfig_AddUriPath_KeepsDirectoriesOfAPrefixInInsertionOrder_AndPrefixesApart()
        {
            var config = new ParserConfig();
            var first = Sub("first");
            var second = Sub("second");
            var other = Sub("other");

            config.AddUriPath("model://", first);
            config.AddUriPath("file://", other);
            config.AddUriPath("model://", second);

            Assert.Equal(2, config.UriPathMap.Count);
            Assert.Equal(new[] { first, second }, config.UriPathMap["model://"]);
            Assert.Equal(new[] { other }, config.UriPathMap["file://"]);
        }

        [Fact]
        public void ParserConfig_AddUriPath_DoesNotDeduplicate()
        {
            var config = new ParserConfig();
            var dir = Sub("dir");

            config.AddUriPath("model://", dir);
            config.AddUriPath("model://", dir);

            Assert.Equal(2, config.UriPathMap["model://"].Count);
        }

        [Fact]
        public void ParserConfig_AddUriPath_AFileIsNotADirectory()
        {
            var config = new ParserConfig();
            var file = Path.Combine(_dir, "plain.txt");
            File.WriteAllText(file, "x");

            config.AddUriPath("model://", file);

            Assert.Empty(config.UriPathMap);
        }

        // ---- ParserConfig: Clone ----

        [Fact]
        public void ParserConfig_Clone_CopiesEverySetting()
        {
            Func<string, string> callback = uri => uri;
            var config = new ParserConfig
            {
                FindFileCallback = callback,
                WarningsPolicy = EnforcementPolicy.Err,
                UnrecognizedElementsPolicy = EnforcementPolicy.Log,
                DeprecatedElementsPolicy = EnforcementPolicy.Log,
                CalculateInertialConfiguration = ConfigureResolveAutoInertials.SkipCalculationInLoad,
                CalculateInertialFailurePolicy = CalculateInertialFailurePolicyType.WarnAndUseDefaultInertial,
                UrdfPreserveFixedJoint = true,
                StoreResolvedUris = true,
            };
            var dir = Sub("m");
            config.AddUriPath("model://", dir);

            var clone = config.Clone();

            Assert.NotSame(config, clone);
            Assert.Same(callback, clone.FindFileCallback);
            Assert.Equal(EnforcementPolicy.Err, clone.WarningsPolicy);
            Assert.Equal(EnforcementPolicy.Log, clone.UnrecognizedElementsPolicy);
            Assert.Equal(EnforcementPolicy.Log, clone.DeprecatedElementsPolicy);
            Assert.Equal(ConfigureResolveAutoInertials.SkipCalculationInLoad, clone.CalculateInertialConfiguration);
            Assert.Equal(CalculateInertialFailurePolicyType.WarnAndUseDefaultInertial, clone.CalculateInertialFailurePolicy);
            Assert.True(clone.UrdfPreserveFixedJoint);
            Assert.True(clone.StoreResolvedUris);
            Assert.Equal(new[] { dir }, clone.UriPathMap["model://"]);
        }

        [Fact]
        public void ParserConfig_Clone_IsIndependentOfTheOriginal()
        {
            var config = new ParserConfig();
            var dir = Sub("m");
            config.AddUriPath("model://", dir);
            var clone = config.Clone();

            clone.AddUriPath("model://", Sub("extra"));
            clone.AddUriPath("file://", Sub("elsewhere"));
            clone.WarningsPolicy = EnforcementPolicy.Err;
            clone.StoreResolvedUris = true;

            Assert.Equal(new[] { dir }, config.UriPathMap["model://"]);
            Assert.Single(config.UriPathMap);
            Assert.Equal(EnforcementPolicy.Warn, config.WarningsPolicy);
            Assert.False(config.StoreResolvedUris);

            config.AddUriPath("model://", Sub("later"));
            Assert.Equal(2, clone.UriPathMap["model://"].Count);
        }

        [Fact]
        public void ParserConfig_Clone_KeepsTheDeprecatedPolicyLinkedToWarningsWhenNotSetExplicitly()
        {
            var config = new ParserConfig();
            var clone = config.Clone();

            clone.WarningsPolicy = EnforcementPolicy.Err;

            Assert.Equal(EnforcementPolicy.Err, clone.DeprecatedElementsPolicy);
            Assert.Equal(EnforcementPolicy.Warn, config.DeprecatedElementsPolicy);
        }

        [Fact]
        public void ParserConfig_Clone_OfAClone_AssignmentAfterwardsIsPossible()
        {
            // CopyAssignmentAfterMove of libsdformat: a fresh copy of a copy still works.
            var config = new ParserConfig { StoreResolvedUris = true };
            var second = config.Clone().Clone();
            Assert.True(second.StoreResolvedUris);
            second.AddUriPath("model://", Sub("x"));
            Assert.Empty(config.UriPathMap);
        }

        // ---- OutputConfig ----

        [Fact]
        public void OutputConfig_Default_WritesIncludeTags()
        {
            var config = new OutputConfig();
            Assert.True(config.ToElementUseIncludeTag);
        }

        [Fact]
        public void OutputConfig_ToElementUseIncludeTag_CanBeToggled()
        {
            var config = new OutputConfig { ToElementUseIncludeTag = false };
            Assert.False(config.ToElementUseIncludeTag);
            config.ToElementUseIncludeTag = true;
            Assert.True(config.ToElementUseIncludeTag);
        }

        [Fact]
        public void OutputConfig_Clone_IsIndependent()
        {
            var config = new OutputConfig { ToElementUseIncludeTag = false };

            var clone = config.Clone();
            Assert.NotSame(config, clone);
            Assert.False(clone.ToElementUseIncludeTag);

            clone.ToElementUseIncludeTag = true;
            Assert.False(config.ToElementUseIncludeTag);
        }

        // ---- PrintConfig ----

        [Fact]
        public void PrintConfig_Construction()
        {
            var config = new PrintConfig();

            Assert.False(config.RotationInDegrees);
            Assert.Null(config.RotationSnapToDegrees);
            Assert.Null(config.RotationSnapTolerance);
            Assert.False(config.PreserveIncludes);
            // libsdformat prints with its maximum precision by default; here that is "-1".
            Assert.Equal(-1, config.OutPrecision);
        }

        [Fact]
        public void PrintConfig_RotationInDegrees_CanBeToggled()
        {
            var config = new PrintConfig();
            Assert.False(config.RotationInDegrees);
            config.RotationInDegrees = true;
            Assert.True(config.RotationInDegrees);
            config.RotationInDegrees = false;
            Assert.False(config.RotationInDegrees);
        }

        [Fact]
        public void PrintConfig_PreserveIncludes_CanBeToggled()
        {
            var config = new PrintConfig();
            Assert.False(config.PreserveIncludes);
            config.PreserveIncludes = true;
            Assert.True(config.PreserveIncludes);
            config.PreserveIncludes = false;
            Assert.False(config.PreserveIncludes);
        }

        [Fact]
        public void PrintConfig_OutPrecision_IsStoredAsGiven()
        {
            var config = new PrintConfig();
            config.OutPrecision = 2;
            Assert.Equal(2, config.OutPrecision);
            config.OutPrecision = 8;
            Assert.Equal(8, config.OutPrecision);
            config.OutPrecision = -1;
            Assert.Equal(-1, config.OutPrecision);
        }

        [Fact]
        public void PrintConfig_RotationSnapToDegrees_PortedFromUpstream()
        {
            var config = new PrintConfig();
            Assert.Null(config.RotationSnapToDegrees);
            Assert.Null(config.RotationSnapTolerance);

            Assert.True(config.SetRotationSnapToDegrees(5, 0.01));
            Assert.Equal(5, config.RotationSnapToDegrees);
            Assert.Equal(0.01, config.RotationSnapTolerance);

            Assert.False(config.SetRotationSnapToDegrees(0, 0.01));
            Assert.False(config.SetRotationSnapToDegrees(360 + 1, 0.01));
            Assert.False(config.SetRotationSnapToDegrees(5, -1e6));
            Assert.False(config.SetRotationSnapToDegrees(5, 360 + 1e-6));
            // The previous valid values stay.
            Assert.Equal(5, config.RotationSnapToDegrees);
            Assert.Equal(0.01, config.RotationSnapTolerance);

            // The tolerance has to be smaller than the interval.
            Assert.False(config.SetRotationSnapToDegrees(5, 5 + 1e-6));
            Assert.True(config.SetRotationSnapToDegrees(5, 5 - 1e-6));
            Assert.Equal(5, config.RotationSnapToDegrees);
            Assert.Equal(5 - 1e-6, config.RotationSnapTolerance);
        }

        [Theory]
        [InlineData(1, 0.5, true)]
        [InlineData(360, 359.5, true)]
        [InlineData(360, 360.0, false)]
        [InlineData(90, 0.0, false)]
        [InlineData(90, -0.1, false)]
        [InlineData(90, 90.0, false)]
        [InlineData(90, 89.999, true)]
        [InlineData(0, 0.1, false)]
        [InlineData(-90, 0.1, false)]
        [InlineData(361, 0.1, false)]
        [InlineData(int.MaxValue, 0.1, false)]
        [InlineData(int.MinValue, 0.1, false)]
        public void PrintConfig_SetRotationSnapToDegrees_ValidatesIntervalAndTolerance(int interval, double tolerance,
            bool expected)
        {
            var config = new PrintConfig();

            Assert.Equal(expected, config.SetRotationSnapToDegrees(interval, tolerance));
            Assert.Equal(expected ? interval : (int?)null, config.RotationSnapToDegrees);
            Assert.Equal(expected ? tolerance : (double?)null, config.RotationSnapTolerance);
        }

        [Fact]
        public void PrintConfig_SetRotationSnapToDegrees_NaNToleranceIsRejected()
        {
            var config = new PrintConfig();
            Assert.False(config.SetRotationSnapToDegrees(5, double.NaN));
            Assert.Null(config.RotationSnapToDegrees);
        }

        [Fact]
        public void PrintConfig_SetRotationSnapToDegrees_ReportsAnInvalidIntervalAsAnError()
        {
            var config = new PrintConfig();
            var errors = new List<SdfError>();

            Assert.False(config.SetRotationSnapToDegrees(0, 0.1, errors));
            Assert.False(config.SetRotationSnapToDegrees(361, 0.1, errors));

            Assert.Equal(2, errors.Count);
            Assert.All(errors, e => Assert.Equal(ErrorCode.RotationSnapConfigError, e.Code));
            Assert.All(errors, e => Assert.Equal(
                "Interval value to snap to must be larger than 0, and less than or equal to 360.", e.Message));
            Assert.Null(config.RotationSnapToDegrees);
        }

        [Fact]
        public void PrintConfig_SetRotationSnapToDegrees_ReportsAnInvalidToleranceAsAnError()
        {
            var config = new PrintConfig();
            var errors = new List<SdfError>();

            Assert.False(config.SetRotationSnapToDegrees(10, 0, errors));
            Assert.False(config.SetRotationSnapToDegrees(10, 10, errors));
            Assert.False(config.SetRotationSnapToDegrees(10, 361, errors));

            Assert.Equal(3, errors.Count);
            Assert.All(errors, e => Assert.Equal(ErrorCode.RotationSnapConfigError, e.Code));
            Assert.All(errors, e => Assert.Equal(
                "Tolerance must be larger than 0, less than or equal to 360, and less than the provided interval.",
                e.Message));
            Assert.Null(config.RotationSnapTolerance);
        }

        [Fact]
        public void PrintConfig_SetRotationSnapToDegrees_ValidValuesReportNoError()
        {
            var config = new PrintConfig();
            var errors = new List<SdfError>();

            Assert.True(config.SetRotationSnapToDegrees(45, 0.5, errors));

            Assert.Empty(errors);
            Assert.Equal(45, config.RotationSnapToDegrees);
            Assert.Equal(0.5, config.RotationSnapTolerance);
        }

        [Fact]
        public void PrintConfig_Compare_PortedFromUpstream()
        {
            var first = new PrintConfig();
            var second = new PrintConfig();
            Assert.True(first.Equals(second));
            Assert.True(second.Equals(first));
            Assert.Equal(first.GetHashCode(), second.GetHashCode());

            first.RotationInDegrees = true;
            Assert.True(first.RotationInDegrees);
            Assert.False(second.RotationInDegrees);
            Assert.False(first.Equals(second));
            Assert.False(second.Equals(first));

            second.RotationInDegrees = true;
            Assert.True(first.Equals(second));
            Assert.True(second.Equals(first));

            Assert.True(first.SetRotationSnapToDegrees(5, 0.01));
            Assert.False(first.Equals(second));
            Assert.False(second.Equals(first));

            Assert.True(second.SetRotationSnapToDegrees(5, 0.01));
            Assert.True(first.Equals(second));
            Assert.True(second.Equals(first));
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
        }

        [Fact]
        public void PrintConfig_Equals_ComparesEveryField()
        {
            var baseline = new PrintConfig();

            Assert.False(baseline.Equals(new PrintConfig { PreserveIncludes = true }));
            Assert.False(baseline.Equals(new PrintConfig { OutPrecision = 3 }));
            var tolerance = new PrintConfig();
            tolerance.SetRotationSnapToDegrees(5, 0.01);
            var otherTolerance = new PrintConfig();
            otherTolerance.SetRotationSnapToDegrees(5, 0.02);
            Assert.False(tolerance.Equals(otherTolerance));
            var otherInterval = new PrintConfig();
            otherInterval.SetRotationSnapToDegrees(10, 0.01);
            Assert.False(tolerance.Equals(otherInterval));
            Assert.False(baseline.Equals(tolerance));

            Assert.False(baseline.Equals((PrintConfig?)null));
            Assert.False(baseline.Equals((object?)null));
            Assert.False(baseline.Equals("not a config"));
            Assert.True(baseline.Equals((object)new PrintConfig()));
        }

        [Fact]
        public void PrintConfig_Clone_CopiesEverythingAndIsIndependent()
        {
            var config = new PrintConfig { RotationInDegrees = true, PreserveIncludes = true, OutPrecision = 6 };
            config.SetRotationSnapToDegrees(15, 0.5);

            var clone = config.Clone();

            Assert.NotSame(config, clone);
            Assert.True(config.Equals(clone));
            Assert.Equal(15, clone.RotationSnapToDegrees);
            Assert.Equal(0.5, clone.RotationSnapTolerance);

            clone.RotationInDegrees = false;
            clone.OutPrecision = 2;
            Assert.True(config.RotationInDegrees);
            Assert.Equal(6, config.OutPrecision);
            Assert.False(config.Equals(clone));
        }
    }
}
