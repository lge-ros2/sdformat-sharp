// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Regression tests on hand-written samples that reproduce the structures CLOiSim's real SDF resources use
// (examples/data/cloisim/*). The samples are always run, also on CI, and the assertions read concrete values
// from the DOM, so a silently ignored element (e.g. a camera/lidar <noise><type>gaussian</type> child element,
// which turned noise off in 32 CLOiSim models) fails here instead of in the simulator.
//
// Every DOM test runs twice: on the file as loaded, and on the DOM of Load -> ToElement -> ToString -> Load.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class CloisimSampleTests
    {
        private static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "data", "cloisim");

        private static string PathOf(string file) => Path.Combine(Dir, file);

        /// <summary>Loads a sample; with <paramref name="roundTrip"/> the DOM of its re-loaded serialization.</summary>
        private static Root Open(string file, bool roundTrip)
        {
            var root = new Root();
            var errors = root.Load(PathOf(file));
            Assert.True(errors.Count == 0, $"{file}: {string.Join("; ", errors.Select(e => e.ToString()))}");
            if (!roundTrip)
                return root;

            var xml = root.ToElement().ToString();
            var reloaded = new Root();
            var reloadErrors = reloaded.LoadSdfString(xml);
            Assert.True(reloadErrors.Count == 0,
                $"{file}: re-loading the serialization failed: {string.Join("; ", reloadErrors.Select(e => e.ToString()))}\n{xml}");
            return reloaded;
        }

        private static string Serialize(string file) => Open(file, false).ToElement().ToString();

        // ---- Assertion helpers ---------------------------------------------------------------------------

        private static void Near(double expected, double actual, int digits = 9) => Assert.Equal(expected, actual, digits);

        private static void AssertVec(Vector3d v, double x, double y, double z)
        {
            Near(x, v.X);
            Near(y, v.Y);
            Near(z, v.Z);
        }

        /// <summary>Position and the authored roll/pitch/yaw of a pose, and the frame it is relative to.</summary>
        private static void AssertPose(SdfNamedPosedElement e, double x, double y, double z,
            double roll, double pitch, double yaw, string relativeTo = "")
        {
            Assert.Equal(relativeTo, e.PoseRelativeTo);
            AssertVec(e.RawPose.Position, x, y, z);
            AssertVec(e.RawPose.Euler, roll, pitch, yaw);
        }

        private static void AssertNoise(Noise n, NoiseType type, double mean, double stddev,
            double biasMean = 0, double biasStddev = 0)
        {
            Assert.Equal(type, n.Type);
            Near(mean, n.Mean, 12);
            Near(stddev, n.StdDev, 12);
            Near(biasMean, n.BiasMean, 12);
            Near(biasStddev, n.BiasStdDev, 12);
        }

        private static void AssertColor(Color c, float r, float g, float b, float a)
        {
            Assert.Equal(r, c.R);
            Assert.Equal(g, c.G);
            Assert.Equal(b, c.B);
            Assert.Equal(a, c.A);
        }

        private static Link L(Model m, string name) => Assert.IsType<Link>(m.LinkByName(name));
        private static Joint J(Model m, string name) => Assert.IsType<Joint>(m.JointByName(name));
        private static Sensor S(Link l, string name) => Assert.IsType<Sensor>(l.SensorByName(name));

        /// <summary>One line of XML of a plugin content element, without indentation or line breaks.</summary>
        private static string Flat(Element e) => Regex.Replace(e.ToString().Trim(), @"\s*\r?\n\s*", "");

        private static string Flat(Plugin p) => string.Concat(p.Contents.Select(Flat));

        private static string Text(Element e, string child) => e.FindElement(child)!.Value!.GetAsString();

        // ---- All samples ---------------------------------------------------------------------------------

        public static IEnumerable<object[]> SampleFiles() =>
            Directory.EnumerateFiles(Dir)
                .Where(f => f.EndsWith(".sdf") || f.EndsWith(".world"))
                .Select(f => new object[] { Path.GetFileName(f) })
                .OrderBy(f => (string)f[0], StringComparer.Ordinal);

        [Fact]
        public void Samples_AreFound()
        {
            var names = SampleFiles().Select(f => (string)f[0]).ToList();
            Assert.True(names.Count >= 5, $"only {names.Count} samples found in {Dir}");
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void Sample_LoadsWithoutErrors_AndIsConvertedToTheLatestVersion(string file)
        {
            var root = new Root();
            Assert.Empty(root.Load(PathOf(file)));
            Assert.Equal(SdfDocument.DefaultVersion, root.Version);
            Assert.Equal(SdfDocument.DefaultVersion, root.ToElement().GetAttribute("version")!.GetAsString());
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void Sample_SerializationIsStable(string file)
        {
            var first = Serialize(file);
            var again = new Root();
            Assert.Empty(again.LoadSdfString(first));
            Assert.Equal(first, again.ToElement().ToString());
        }

        [Theory]
        [InlineData("diffbot_sensors.sdf", "1.6")]
        [InlineData("manipulator_arm.sdf", "1.11")]
        [InlineData("warehouse_static.sdf", "1.7")]
        [InlineData("lab_world.world", "1.6")]
        [InlineData("terrain_world.world", "1.9")]
        public void Sample_DeclaresTheVersionItExercises(string file, string version)
        {
            var (element, errors) = new SdfParser().ParseFile(PathOf(file));
            Assert.Empty(errors);
            Assert.Equal(version, element!.OriginalVersion);
        }

        // ---- diffbot_sensors.sdf (SDF 1.6) ---------------------------------------------------------------

        private static Model Diffbot(bool roundTrip) => Assert.IsType<Model>(Open("diffbot_sensors.sdf", roundTrip).StandaloneModel);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_Structure(bool roundTrip)
        {
            var m = Diffbot(roundTrip);
            Assert.Equal("diffbot", m.Name);
            Assert.False(m.Static);
            Assert.True(m.AllowAutoDisable);
            Assert.Equal(new[] { "base_link", "lidar_link", "left_wheel", "right_wheel", "caster_link" },
                m.Links.Select(l => l.Name));
            Assert.Equal(new[] { "left_wheel_joint", "right_wheel_joint", "caster_joint", "lidar_joint" },
                m.Joints.Select(j => j.Name));
            Assert.Equal(new[] { "bumper_sensor", "imu_sensor", "gps_sensor", "front_camera", "depth_camera" },
                L(m, "base_link").Sensors.Select(s => s.Name));
            Assert.Equal(new[] { "laser", "laser_cpu" }, L(m, "lidar_link").Sensors.Select(s => s.Name));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_Poses_KeepTheAuthoredValues_AndFrameBecomesRelativeTo(bool roundTrip)
        {
            var m = Diffbot(roundTrip);
            AssertPose(m, 0.5, -1.25, 0, 0, 0, 1.5707);
            // <pose frame=''> is the empty frame: the pose has no relative_to.
            AssertPose(L(m, "base_link"), 0, 0, 0.0975, 0, 0, 0);
            // <pose frame='base_link'> of SDF 1.6 is <pose relative_to='base_link'> since 1.7.
            AssertPose(L(m, "lidar_link"), 0.2, 0, 0.2, 0, 0, 0, "base_link");
            AssertPose(L(m, "left_wheel"), 0, 0.21, -0.0315, -1.570796, 0, 0, "base_link");
            AssertPose(L(m, "right_wheel"), 0, -0.21, -0.0315, 1.570796, 0, 0, "base_link");
            AssertPose(L(m, "caster_link"), -0.2, 0, -0.06, 0, 0, 0, "base_link");

            var body = L(m, "base_link");
            AssertPose(body.VisualByName("body_visual")!, 0, 0, 0.05, 0, 0, -1.570796);
            AssertPose(body.CollisionByName("bumper_collision")!, 0.26, 0, 0, 0, 0, 0);
            AssertPose(S(body, "imu_sensor"), 0, 0, 0.1, 0, 0, 3.141593);
            AssertPose(S(body, "gps_sensor"), -0.1, 0, 0.3, 0, 0, 0);
            AssertPose(S(body, "front_camera"), 0.25, 0, 0.35, 0, 0.261799, 0);
            AssertPose(S(body, "depth_camera"), 0.25, 0.05, 0.35, 0, 0, 0);
            AssertPose(S(L(m, "lidar_link"), "laser_cpu"), 0, 0, 0.03, 0, 0, 0);
        }

        [Fact]
        public void Diffbot_Serialization_PrintsTheAuthoredPoses()
        {
            var xml = Serialize("diffbot_sensors.sdf");
            Assert.Contains("<pose>0.5 -1.25 0 0 0 1.5707</pose>", xml);
            Assert.Contains("<pose>0 0 0.0975 0 0 0</pose>", xml);
            Assert.Contains("<pose relative_to='base_link'>0.2 0 0.2 0 0 0</pose>", xml);
            Assert.Contains("<pose relative_to='base_link'>0 0.21 -0.0315 -1.570796 0 0</pose>", xml);
            Assert.Contains("<pose relative_to='base_link'>0 -0.21 -0.0315 1.570796 0 0</pose>", xml);
            Assert.Contains("<pose>0 0 0.1 0 0 3.141593</pose>", xml);
            Assert.Contains("<pose>0.25 0 0.35 0 0.261799 0</pose>", xml);
            Assert.DoesNotContain("frame=''", xml);
            Assert.DoesNotContain("frame='base_link'", xml.Replace("relative_to='base_link'", ""));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_WheelJoints_HaveAxesLimitsAndDynamics(bool roundTrip)
        {
            var m = Diffbot(roundTrip);

            var left = J(m, "left_wheel_joint");
            Assert.Equal(JointType.Continuous, left.Type);
            Assert.Equal("base_link", left.ParentName);
            Assert.Equal("left_wheel", left.ChildName);
            var la = Assert.IsType<JointAxis>(left.Axis);
            AssertVec(la.Xyz, 0, 1, 0);
            // use_parent_model_frame=1 of SDF 1.6 is xyz/@expressed_in='__model__' since 1.7.
            Assert.Equal("__model__", la.XyzExpressedIn);
            Near(20, la.Effort);
            Near(12.5, la.MaxVelocity);
            Near(0.05, la.Damping);
            Near(0.01, la.Friction);
            Assert.True(double.IsNegativeInfinity(la.Lower));
            Assert.True(double.IsPositiveInfinity(la.Upper));

            var right = J(m, "right_wheel_joint");
            Assert.Equal(JointType.Continuous, right.Type);
            var ra = Assert.IsType<JointAxis>(right.Axis);
            AssertVec(ra.Xyz, 0, 0, -1);
            Assert.Equal("", ra.XyzExpressedIn);
            Near(20, ra.Effort);
            Near(12.5, ra.MaxVelocity);
            Near(0.05, ra.Damping);
            Near(0, ra.Friction);

            Assert.Equal(JointType.Ball, J(m, "caster_joint").Type);
            Assert.Equal(JointType.Fixed, J(m, "lidar_joint").Type);
            Assert.Equal("lidar_link", J(m, "lidar_joint").ChildName);
        }

        [Fact]
        public void Diffbot_Serialization_WritesTheModelFrameOfTheWheelAxis()
        {
            var xml = Serialize("diffbot_sensors.sdf");
            Assert.Contains("<xyz expressed_in='__model__'>0 1 0</xyz>", xml);
            Assert.Contains("<xyz>0 0 -1</xyz>", xml);
            Assert.DoesNotContain("use_parent_model_frame", xml);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_LidarSensors_KeepTypeScanRangeAndGaussianNoise(bool roundTrip)
        {
            var lidar = L(Diffbot(roundTrip), "lidar_link");

            var gpu = S(lidar, "laser");
            // gpu_ray of SDF 1.6 is the gpu_lidar sensor since 1.7.
            Assert.Equal(SensorType.GpuLidar, gpu.Type);
            Assert.True(gpu.AlwaysOn);
            Near(20, gpu.UpdateRate);
            Assert.False(gpu.Visualize);
            var l = Assert.IsType<LidarSensor>(gpu.Lidar);
            Assert.Equal(720u, l.HorizontalScanSamples);
            Near(1, l.HorizontalScanResolution);
            Near(-3.141593, l.HorizontalScanMinAngle.Radians);
            Near(3.141593, l.HorizontalScanMaxAngle.Radians);
            Assert.Equal(1u, l.VerticalScanSamples);
            Near(0.12, l.RangeMin);
            Near(25, l.RangeMax);
            Near(0.01, l.RangeResolution);
            // <noise><type>gaussian</type> as a child element: this was silently ignored for months.
            AssertNoise(l.RangeNoise, NoiseType.Gaussian, 0.0, 0.01);

            var cpu = S(lidar, "laser_cpu");
            Assert.Equal(SensorType.Lidar, cpu.Type);
            Assert.False(cpu.AlwaysOn);
            Near(10, cpu.UpdateRate);
            var c = Assert.IsType<LidarSensor>(cpu.Lidar);
            Assert.Equal(360u, c.HorizontalScanSamples);
            Near(-1.5708, c.HorizontalScanMinAngle.Radians);
            Near(1.5708, c.HorizontalScanMaxAngle.Radians);
            Assert.Equal(16u, c.VerticalScanSamples);
            Near(1, c.VerticalScanResolution);
            Near(-0.261799, c.VerticalScanMinAngle.Radians);
            Near(0.261799, c.VerticalScanMaxAngle.Radians);
            Near(0.1, c.RangeMin);
            Near(10, c.RangeMax);
            Near(0.005, c.RangeResolution);
            AssertNoise(c.RangeNoise, NoiseType.Gaussian, 0.002, 0.03);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_Imu_HasPerAxisNoiseAndBias(bool roundTrip)
        {
            var s = S(L(Diffbot(roundTrip), "base_link"), "imu_sensor");
            Assert.Equal(SensorType.Imu, s.Type);
            Assert.True(s.AlwaysOn);
            Near(100, s.UpdateRate);
            var imu = Assert.IsType<ImuSensor>(s.Imu);

            AssertNoise(imu.AngularVelocityXNoise, NoiseType.Gaussian, 0.0, 0.0002, 0.0000075, 0.0000008);
            AssertNoise(imu.AngularVelocityYNoise, NoiseType.Gaussian, 0.0, 0.0003, 0.0000076, 0.0000009);
            AssertNoise(imu.AngularVelocityZNoise, NoiseType.None, 0, 0);
            AssertNoise(imu.LinearAccelerationXNoise, NoiseType.Gaussian, 0.0, 0.017, 0.1, 0.001);
            AssertNoise(imu.LinearAccelerationYNoise, NoiseType.Gaussian, 0.0, 0.018, 0.1, 0.001);
            AssertNoise(imu.LinearAccelerationZNoise, NoiseType.Gaussian, 0.0, 0.019, 0.1, 0.001);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_Cameras_KeepImageClipAndGaussianNoise(bool roundTrip)
        {
            var body = L(Diffbot(roundTrip), "base_link");

            var color = S(body, "front_camera");
            Assert.Equal(SensorType.Camera, color.Type);
            Assert.True(color.AlwaysOn);
            Assert.True(color.Visualize);
            Near(30, color.UpdateRate);
            var cam = Assert.IsType<CameraSensor>(color.Camera);
            Assert.Equal("front", cam.Name);
            Near(1.396263, cam.HorizontalFov);
            Assert.Equal(1280u, cam.ImageWidth);
            Assert.Equal(720u, cam.ImageHeight);
            Assert.Equal("R8G8B8", cam.ImageFormat);
            Near(0.05, cam.NearClip);
            Near(80, cam.FarClip);
            // <noise><type>gaussian</type><mean/><stddev/></noise> as child elements.
            AssertNoise(cam.ImageNoise, NoiseType.Gaussian, 0.01, 0.007);

            var depthSensor = S(body, "depth_camera");
            // depth of SDF 1.6 is the depth_camera sensor since 1.7.
            Assert.Equal(SensorType.DepthCamera, depthSensor.Type);
            Near(15, depthSensor.UpdateRate);
            var depth = Assert.IsType<CameraSensor>(depthSensor.Camera);
            Near(1.2113, depth.HorizontalFov);
            Assert.Equal(640u, depth.ImageWidth);
            Assert.Equal(480u, depth.ImageHeight);
            Assert.Equal("L16", depth.ImageFormat);
            Near(0.105, depth.NearClip);
            Near(10, depth.FarClip);
            AssertNoise(depth.ImageNoise, NoiseType.Gaussian, 0.001, 0.002);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_ContactAndGpsSensors(bool roundTrip)
        {
            var body = L(Diffbot(roundTrip), "base_link");

            var contact = S(body, "bumper_sensor");
            Assert.Equal(SensorType.Contact, contact.Type);
            Assert.True(contact.AlwaysOn);
            Near(50, contact.UpdateRate);
            Assert.Equal("bumper_collision", Assert.IsType<ContactSensor>(contact.ContactSensorData).CollisionName);
            Assert.NotNull(body.CollisionByName("bumper_collision"));

            var gps = S(body, "gps_sensor");
            Assert.Equal(SensorType.Gps, gps.Type);
            Assert.True(gps.AlwaysOn);
            Near(10, gps.UpdateRate);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_Geometry_Mesh_Box_Surface(bool roundTrip)
        {
            var body = L(Diffbot(roundTrip), "base_link");

            var visual = body.VisualByName("body_visual")!;
            Assert.Equal(GeometryType.Mesh, visual.Geom.Type);
            var mesh = Assert.IsType<Mesh>(visual.Geom.MeshShape);
            Assert.Equal("model://diffbot/meshes/body.dae", mesh.Uri);
            AssertVec(mesh.Scale, 0.001, 0.001, 0.001);
            var material = Assert.IsType<Material>(visual.MaterialInfo);
            AssertColor(material.Ambient, 0.3f, 0.3f, 0.3f, 1);
            AssertColor(material.Diffuse, 0.7f, 0.1f, 0.1f, 1);
            AssertColor(material.Specular, 0.01f, 0.01f, 0.01f, 1);

            var collision = body.CollisionByName("body_collision")!;
            Assert.Equal(GeometryType.Box, collision.Geom.Type);
            AssertVec(collision.Geom.BoxShape!.Size, 0.5, 0.4, 0.2);
            var surface = Assert.IsType<Surface>(collision.SurfaceInfo);
            var ode = Assert.IsType<OdeFriction>(surface.FrictionInfo!.Ode);
            Near(0.8, ode.Mu);
            Near(0.6, ode.Mu2);
            Near(0.01, ode.Slip1);
            Near(0.02, ode.Slip2);
            var contact = Assert.IsType<OdeContact>(surface.ContactInfo!.OdeParams);
            Near(1000000, contact.Kp);
            Near(100, contact.Kd);

            Near(12.5, body.Inertial.Mass);
            Near(0.25, body.Inertial.Ixx);
            Near(0.55, body.Inertial.Izz);
            AssertVec(body.Inertial.Pose.Position, 0.01, 0, 0.02);

            var wheel = L(Diffbot(roundTrip), "left_wheel").CollisionByName("collision")!;
            Assert.Equal(GeometryType.Cylinder, wheel.Geom.Type);
            Near(0.0975, wheel.Geom.CylinderShape!.Radius);
            Near(0.05, wheel.Geom.CylinderShape.Length);
            Near(1.5, wheel.SurfaceInfo!.FrictionInfo!.Ode!.Mu);
            Assert.Equal(GeometryType.Sphere, L(Diffbot(roundTrip), "caster_link").CollisionByName("collision")!.Geom.Type);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_ModelPlugin_KeepsTheCustomXml(bool roundTrip)
        {
            var m = Diffbot(roundTrip);
            var plugin = Assert.Single(m.Plugins);
            Assert.Equal("Micom", plugin.Name);
            Assert.Equal("libMicomPlugin.so", plugin.Filename);
            Assert.Equal(new[] { "wheel", "bumper", "imu", "ir", "update_rate" }, plugin.Contents.Select(c => c.Name));
            Assert.Equal(
                "<wheel><left>left_wheel_joint</left><right>right_wheel_joint</right><radius>0.0975</radius><separation>0.42</separation></wheel>" +
                "<bumper><sensor>bumper_sensor</sensor></bumper>" +
                "<imu>imu_sensor</imu>" +
                "<ir><sensor>ir1_sensor</sensor><sensor>ir2_sensor</sensor></ir>" +
                "<update_rate>20</update_rate>",
                Flat(plugin));
            var ir = plugin.Contents.Single(c => c.Name == "ir");
            Assert.Equal(2, ir.Children.Count);
            Assert.Equal("ir2_sensor", ir.Children[1].Value!.GetAsString());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Diffbot_SensorPlugins_KeepTheNestedXml(bool roundTrip)
        {
            var m = Diffbot(roundTrip);
            var body = L(m, "base_link");

            var imu = Assert.Single(S(body, "imu_sensor").Plugins);
            Assert.Equal(("ImuPlugin", "libImuPlugin.so"), (imu.Name, imu.Filename));
            Assert.Equal("<ros2><topic_name>imu</topic_name><frame_id>imu_link</frame_id></ros2>", Flat(imu));

            var camera = Assert.Single(S(body, "front_camera").Plugins);
            Assert.Equal(("CameraPlugin", "libCameraPlugin.so"), (camera.Name, camera.Filename));
            // CLOiSim placeholders such as {parts_name} are text, not markup.
            Assert.Equal("<ros2><topic_name>camera/image_raw</topic_name><frame_id>{parts_name}</frame_id></ros2>", Flat(camera));

            var depth = Assert.Single(S(body, "depth_camera").Plugins);
            Assert.Equal("DepthCameraPlugin", depth.Name);
            Assert.Equal("libCameraPlugin.so", depth.Filename);
            Assert.Equal("depth/image_raw", Text(depth.Contents[0], "topic_name"));

            var laser = Assert.Single(S(L(m, "lidar_link"), "laser").Plugins);
            Assert.Equal(("LaserPlugin", "libLaserPlugin.so"), (laser.Name, laser.Filename));
            Assert.Equal(
                "<ros2><topic_name>scan</topic_name><frame_id>{parts_name}</frame_id></ros2>" +
                "<output_type>LaserScan</output_type><intensity>false</intensity>",
                Flat(laser));

            Assert.Empty(S(body, "bumper_sensor").Plugins);
        }

        // ---- manipulator_arm.sdf (SDF 1.11) --------------------------------------------------------------

        private static Model Arm(bool roundTrip) => Assert.IsType<Model>(Open("manipulator_arm.sdf", roundTrip).StandaloneModel);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Arm_Structure_AndNestedGripperModel(bool roundTrip)
        {
            var m = Arm(roundTrip);
            Assert.Equal("manip_arm", m.Name);
            AssertPose(m, 2, 1, 0.1, 0, 0, 0.785398);
            Assert.Equal(new[] { "base_link", "shoulder_link", "upper_arm_link", "forearm_link", "wrist_link" },
                m.Links.Select(l => l.Name));
            Assert.Equal(new[] { "shoulder_pan_joint", "shoulder_lift_joint", "elbow_joint", "wrist_roll_joint", "tool_joint" },
                m.Joints.Select(j => j.Name));

            var frame = Assert.Single(m.Frames);
            Assert.Equal("tool_frame", frame.Name);

            var gripper = Assert.IsType<Model>(Assert.Single(m.Models));
            Assert.Equal("gripper", gripper.Name);
            Assert.Equal("tool_frame", gripper.PoseRelativeTo);
            Assert.Equal(new[] { "palm", "finger_left", "finger_right" }, gripper.Links.Select(l => l.Name));
            Assert.Equal(new[] { "finger_left_joint", "finger_right_joint" }, gripper.Joints.Select(j => j.Name));
            Assert.Equal("gripper::palm", J(m, "tool_joint").ChildName);
            Assert.Equal("wrist_link", J(m, "tool_joint").ParentName);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Arm_RelativeToChain_AndDegreesPose(bool roundTrip)
        {
            var m = Arm(roundTrip);
            AssertPose(L(m, "base_link"), 0, 0, 0, 0, 0, 0);
            AssertPose(L(m, "shoulder_link"), 0, 0, 0.1, 0, 0, 0, "base_link");
            // <pose degrees="true">0 0 0.1 0 90 0</pose> is read as radians.
            AssertPose(L(m, "upper_arm_link"), 0, 0, 0.1, 0, System.Math.PI / 2, 0, "shoulder_link");
            AssertPose(L(m, "forearm_link"), 0, 0, 0.3, 0, 0.5236, 0, "upper_arm_link");
            AssertPose(L(m, "wrist_link"), 0, 0, 0.25, 0, 0, 0, "forearm_link");
            AssertPose(J(m, "elbow_joint"), 0, 0, 0, 0, 0, 0, "forearm_link");
            AssertPose(m.FrameByName("tool_frame")!, 0, 0, 0.06, 0, 0, 0);
            Assert.Equal("wrist_link", m.FrameByName("tool_frame")!.AttachedTo);

            var gripper = m.Models[0];
            AssertPose(gripper.LinkByName("finger_left")!, 0, 0.03, 0.03, 0, 0, 0, "palm");
            AssertPose(gripper.LinkByName("finger_right")!, 0, -0.03, 0.03, 0, 0, 0, "palm");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Arm_RevoluteJoints_HaveLimitsAndDynamics(bool roundTrip)
        {
            var m = Arm(roundTrip);

            var pan = J(m, "shoulder_pan_joint");
            Assert.Equal(JointType.Revolute, pan.Type);
            var a = Assert.IsType<JointAxis>(pan.Axis);
            AssertVec(a.Xyz, 0, 0, 1);
            Assert.Equal("__model__", a.XyzExpressedIn);
            Near(-3.14159, a.Lower);
            Near(3.14159, a.Upper);
            Near(60, a.Effort);
            Near(2, a.MaxVelocity);
            Near(1.5, a.Damping);
            Near(0.2, a.Friction);

            var lift = J(m, "shoulder_lift_joint").Axis!;
            AssertVec(lift.Xyz, 0, 1, 0);
            Assert.Equal("", lift.XyzExpressedIn);
            Near(-1.2217, lift.Lower);
            Near(1.9199, lift.Upper);
            Near(80, lift.Effort);
            Near(1.5, lift.MaxVelocity);
            Near(2, lift.Damping);
            Near(0.1, lift.SpringReference);
            Near(5, lift.SpringStiffness);

            var elbow = J(m, "elbow_joint").Axis!;
            Near(-2, elbow.Lower);
            Near(2, elbow.Upper);
            Near(40, elbow.Effort);
            Near(2.5, elbow.MaxVelocity);

            var roll = J(m, "wrist_roll_joint");
            Assert.Equal(JointType.Continuous, roll.Type);
            Near(10, roll.Axis!.Effort);
            Near(4, roll.Axis.MaxVelocity);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Arm_Gripper_RightFingerMimicsTheLeftFinger(bool roundTrip)
        {
            var gripper = Arm(roundTrip).Models[0];

            var left = gripper.JointByName("finger_left_joint")!;
            Assert.Equal(JointType.Prismatic, left.Type);
            AssertVec(left.Axis!.Xyz, 0, -1, 0);
            Near(0, left.Axis.Lower);
            Near(0.03, left.Axis.Upper);
            Near(15, left.Axis.Effort);
            Near(0.2, left.Axis.MaxVelocity);
            Assert.Null(left.Axis.Mimic);

            var right = gripper.JointByName("finger_right_joint")!;
            Assert.Equal(JointType.Prismatic, right.Type);
            AssertVec(right.Axis!.Xyz, 0, 1, 0);
            var mimic = Assert.IsType<MimicConstraint>(right.Axis.Mimic);
            Assert.Equal("finger_left_joint", mimic.Joint);
            Assert.Equal("axis", mimic.Axis);
            Near(1, mimic.Multiplier);
            Near(0, mimic.Offset);
            Near(0, mimic.Reference);

            var friction = gripper.LinkByName("finger_left")!.CollisionByName("collision")!.SurfaceInfo!.FrictionInfo!.Ode!;
            Near(2, friction.Mu);
            Near(2, friction.Mu2);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Arm_Plugin_KeepsAttributesOfTheCustomElements(bool roundTrip)
        {
            var plugin = Assert.Single(Arm(roundTrip).Plugins);
            Assert.Equal(("JointControl", "libJointControlPlugin.so"), (plugin.Name, plugin.Filename));
            Assert.Equal(
                "<joint_names>" +
                "<joint name='shoulder_pan_joint' kp='120' kd='4'/>" +
                "<joint name='shoulder_lift_joint' kp='150' kd='6'/>" +
                "<joint name='elbow_joint' kp='100' kd='3'/>" +
                "</joint_names>" +
                "<update_rate>50</update_rate>",
                Flat(plugin));
            var joints = plugin.Contents[0].Children;
            Assert.Equal(3, joints.Count);
            Assert.Equal("elbow_joint", joints[2].GetAttribute("name")!.GetAsString());
            Assert.Equal("100", joints[2].GetAttribute("kp")!.GetAsString());
            Assert.Equal("3", joints[2].GetAttribute("kd")!.GetAsString());
        }

        [Fact]
        public void Arm_Serialization_PrintsTheAuthoredAnglesAndFrames()
        {
            var xml = Serialize("manipulator_arm.sdf");
            Assert.Contains("<pose>2 1 0.1 0 0 0.785398</pose>", xml);
            Assert.Contains("<pose relative_to='forearm_link'>0 0 0.25 0 0 0</pose>", xml);
            Assert.Contains("<pose relative_to='upper_arm_link'>0 0 0.3 0 0.5236 0</pose>", xml);
            Assert.Contains("<xyz expressed_in='__model__'>0 0 1</xyz>", xml);
            Assert.Contains("<mimic joint='finger_left_joint'", xml);
            Assert.DoesNotContain("degrees", xml);
        }

        // ---- warehouse_static.sdf (SDF 1.7) --------------------------------------------------------------

        private static Model Warehouse(bool roundTrip) => Assert.IsType<Model>(Open("warehouse_static.sdf", roundTrip).StandaloneModel);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warehouse_IsStatic_WithThreeLinks(bool roundTrip)
        {
            var m = Warehouse(roundTrip);
            Assert.True(m.Static);
            AssertPose(m, 10.5, -3.25, 0, 0, 0, -1.570796);
            Assert.Equal(new[] { "floor", "shelves", "walls" }, m.Links.Select(l => l.Name));
            AssertPose(L(m, "shelves"), 3, 2, 0, 0, 0, 0.261799);
            AssertPose(L(m, "walls"), 0, 0, 1.5, 0, 0, 0);
            Assert.Empty(m.Joints);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warehouse_Meshes_KeepUriScaleAndSubmesh(bool roundTrip)
        {
            var shelves = L(Warehouse(roundTrip), "shelves");

            var rack = Assert.IsType<Mesh>(shelves.VisualByName("rack_visual")!.Geom.MeshShape);
            Assert.Equal("file://models/warehouse_static/meshes/rack.dae", rack.Uri);
            AssertVec(rack.Scale, 0.01, 0.01, 0.01);
            Assert.Equal("", rack.Submesh);
            AssertPose(shelves.VisualByName("rack_visual")!, 0, 0, 0, 1.570796, 0, 0);

            var rackCollision = Assert.IsType<Mesh>(shelves.CollisionByName("rack_collision")!.Geom.MeshShape);
            Assert.Equal("file://models/warehouse_static/meshes/rack_collision.dae", rackCollision.Uri);
            AssertVec(rackCollision.Scale, 0.01, 0.01, 0.01);

            var crate = Assert.IsType<Mesh>(shelves.VisualByName("crate_visual")!.Geom.MeshShape);
            Assert.Equal("file://models/warehouse_static/meshes/crates.dae", crate.Uri);
            Assert.Equal("crate_large", crate.Submesh);
            Assert.True(crate.CenterSubmesh);
            AssertVec(crate.Scale, 1.5, 1.5, 0.5);

            var walls = L(Warehouse(roundTrip), "walls");
            var wallVisual = Assert.IsType<Mesh>(walls.VisualByName("wall_visual")!.Geom.MeshShape);
            Assert.Equal("file://models/warehouse_static/meshes/walls.obj", wallVisual.Uri);
            AssertVec(wallVisual.Scale, 1, 1, 1);
            Assert.Equal("", wallVisual.Submesh);
            var wallCollision = Assert.IsType<Mesh>(walls.CollisionByName("wall_collision")!.Geom.MeshShape);
            Assert.Equal("wall_collision", wallCollision.Submesh);
            Assert.False(wallCollision.CenterSubmesh);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warehouse_Materials_KeepScriptUriAndName(bool roundTrip)
        {
            var m = Warehouse(roundTrip);

            var floor = m.LinkByName("floor")!.VisualByName("floor_visual")!;
            Assert.False(floor.CastShadows);
            Assert.Equal("file://media/materials/scripts/gazebo.material", floor.MaterialInfo!.ScriptUri);
            Assert.Equal("Gazebo/Grey", floor.MaterialInfo.ScriptName);

            var wood = L(m, "shelves").VisualByName("crate_visual")!.MaterialInfo!;
            Assert.Equal("file://media/materials/scripts/gazebo.material", wood.ScriptUri);
            Assert.Equal("Gazebo/Wood", wood.ScriptName);

            // The PBR visual keeps its script as the fallback for renderers without PBR support.
            var rack = L(m, "shelves").VisualByName("rack_visual")!.MaterialInfo!;
            Assert.Equal("Warehouse/Rack", rack.ScriptName);
            Assert.StartsWith("materials/scripts/", rack.ScriptUri);
            AssertColor(rack.Diffuse, 0.9f, 0.8f, 0.7f, 1);
            AssertColor(rack.Ambient, 1, 1, 1, 1);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warehouse_PbrMaterials_KeepMapsAndFactors(bool roundTrip)
        {
            var m = Warehouse(roundTrip);

            var rack = m.LinkByName("shelves")!.VisualByName("rack_visual")!.MaterialInfo!;
            var metal = Assert.IsType<PbrWorkflow>(Assert.IsType<Pbr>(rack.PbrMaterial).GetWorkflow(PbrWorkflowType.Metal));
            Assert.Equal("materials/textures/rack_albedo.png", metal.AlbedoMap);
            Assert.Equal("materials/textures/rack_normal.png", metal.NormalMap);
            Assert.Equal("materials/textures/rack_metalness.png", metal.MetalnessMap);
            Assert.Equal("materials/textures/rack_roughness.png", metal.RoughnessMap);
            Near(0.7, metal.Metalness);
            Near(0.35, metal.Roughness);

            var wall = L(m, "walls").VisualByName("wall_visual")!;
            Near(0.25, wall.Transparency, 6);
            var wallMetal = Assert.IsType<PbrWorkflow>(wall.MaterialInfo!.PbrMaterial!.GetWorkflow(PbrWorkflowType.Metal));
            Assert.Equal("materials/textures/wall_albedo.png", wallMetal.AlbedoMap);
            Assert.Equal("materials/textures/wall_lightmap.png", wallMetal.LightMap);
            Assert.Equal(1u, wallMetal.LightMapTexCoordSet);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Warehouse_Collisions_KeepSurfaceFriction(bool roundTrip)
        {
            var m = Warehouse(roundTrip);

            var floor = m.LinkByName("floor")!.CollisionByName("floor_collision")!;
            Assert.Equal(GeometryType.Plane, floor.Geom.Type);
            AssertVec(floor.Geom.PlaneShape!.Normal, 0, 0, 1);
            Near(40, floor.Geom.PlaneShape.Size.X);
            Near(30, floor.Geom.PlaneShape.Size.Y);
            Near(100, floor.SurfaceInfo!.FrictionInfo!.Ode!.Mu);
            Near(50, floor.SurfaceInfo.FrictionInfo.Ode.Mu2);
            var contact = floor.SurfaceInfo.ContactInfo!.OdeParams!;
            Near(10000000, contact.Kp);
            Near(1, contact.Kd);
            Near(0.01, contact.MaxVel);
            Near(0.001, contact.MinDepth);

            var pillar = L(m, "walls").CollisionByName("pillar_collision")!;
            AssertPose(pillar, -4, 4, 0, 0, 0, 0);
            AssertVec(pillar.Geom.BoxShape!.Size, 0.6, 0.6, 3);
            Near(0.3, pillar.SurfaceInfo!.FrictionInfo!.Ode!.Mu);
            Near(0.3, pillar.SurfaceInfo.FrictionInfo.Ode.Mu2);
        }

        // ---- lab_world.world (SDF 1.6) -------------------------------------------------------------------

        private static World LabWorld(bool roundTrip)
        {
            var root = Open("lab_world.world", roundTrip);
            Assert.Null(root.StandaloneModel);
            return Assert.Single(root.Worlds);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_Settings(bool roundTrip)
        {
            var w = LabWorld(roundTrip);
            Assert.Equal("lab_world", w.Name);
            AssertVec(w.Gravity, 0, 0, -9.8);
            AssertVec(w.MagneticField, 6e-06, 2.3e-05, -4.2e-05);
            Assert.Equal(AtmosphereType.Adiabatic, w.AtmosphereInfo!.Type);

            var scene = Assert.IsType<Scene>(w.SceneInfo);
            AssertColor(scene.Ambient, 0.4f, 0.4f, 0.4f, 1);
            AssertColor(scene.Background, 0.7f, 0.8f, 0.9f, 1);
            Assert.False(scene.Shadows);
            Assert.False(scene.Grid);
            Assert.False(scene.OriginVisual);

            var gui = Assert.IsType<Gui>(w.GuiInfo);
            Assert.False(gui.Fullscreen);
            Assert.Equal("user_camera", gui.Camera!.Name);
            Assert.Equal("orbit", gui.Camera.ViewController);
            Assert.Equal("perspective", gui.Camera.ProjectionType);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_Physics(bool roundTrip)
        {
            var w = LabWorld(roundTrip);
            var physics = Assert.Single(w.PhysicsProfiles);
            Assert.Equal("default_physics", physics.Name);
            Assert.False(physics.IsDefault);
            Assert.Equal("ode", physics.EngineType);
            Near(0.002, physics.MaxStepSize);
            Near(1, physics.RealTimeFactor);
            Near(500, physics.RealTimeUpdateRate);

            var ode = Assert.IsType<PhysicsOde>(physics.Ode);
            Assert.Equal("quick", ode.SolverType);
            Assert.Equal(50, ode.SolverIters);
            Near(1.3, ode.SolverSor);
            Near(0.0001, ode.ConstraintsCfm);
            Near(0.2, ode.ConstraintsErp);
            Near(100, ode.ConstraintsContactMaxCorrectingVel);
            Near(0.001, ode.ConstraintsContactSurfaceLayer);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_SphericalCoordinates(bool roundTrip)
        {
            var sc = Assert.IsType<SphericalCoordinates>(LabWorld(roundTrip).SphericalCoordinatesInfo);
            Assert.Equal(SphericalCoordinates.SurfaceType.EarthWgs84, sc.Surface);
            Near(37.5665, sc.LatitudeDeg);
            Near(126.978, sc.LongitudeDeg);
            Near(38, sc.ElevationM);
            Near(15, sc.HeadingDeg);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_Lights(bool roundTrip)
        {
            var w = LabWorld(roundTrip);
            Assert.Equal(new[] { "sun", "ceiling_spot", "desk_lamp" }, w.Lights.Select(l => l.Name));

            var sun = w.Lights[0];
            Assert.Equal(LightType.Directional, sun.Type);
            Assert.True(sun.CastShadows);
            AssertPose(sun, 0, 0, 10, 0, 0, 0);
            AssertColor(sun.Diffuse, 0.8f, 0.8f, 0.8f, 1);
            AssertColor(sun.Specular, 0.2f, 0.2f, 0.2f, 1);
            AssertVec(sun.Direction, -0.5, 0.1, -0.9);
            Near(1000, sun.AttenuationRange);
            Near(0.9, sun.ConstantAttenuationFactor);
            Near(0.01, sun.LinearAttenuationFactor);
            Near(0.001, sun.QuadraticAttenuationFactor);

            var spot = w.Lights[1];
            Assert.Equal(LightType.Spot, spot.Type);
            Assert.False(spot.CastShadows);
            AssertPose(spot, 3, -2, 4, 0, 0, 0);
            AssertColor(spot.Diffuse, 1, 0.95f, 0.8f, 1);
            AssertVec(spot.Direction, 0, 0, -1);
            Near(12, spot.AttenuationRange);
            Near(0.5, spot.ConstantAttenuationFactor);
            Near(0.05, spot.LinearAttenuationFactor);
            Near(0.002, spot.QuadraticAttenuationFactor);
            Near(0.4, spot.SpotInnerAngle.Radians);
            Near(0.9, spot.SpotOuterAngle.Radians);
            Near(1.2, spot.SpotFalloff);

            var lamp = w.Lights[2];
            Assert.Equal(LightType.Point, lamp.Type);
            AssertPose(lamp, -2, 2, 1.2, 0, 0, 0);
            Near(6, lamp.AttenuationRange);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_InlineModels(bool roundTrip)
        {
            var w = LabWorld(roundTrip);
            Assert.Empty(w.Includes);
            Assert.Equal(new[] { "ground_plane", "test_table", "crate" }, w.Models.Select(m => m.Name));

            var ground = w.ModelByName("ground_plane")!;
            Assert.True(ground.Static);
            var groundCollision = ground.LinkByName("link")!.CollisionByName("collision")!;
            Assert.Equal(GeometryType.Plane, groundCollision.Geom.Type);
            AssertVec(groundCollision.Geom.PlaneShape!.Normal, 0, 0, 1);
            Near(100, groundCollision.Geom.PlaneShape.Size.X);
            Near(100, groundCollision.SurfaceInfo!.FrictionInfo!.Ode!.Mu);
            Near(50, groundCollision.SurfaceInfo.FrictionInfo.Ode.Mu2);
            var groundMaterial = ground.LinkByName("link")!.VisualByName("visual")!.MaterialInfo!;
            Assert.Equal("Gazebo/Grey", groundMaterial.ScriptName);
            Assert.Equal("file://media/materials/scripts/gazebo.material", groundMaterial.ScriptUri);

            var table = w.ModelByName("test_table")!;
            Assert.True(table.Static);
            AssertPose(table, -2, 2, 0, 0, 0, 0.785398);
            AssertPose(L(table, "top"), 0, 0, 0.74, 0, 0, 0);
            AssertVec(L(table, "top").VisualByName("top_visual")!.Geom.BoxShape!.Size, 1.4, 0.8, 0.04);
            AssertColor(L(table, "top").VisualByName("top_visual")!.MaterialInfo!.Diffuse, 0.6f, 0.4f, 0.25f, 1);

            var crate = w.ModelByName("crate")!;
            Assert.False(crate.Static);
            AssertPose(crate, 1.5, -0.75, 0.25, 0, 0, 0.3);
            var link = L(crate, "link");
            Near(8, link.Inertial.Mass);
            Near(0.33, link.Inertial.Iyy);
            var surface = link.CollisionByName("collision")!.SurfaceInfo!;
            Near(0.9, surface.FrictionInfo!.Ode!.Mu);
            Near(500000, surface.ContactInfo!.OdeParams!.Kp);
            Near(10, surface.ContactInfo.OdeParams.Kd);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_Actor_AndPlugins(bool roundTrip)
        {
            var w = LabWorld(roundTrip);

            var actor = Assert.Single(w.Actors);
            Assert.Equal("visitor", actor.Name);
            AssertPose(actor, 4.5, 1.25, 1.04109, 0, 0, 0);
            Assert.Equal("file://models/actor_human/meshes/walk.dae", actor.SkinFilename);
            Near(1, actor.SkinScale);
            var animation = Assert.Single(actor.Animations);
            Assert.Equal("walking", animation.Name);
            Assert.Equal("file://models/actor_human/meshes/walk.dae", animation.Filename);
            Assert.True(animation.InterpolateX);

            var plugin = Assert.Single(actor.Plugins);
            Assert.Equal(("visitor_plugin", "libActorsPlugin.so"), (plugin.Name, plugin.Filename));
            Assert.Equal(
                "<target>7.2 3.5 1.04109</target><target_weight>1.1</target_weight><obstacle_weight>1.5</obstacle_weight>" +
                "<animation_factor>3.1</animation_factor>" +
                "<ignore_obstacles><model>ground_plane</model><model>test_table</model></ignore_obstacles>",
                Flat(plugin));

            var worldPlugin = Assert.Single(w.Plugins);
            Assert.Equal(("rtf_control", "libRealTimeFactorDynamicControlPlugin.so"), (worldPlugin.Name, worldPlugin.Filename));
            Assert.Empty(worldPlugin.Contents);
        }

        [Fact]
        public void LabWorld_Serialization_PrintsTheAuthoredValues()
        {
            var xml = Serialize("lab_world.world");
            Assert.Contains("<pose>-2 2 0 0 0 0.785398</pose>", xml);
            Assert.Contains("<pose>1.5 -0.75 0.25 0 0 0.3</pose>", xml);
            Assert.Contains("<latitude_deg>37.5665</latitude_deg>", xml);
            Assert.Contains("<longitude_deg>126.978</longitude_deg>", xml);
            Assert.Contains("<script>", xml);
            Assert.Contains("<name>Gazebo/Grey</name>", xml);
        }

        // ---- terrain_world.world (SDF 1.9) ---------------------------------------------------------------

        private static World TerrainWorld(bool roundTrip) => Assert.Single(Open("terrain_world.world", roundTrip).Worlds);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TerrainWorld_SceneSkyAndFog(bool roundTrip)
        {
            var w = TerrainWorld(roundTrip);
            Assert.Equal("terrain_world", w.Name);

            var scene = Assert.IsType<Scene>(w.SceneInfo);
            AssertColor(scene.Ambient, 0.28f, 0.28f, 0.28f, 1);
            AssertColor(scene.Background, 0.8f, 0.88f, 0.96f, 1);

            var sky = Assert.IsType<Sky>(scene.SkySettings);
            Near(14, sky.Time);
            Near(6, sky.Sunrise);
            Near(19, sky.Sunset);
            Near(3, sky.CloudSpeed);
            Near(1.5, sky.CloudDirection.Radians);
            Near(0.4, sky.CloudHumidity);
            Near(0.6, sky.CloudMeanSize);
            AssertColor(sky.CloudAmbient, 0.7f, 0.7f, 0.7f, 1);

            var fog = Assert.IsType<Fog>(scene.FogSettings);
            AssertColor(fog.FogColor, 0.75f, 0.8f, 0.85f, 1);
            Assert.Equal("linear", fog.FogType);
            Near(20, fog.Start);
            Near(120, fog.End);
            Near(0.1, fog.Density);

            var physics = Assert.Single(w.PhysicsProfiles);
            Assert.Equal("terrain_physics", physics.Name);
            Assert.Equal("dart", physics.EngineType);
            Near(0.004, physics.MaxStepSize);
            Near(0.5, physics.RealTimeFactor);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TerrainWorld_Heightmap_KeepsSizeTexturesAndBlends(bool roundTrip)
        {
            var terrain = TerrainWorld(roundTrip).ModelByName("terrain")!;
            Assert.True(terrain.Static);
            // <pose degrees="true">0 0 -0.5 0 0 90</pose>
            AssertPose(terrain, 0, 0, -0.5, 0, 0, System.Math.PI / 2);

            var link = L(terrain, "link");
            var collision = Assert.IsType<Heightmap>(link.CollisionByName("collision")!.Geom.HeightmapShape);
            Assert.Equal("file://media/terrain/hills.png", collision.Uri);
            AssertVec(collision.Size, 129, 129, 12);
            AssertVec(collision.Position, 0, 0, -1);

            var visual = link.VisualByName("visual")!;
            Assert.Equal(GeometryType.Heightmap, visual.Geom.Type);
            var map = Assert.IsType<Heightmap>(visual.Geom.HeightmapShape);
            Assert.Equal("file://media/terrain/hills.png", map.Uri);
            AssertVec(map.Size, 129, 129, 12);
            AssertVec(map.Position, 0, 0, -1);
            Assert.False(map.UseTerrainPaging);

            Assert.Equal(3, map.Textures.Count);
            Assert.Equal(new[] { 10.0, 5.0, 20.0 }, map.Textures.Select(t => t.Size));
            Assert.Equal(new[]
            {
                "file://media/terrain/dirt_diffusespecular.png",
                "file://media/terrain/grass_diffusespecular.png",
                "file://media/terrain/fungus_diffusespecular.png",
            }, map.Textures.Select(t => t.Diffuse));
            Assert.All(map.Textures, t => Assert.Equal("file://media/terrain/flat_normal.png", t.Normal));

            Assert.Equal(2, map.Blends.Count);
            Assert.Equal(new[] { 2.0, 4.0 }, map.Blends.Select(b => b.MinHeight));
            Assert.Equal(new[] { 5.0, 5.0 }, map.Blends.Select(b => b.FadeDistance));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TerrainWorld_Rover_LidarNoiseRevolute2AndRelativeTo(bool roundTrip)
        {
            var rover = TerrainWorld(roundTrip).ModelByName("rover")!;
            AssertPose(rover, 0, 0, 1, 0, 0, 0);
            AssertPose(L(rover, "swing_arm"), -0.4, 0, -0.1, 0, 0, 0, "chassis");

            var sensor = S(L(rover, "chassis"), "livox");
            Assert.Equal(SensorType.GpuLidar, sensor.Type);
            Assert.True(sensor.AlwaysOn);
            Assert.Equal("/rover/points", sensor.Topic);
            AssertPose(sensor, 0.2, 0, 0.2, 0, 0, 0);
            var lidar = Assert.IsType<LidarSensor>(sensor.Lidar);
            Assert.Equal(1800u, lidar.HorizontalScanSamples);
            Near(-3.141592653589793, lidar.HorizontalScanMinAngle.Radians, 12);
            Near(3.141592653589793, lidar.HorizontalScanMaxAngle.Radians, 12);
            Assert.Equal(32u, lidar.VerticalScanSamples);
            Near(-0.436332, lidar.VerticalScanMinAngle.Radians);
            Near(0.261799, lidar.VerticalScanMaxAngle.Radians);
            Near(0.2, lidar.RangeMin);
            Near(70, lidar.RangeMax);
            Near(0.01, lidar.RangeResolution);
            // The attribute form <noise type="gaussian"> of SDF 1.7+.
            AssertNoise(lidar.RangeNoise, NoiseType.Gaussian, 0, 0.02);

            var swing = J(rover, "swing_joint");
            Assert.Equal(JointType.Revolute2, swing.Type);
            var axis = swing.GetAxis(0)!;
            AssertVec(axis.Xyz, 0, 1, 0);
            Near(-0.5, axis.Lower);
            Near(0.5, axis.Upper);
            var axis2 = swing.GetAxis(1)!;
            AssertVec(axis2.Xyz, 1, 0, 0);
            Near(-0.25, axis2.Lower);
            Near(0.25, axis2.Upper);
        }

        [Fact]
        public void TerrainWorld_Serialization_PrintsTheDegreePoseAsRadians()
        {
            var xml = Serialize("terrain_world.world");
            Assert.Contains("<pose>0 0 -0.5 0 0 1.5707963267948966</pose>", xml);
            Assert.DoesNotContain("degrees", xml);
        }
    }
}
