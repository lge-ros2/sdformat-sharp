// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// ParserConfig / OutputConfig / PrintConfig (the settings that travel with an include) and how the config
// reaches nested includes.

using SDFormat;

namespace SDFormat.Tests
{
    public class IncludeParserConfigTests : IncludeTestBase
    {
        [Fact]
        public void ParserConfig_StartsEmpty_WithTheDefaultPolicies()
        {
            var config = new ParserConfig();

            Assert.Empty(config.UriPathMap);
            Assert.Null(config.FindFileCallback);
            Assert.Equal(EnforcementPolicy.Warn, config.WarningsPolicy);
            Assert.Equal(EnforcementPolicy.Warn, config.UnrecognizedElementsPolicy);
            Assert.Equal(EnforcementPolicy.Warn, config.DeprecatedElementsPolicy);
            Assert.Equal(CalculateInertialFailurePolicyType.Err, config.CalculateInertialFailurePolicy);
            Assert.False(config.UrdfPreserveFixedJoint);
            Assert.False(config.StoreResolvedUris);
        }

        [Fact]
        public void GlobalConfig_IsOneSharedInstance()
        {
            Assert.Same(ParserConfig.GlobalConfig, ParserConfig.GlobalConfig);
            Assert.NotSame(ParserConfig.GlobalConfig, new ParserConfig());
            Assert.Same(OutputConfig.GlobalConfig, OutputConfig.GlobalConfig);
        }

        [Fact]
        public void ParserConfig_Properties_CanBeChanged()
        {
            var config = new ParserConfig
            {
                WarningsPolicy = EnforcementPolicy.Err,
                UnrecognizedElementsPolicy = EnforcementPolicy.Log,
                DeprecatedElementsPolicy = EnforcementPolicy.Err,
                UrdfPreserveFixedJoint = true,
                StoreResolvedUris = true,
                FindFileCallback = uri => uri + "!",
            };

            Assert.Equal(EnforcementPolicy.Err, config.WarningsPolicy);
            Assert.Equal(EnforcementPolicy.Log, config.UnrecognizedElementsPolicy);
            Assert.Equal(EnforcementPolicy.Err, config.DeprecatedElementsPolicy);
            Assert.True(config.UrdfPreserveFixedJoint);
            Assert.True(config.StoreResolvedUris);
            Assert.Equal("a!", config.FindFileCallback!("a"));
        }

        [Fact]
        public void OutputConfig_WritesIncludeTagsByDefault()
        {
            Assert.True(new OutputConfig().ToElementUseIncludeTag);
        }

        [Fact]
        public void PrintConfig_RotationSnap_AcceptsOnlyPositiveIntervalsAndTolerances()
        {
            var config = new PrintConfig();
            Assert.Equal(-1, config.OutPrecision);
            Assert.False(config.RotationInDegrees);
            Assert.False(config.PreserveIncludes);
            Assert.Null(config.RotationSnapToDegrees);

            Assert.False(config.SetRotationSnapToDegrees(0, 0.1));
            Assert.False(config.SetRotationSnapToDegrees(-5, 0.1));
            Assert.False(config.SetRotationSnapToDegrees(5, -0.1));
            Assert.Null(config.RotationSnapToDegrees);
            Assert.Null(config.RotationSnapTolerance);

            Assert.True(config.SetRotationSnapToDegrees(45, 0.01));
            Assert.Equal(45, config.RotationSnapToDegrees);
            Assert.Equal(0.01, config.RotationSnapTolerance);
        }

        [Fact]
        public void ConfigOfTheLoad_IsTheOneUsedByEveryLevelOfIncludes()
        {
            // Two includes of the same URI resolve differently under two configs: nothing is cached globally.
            Write("one/box/model.sdf", SdfDoc(Box("box", "from_one")));
            Write("one/box/model.config", ModelConfig("box", ("1.12", "model.sdf")));
            Write("two/box/model.sdf", SdfDoc(Box("box", "from_two")));
            Write("two/box/model.config", ModelConfig("box", ("1.12", "model.sdf")));
            var one = new ParserConfig();
            one.AddUriPath("model://", Path.Combine(Dir, "one"));
            var two = new ParserConfig();
            two.AddUriPath("model://", Path.Combine(Dir, "two"));

            var (worldOne, errorsOne) = LoadWorld(Inc("model://box"), one);
            var (worldTwo, errorsTwo) = LoadWorld(Inc("model://box"), two);

            AssertNoErrors(errorsOne);
            AssertNoErrors(errorsTwo);
            Assert.Equal("from_one", worldOne.Models[0].Links[0].Name);
            Assert.Equal("from_two", worldTwo.Models[0].Links[0].Name);
        }

        [Fact]
        public void RootLoad_FromAFile_ResolvesIncludesWithTheConfig()
        {
            AddModel("box", Box("box", "base_link"));
            var file = Write("worlds/w.world", SdfDoc("<world name=\"w\">" + Inc("model://box") + "</world>"));

            var root = new Root();
            var errors = root.Load(file, Config());

            AssertNoErrors(errors);
            Assert.Equal("base_link", root.Worlds[0].Models[0].Links[0].Name);
        }

        [Fact]
        public void RootLoad_FromAFile_WithoutAConfig_LeavesTheIncludeUnresolved()
        {
            AddModel("box", Box("box"));
            var file = Write("worlds/w.world", SdfDoc("<world name=\"w\">" + Inc("model://box") + "</world>"));

            var root = new Root();
            var errors = root.Load(file);

            AssertError(errors, ErrorCode.UriLookup, "model://box");
            Assert.Empty(root.Worlds[0].Models);
            Assert.False(root.Worlds[0].Includes[0].IsResolved);
        }
    }
}
