// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Every rule of upstream sdf/1.4/1_3.convert (SDF 1.3 -> 1.4), applied with
// Converter.Convert(root, "1.4") on a tree that has NOT been auto-converted, plus the
// 1.3 -> 1.12 chain end to end through Root.

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class Converter13Tests
    {
        private static void AssertConverts(string xml, string expectedXml)
        {
            var doc = Raw(xml);
            Assert.Equal("1.3", doc.Version());
            var errors = Converter.Convert(doc, "1.4");
            Assert.Empty(errors);
            Assert.Equal("1.4", doc.Version());
            AssertTree(expectedXml, doc);
        }

        private static string World(string version, string physics) =>
            $"<sdf version='{version}'><world name='w'>{physics}</world></sdf>";

        // ================================================================== rules

        [Fact]
        public void Physics_UpdateRate_IsRenamedToRealTimeUpdateRate()
        {
            AssertConverts(
                World("1.3", "<physics type='ode'><update_rate>250</update_rate></physics>"),
                World("1.4", "<physics type='ode'><real_time_update_rate>250</real_time_update_rate></physics>"));
        }

        [Fact]
        public void Physics_OdeSolverDt_BecomesMaxStepSize()
        {
            var doc = Raw(World("1.3",
                "<physics type='ode'><ode><solver><type>quick</type><dt>0.002</dt><iters>60</iters></solver></ode></physics>"));
            Assert.Empty(Converter.Convert(doc, "1.4"));

            var physics = doc.At("world/physics");
            Assert.Equal("0.002", physics.At("max_step_size").Txt());
            Assert.Null(physics.TryAt("ode/solver/dt"));
            Assert.Equal("quick", physics.At("ode/solver/type").Txt());
            Assert.Equal("60", physics.At("ode/solver/iters").Txt());
        }

        [Fact]
        public void Physics_BulletDt_BecomesMaxStepSize()
        {
            var doc = Raw(World("1.3",
                "<physics type='bullet'><bullet><dt>0.004</dt><iters>50</iters></bullet></physics>"));
            Assert.Empty(Converter.Convert(doc, "1.4"));

            var physics = doc.At("world/physics");
            Assert.Equal("0.004", physics.At("max_step_size").Txt());
            Assert.Null(physics.TryAt("bullet/dt"));
            Assert.Equal("50", physics.At("bullet/iters").Txt());
        }

        [Fact]
        public void Physics_AllThreeRulesTogether()
        {
            var doc = Raw(World("1.3",
                "<physics type='ode'><update_rate>500</update_rate>" +
                "<ode><solver><dt>0.002</dt></solver></ode><bullet><dt>0.003</dt></bullet></physics>"));
            Assert.Empty(Converter.Convert(doc, "1.4"));

            var physics = doc.At("world/physics");
            Assert.Equal("500", physics.At("real_time_update_rate").Txt());
            Assert.Null(physics.TryAt("update_rate"));
            Assert.NotNull(physics.TryAt("max_step_size"));
            Assert.Null(physics.TryAt("ode/solver/dt"));
            Assert.Null(physics.TryAt("bullet/dt"));
        }

        [Fact]
        public void Physics_WithoutTheOldElements_IsOnlyRestamped()
        {
            AssertConverts(
                World("1.3", "<physics type='ode'><gravity>0 0 -1</gravity></physics>"),
                World("1.4", "<physics type='ode'><gravity>0 0 -1</gravity></physics>"));
        }

        [Fact]
        public void Physics_InEveryWorld_IsConverted()
        {
            const string physics = "<physics type='ode'><update_rate>100</update_rate></physics>";
            var doc = Raw($"<sdf version='1.3'><world name='a'>{physics}</world><world name='b'>{physics}</world></sdf>");
            Assert.Empty(Converter.Convert(doc, "1.4"));
            Assert.Equal("100", doc.At("world[a]/physics/real_time_update_rate").Txt());
            Assert.Equal("100", doc.At("world[b]/physics/real_time_update_rate").Txt());
        }

        [Fact]
        public void UpdateRate_OutsideWorldPhysics_IsUntouched()
        {
            // the rules only apply to sdf/world/physics (the model-level joint rules are commented out upstream)
            const string body =
                "<model name='m'><link name='l'><sensor name='s' type='camera'><update_rate>30</update_rate></sensor></link>" +
                "<joint name='j' type='revolute'><parent>a</parent><child>b</child></joint></model>";
            AssertConverts($"<sdf version='1.3'>{body}</sdf>", $"<sdf version='1.4'>{body}</sdf>");
        }

        [Fact]
        public void WorldModel_JointParentAndChild_AreNotMoved()
        {
            // upstream keeps the <parent>/<child> -> link_name moves commented out
            const string body =
                "<model name='m'><joint name='j' type='revolute'><parent>a</parent><child>b</child></joint></model>";
            AssertConverts(
                $"<sdf version='1.3'><world name='w'>{body}</world></sdf>",
                $"<sdf version='1.4'><world name='w'>{body}</world></sdf>");
        }

        [Fact]
        public void OnlyTheVersionAttribute_ChangesWithoutPhysics()
        {
            AssertConverts("<sdf version='1.3'><model name='m'><static>true</static></model></sdf>",
                           "<sdf version='1.4'><model name='m'><static>true</static></model></sdf>");
        }

        // ================================================================== chain

        [Fact]
        public void Convert_FromV13_AppliesTheStepAndStopsAtTheTarget()
        {
            var doc = Raw(World("1.3",
                "<physics type='ode'><update_rate>60</update_rate></physics><actor name='a' static='true'/>"));
            Assert.Empty(Converter.Convert(doc, "1.5"));
            Assert.Equal("1.5", doc.Version());
            Assert.Equal("60", doc.At("world/physics/real_time_update_rate").Txt());
            Assert.Equal("true", doc.At("world/actor/static").Txt());
        }

        [Fact]
        public void ConvertToLatest_FromV13_ReachesTheLatestVersion()
        {
            var doc = Raw(World("1.3",
                "<physics type='ode'><update_rate>60</update_rate><gravity>0 0 -3</gravity></physics>"));
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("1.12", doc.Version());
            Assert.Equal("60", doc.At("world/physics/real_time_update_rate").Txt());
            Assert.Equal("0 0 -3", doc.At("world/gravity").Txt());
        }

        [Fact]
        public void LoadSdfString_V13_EqualsTheNativeLatestDocument()
        {
            var native = new Root();
            Assert.Empty(native.LoadSdfString(File.ReadAllText(DataFile("converter/v1_3_physics_native.sdf"))));

            var converted = new Root();
            var errors = converted.LoadSdfString(File.ReadAllText(DataFile("converter/v1_3_physics.sdf")));
            Assert.True(errors.Count == 0, Messages(errors));

            Assert.Equal("1.12", converted.Version);
            Assert.Equal(Dump(native.ToElement()), Dump(converted.ToElement()));
        }

        [Fact]
        public void Load_V13File_EqualsTheNativeLatestFile_AndIsTyped()
        {
            var native = new Root();
            Assert.Empty(native.Load(DataFile("converter/v1_3_physics_native.sdf")));
            var converted = new Root();
            var errors = converted.Load(DataFile("converter/v1_3_physics.sdf"));
            Assert.True(errors.Count == 0, Messages(errors));

            Assert.Equal(Dump(native.ToElement()), Dump(converted.ToElement()));

            var world = converted.WorldByIndex(0)!;
            Assert.Equal("converter_v1_3", world.Name);
            var physics = world.PhysicsByIndex(0)!;
            Assert.Equal(0.002, physics.MaxStepSize, 9);
            Assert.Equal(500.0, physics.RealTimeUpdateRate, 9);
            Assert.Equal(1, world.ModelCount);
        }

        [Fact]
        public void LoadSdfString_V13Model_IsLoadedAsAStandaloneModel()
        {
            var root = new Root();
            var errors = root.LoadSdfString(
                "<sdf version='1.3'><model name='House 1'><static>true</static><link name='link'/></model></sdf>");
            Assert.True(errors.Count == 0, Messages(errors));
            Assert.Equal("1.12", root.Version);
            Assert.Equal("House 1", root.StandaloneModel!.Name);
            Assert.Equal(1, root.StandaloneModel.LinkCount);
        }

        // ================================================================== older versions

        [Theory]
        [InlineData("1.2")]
        [InlineData("1.1")]
        [InlineData("1.0")]
        public void OlderThanV13_StillReportsTheConversionError_AndLeavesTheTreeUntouched(string version)
        {
            var doc = Raw(World(version, "<physics type='ode'><update_rate>250</update_rate></physics>"));
            string before = Dump(doc);

            var error = Assert.Single(Converter.Convert(doc, "1.4"));
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal($"Unable to convert from SDF version {version} to 1.4", error.Message);

            error = Assert.Single(Converter.ConvertToLatest(doc));
            Assert.Equal($"Unable to convert from SDF version {version} to 1.12", error.Message);
            Assert.Equal(before, Dump(doc));
        }

        [Fact]
        public void TargetBeforeV13_FromV13_IsAnError()
        {
            var doc = Raw(World("1.3", "<physics type='ode'><update_rate>250</update_rate></physics>"));
            string before = Dump(doc);
            var error = Assert.Single(Converter.Convert(doc, "1.2"));
            Assert.Equal("Unable to convert from SDF version 1.3 to 1.2", error.Message);
            Assert.Equal(before, Dump(doc));
        }
    }
}
