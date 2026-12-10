// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// End to end: an old-version document loaded through Root (file and string) must give the very same
// DOM as the same world written natively in SDF 1.12. The sample pairs live in
// examples/data/converter (copied next to the test assembly as data/converter).

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class ConverterIntegrationTests
    {
        public static IEnumerable<object[]> Pairs() => new[]
        {
            new object[] { "converter/actor_axis_v1_4.sdf", "converter/actor_axis_native.sdf", "1.4" },
            new object[] { "converter/physics_imu_v1_5.sdf", "converter/physics_imu_native.sdf", "1.5" },
            new object[] { "converter/frames_axes_v1_6.sdf", "converter/frames_axes_native.sdf", "1.6" },
            new object[] { "converter/flattened_v1_7.sdf", "converter/flattened_native.sdf", "1.7" },
            new object[] { "converter/all_in_one_v1_4.sdf", "converter/all_in_one_native.sdf", "1.4" },
        };

        private static Root LoadFile(string relative)
        {
            var root = new Root();
            var errors = root.Load(DataFile(relative));
            Assert.True(errors.Count == 0, $"{relative}: {Messages(errors)}");
            return root;
        }

        private static string Canonical(Root root) => Dump(root.ToElement());

        [Theory]
        [MemberData(nameof(Pairs))]
        public void OldDocument_LoadsAsTheNativeLatestOne(string oldFile, string nativeFile, string oldVersion)
        {
            var native = LoadFile(nativeFile);
            var converted = LoadFile(oldFile);

            Assert.Equal("1.12", native.Version);
            Assert.Equal("1.12", converted.Version);
            Assert.Equal(oldVersion, Raw(File.ReadAllText(DataFile(oldFile))).Version());

            Assert.Equal(Canonical(native), Canonical(converted));
        }

        [Theory]
        [MemberData(nameof(Pairs))]
        public void OldDocument_FromString_EqualsFromFile(string oldFile, string nativeFile, string oldVersion)
        {
            Assert.NotEmpty(oldVersion);
            var fromFile = LoadFile(oldFile);

            var fromString = new Root();
            var errors = fromString.LoadSdfString(File.ReadAllText(DataFile(oldFile)));
            Assert.True(errors.Count == 0, Messages(errors));

            Assert.Equal(Canonical(fromFile), Canonical(fromString));

            // and the native one is a fixed point of the converter
            var nativeText = File.ReadAllText(DataFile(nativeFile));
            var again = new Root();
            Assert.Empty(again.LoadSdfString(nativeText));
            Assert.Equal(Canonical(LoadFile(nativeFile)), Canonical(again));
        }

        [Theory]
        [MemberData(nameof(Pairs))]
        public void ConvertedDocument_RoundTripsThroughToElement(string oldFile, string nativeFile, string oldVersion)
        {
            Assert.NotEmpty(nativeFile + oldVersion);
            var converted = LoadFile(oldFile);
            string first = Canonical(converted);

            var reloaded = new Root();
            Assert.Empty(reloaded.LoadFromElement(converted.ToElement()));
            Assert.Equal(first, Canonical(reloaded));
        }

        // ------------------------------------------------------------------ typed content

        [Fact]
        public void ActorAndAxes_Typed()
        {
            var root = LoadFile("converter/actor_axis_v1_4.sdf");
            var world = root.WorldByIndex(0)!;
            var arm = world.ModelByIndex(0)!;

            Assert.Equal("__model__", arm.JointByName("shoulder")!.GetAxis(0)!.XyzExpressedIn);
            Assert.Equal("__model__", arm.JointByName("shoulder")!.GetAxis(1)!.XyzExpressedIn);
            Assert.Equal("__model__", arm.JointByName("elbow")!.GetAxis(0)!.XyzExpressedIn);

            var actors = world.Element!.Children.Where(c => c.Name == "actor").ToList();
            Assert.Equal(2, actors.Count);
            Assert.Equal("true", actors[0].At("static").Txt());
            Assert.Equal("false", actors[1].At("static").Txt());
            Assert.All(actors, a => Assert.Null(a.GetAttribute("static")));
        }

        [Fact]
        public void PhysicsAndImu_Typed()
        {
            var root = LoadFile("converter/physics_imu_v1_5.sdf");
            var world = root.WorldByIndex(0)!;
            Assert.Equal(-9.5, world.Gravity.Z, 9);
            Assert.Equal(1.0, world.MagneticField.X, 9);
            Assert.Equal(3.0, world.MagneticField.Z, 9);

            var imu = world.ModelByIndex(0)!.LinkByIndex(0)!.SensorByName("imu_sensor")!.Imu!;
            Assert.Equal(0.01, imu.AngularVelocityXNoise.Mean, 9);
            Assert.Equal(0.0002, imu.AngularVelocityZNoise.StdDev, 9);
            Assert.Equal(0.1, imu.LinearAccelerationYNoise.BiasMean, 9);
            Assert.Equal(0.001, imu.LinearAccelerationZNoise.BiasStdDev, 9);
        }

        [Fact]
        public void FramesAndAxes_Typed()
        {
            var root = LoadFile("converter/frames_axes_v1_6.sdf");
            var rig = root.WorldByIndex(0)!.ModelByIndex(0)!;

            Assert.Equal("anchor", rig.PoseRelativeTo);
            Assert.Equal("base", rig.FrameByName("mount")!.PoseRelativeTo);
            Assert.Equal("__model__", rig.LinkByName("base")!.PoseRelativeTo);
            Assert.Equal("base", rig.LinkByName("tool")!.PoseRelativeTo);
            Assert.Equal("tool", rig.JointByName("j_model_frame")!.PoseRelativeTo);

            Assert.Equal("__model__", rig.JointByName("j_model_frame")!.GetAxis(0)!.XyzExpressedIn);
            Assert.Equal("", rig.JointByName("j_model_frame")!.GetAxis(1)!.XyzExpressedIn);
            Assert.Equal("", rig.JointByName("j_plain")!.GetAxis(0)!.XyzExpressedIn);
        }

        [Fact]
        public void Flattened_BecomesNestedModels_Typed()
        {
            var root = LoadFile("converter/flattened_v1_7.sdf");
            var robot = root.WorldByIndex(0)!.ModelByIndex(0)!;

            Assert.Equal(1, robot.LinkCount);
            Assert.Equal(1, robot.ModelCount);
            var arm = robot.ModelByName("arm")!;
            Assert.Equal("shoulder_link", arm.CanonicalLinkName);
            Assert.Equal(1, arm.ModelCount);
            var hand = arm.ModelByName("hand")!;
            Assert.Equal(2, hand.LinkCount);
            Assert.NotNull(hand.LinkByName("palm"));
            Assert.Equal("grip_frame", hand.JointByName("finger_joint")!.GetAxis(0)!.XyzExpressedIn);
            Assert.Equal("palm", hand.JointByName("finger_joint")!.ParentName);

            // the inertial pose lost its empty relative_to
            Assert.Null(robot.LinkByName("chassis")!.Element!.At("inertial/pose").GetAttribute("relative_to"));
        }

        // ------------------------------------------------------------------ strings and errors

        [Fact]
        public void LoadSdfString_EachVersion_GivesTheVersionLatest_AndKeepsTheName()
        {
            foreach (string version in new[] { "1.4", "1.5", "1.6", "1.7", "1.8", "1.9", "1.10", "1.11", "1.12" })
            {
                var root = new Root();
                var errors = root.LoadSdfString(
                    $"<sdf version='{version}'><world name='w'><model name='m'><link name='l'/></model></world></sdf>");
                Assert.True(errors.Count == 0, $"{version}: {Messages(errors)}");
                Assert.Equal("1.12", root.Version);
                Assert.Equal("m", root.WorldByIndex(0)!.ModelByIndex(0)!.Name);
            }
        }

        [Fact]
        public void LoadSdfString_UnsupportedVersion_ReportsAConversionError()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.2'><world name='w'/></sdf>");

            Assert.Contains(errors, e => e.Code == ErrorCode.ConversionError &&
                                         e.Message == "Unable to convert from SDF version 1.2 to 1.12");
        }

        [Fact]
        public void Parse_UnsupportedVersion_KeepsTheTreeAndItsVersion()
        {
            var (tree, errors) = new SdfParser().Parse("<sdf version='1.2'><world name='w'><physics><gravity>0 0 -1</gravity></physics></world></sdf>");
            Assert.NotNull(tree);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("1.2", tree!.Version());
            Assert.NotNull(tree.TryAt("world/physics/gravity"));
        }

        [Fact]
        public void Parse_FlattenedDocumentWithEmptyRelativeTo_ReportsTheUnflattenError_Located()
        {
            // what the lgrs backup worlds look like: relative_to="" on poses of a flattened submodel
            const string xml =
                "<sdf version='1.7'><world name='w'><model name='m'>" +
                "<link name='A::l'><visual name='v'><pose relative_to=''>0 0 0 0 0 0</pose></visual></link>" +
                "</model></world></sdf>";
            var (tree, errors) = new SdfParser().Parse(xml);

            Assert.NotNull(tree);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Pose attribute 'relative_to' does not start with A", error.Message);
            Assert.Equal("1.12", tree!.Version());
            Assert.NotNull(tree.TryAt("world/model/model[A]/link[l]/visual"));
        }

        [Fact]
        public void Parse_MissingVersion_IsReportedByTheParserNotTheConverter()
        {
            var (_, errors) = new SdfParser().Parse("<sdf><world name='w'/></sdf>");
            Assert.Contains(errors, e => e.Code == ErrorCode.AttributeMissing);
        }

        [Fact]
        public void Parse_OriginalVersionIsRemembered()
        {
            var (tree, errors) = new SdfParser().Parse("<sdf version='1.5'><world name='w'/></sdf>");
            Assert.Empty(errors);
            Assert.Equal("1.12", tree!.Version());
            Assert.Equal("1.5", tree!.OriginalVersion);
        }
    }
}
