// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The SDF 1.9+ <pose> attributes `degrees` and `rotation_format` (euler_rpy | quat_xyzw), applied while loading.

using System;
using System.Collections.Generic;
using System.Linq;
using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class PoseAttributeTests
    {
        private const double Pi = System.Math.PI;
        private const double HalfPi = System.Math.PI / 2;
        private const double DegToRad = Pi / 180.0;

        // ---- Helpers -------------------------------------------------------------------------------------

        private static string Sdf(string body) => $"<sdf version='1.12'>{body}</sdf>";

        private static (Root Root, List<SdfError> Errors) Load(string body)
        {
            var root = new Root();
            var errors = root.LoadSdfString(Sdf(body));
            return (root, errors);
        }

        private static (Root Root, List<SdfError> Errors) LoadModel(string poseElement, string extra = "") =>
            Load($"<model name='m'>{poseElement}<link name='l'/>{extra}</model>");

        private static double RotationAngle(Quaterniond a, Quaterniond b)
        {
            var r = a.Normalized() * b.Normalized().Inverse();
            return 2.0 * System.Math.Atan2(System.Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z), System.Math.Abs(r.W));
        }

        private static void AssertPose(Pose3d actual, double x, double y, double z, Quaterniond rotation, double tolerance = 1e-12)
        {
            Assert.True((actual.Position - new Vector3d(x, y, z)).Length() <= tolerance, $"position {actual.Position}");
            double angle = RotationAngle(rotation, actual.Rotation);
            Assert.True(angle <= tolerance, $"rotation differs by {angle} rad: {actual.Rotation} vs {rotation}");
        }

        private static Quaterniond Rpy(double roll, double pitch, double yaw) => Quaterniond.FromEuler(roll, pitch, yaw);

        private static Quaterniond RpyDegrees(double roll, double pitch, double yaw) =>
            Quaterniond.FromEuler(roll * DegToRad, pitch * DegToRad, yaw * DegToRad);

        private static List<SdfError> WithoutIncludeErrors(IEnumerable<SdfError> errors) =>
            errors.Where(e => !e.Message.Contains("include", StringComparison.OrdinalIgnoreCase)).ToList();

        // ---- degrees -------------------------------------------------------------------------------------

        [Fact]
        public void Degrees_Model_ConvertsTheAnglesToRadians()
        {
            var (root, errors) = LoadModel("<pose degrees='true'>1 2 3 10 20 30</pose>");
            Assert.Empty(errors);
            AssertPose(root.StandaloneModel!.RawPose, 1, 2, 3, RpyDegrees(10, 20, 30));
        }

        [Theory]
        [InlineData(90, 0, 0)]
        [InlineData(0, 90, 0)]
        [InlineData(0, 0, 90)]
        [InlineData(180, 0, 180)]
        [InlineData(-180, -90, 180)]
        [InlineData(45.5, -30.25, 359.9)]
        [InlineData(720, 0, -450)]
        [InlineData(0.001, 0, 0)]
        [InlineData(1e-6, -1e-6, 1e-6)]
        [InlineData(33, 66, 99)]
        public void Degrees_Angles_AreMultipliedByPiOver180(double roll, double pitch, double yaw)
        {
            string text = FormattableString.Invariant($"0.5 -0.5 2 {roll} {pitch} {yaw}");
            var (root, errors) = LoadModel($"<pose degrees='true'>{text}</pose>");
            Assert.Empty(errors);
            var pose = root.StandaloneModel!.RawPose;
            AssertPose(pose, 0.5, -0.5, 2, RpyDegrees(roll, pitch, yaw));
            Assert.Equal(roll * DegToRad, pose.Euler.X, 14);
            Assert.Equal(pitch * DegToRad, pose.Euler.Y, 14);
            Assert.Equal(yaw * DegToRad, pose.Euler.Z, 14);
        }

        [Fact]
        public void Degrees_NinetyDegrees_IsExactlyHalfPiInTheOutput()
        {
            var (root, _) = LoadModel("<pose degrees='true'>0 0 0 0 0 90</pose>");
            Assert.Equal("0 0 0 0 0 1.5707963267948966", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void Degrees_PositionIsNotConverted()
        {
            var (root, _) = LoadModel("<pose degrees='true'>90 180 270 0 0 0</pose>");
            Assert.Equal(new Vector3d(90, 180, 270), root.StandaloneModel!.RawPose.Position);
            Assert.Equal(Pose3d.Zero.Rotation, root.StandaloneModel.RawPose.Rotation);
        }

        [Theory]
        [InlineData("true")]
        [InlineData("1")]
        [InlineData("TRUE")]
        [InlineData("True")]
        public void Degrees_TrueSpellings_AreAccepted(string value)
        {
            var (root, errors) = LoadModel($"<pose degrees='{value}'>0 0 0 0 0 90</pose>");
            Assert.Empty(errors);
            Assert.Equal(HalfPi, root.StandaloneModel!.RawPose.Euler.Z, 14);
        }

        [Theory]
        [InlineData("false")]
        [InlineData("0")]
        public void Degrees_FalseSpellings_KeepRadians(string value)
        {
            var (root, errors) = LoadModel($"<pose degrees='{value}'>0 0 0 0 0 1.5</pose>");
            Assert.Empty(errors);
            Assert.Equal("0 0 0 0 0 1.5", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void Degrees_False_AndExplicitEulerRpy_KeepTheAuthoredText()
        {
            var (root, errors) = LoadModel("<pose degrees='false' rotation_format='euler_rpy'>0.5 0.25 0.125 1.5707 -1.5708 3.14159</pose>");
            Assert.Empty(errors);
            Assert.Equal("0.5 0.25 0.125 1.5707 -1.5708 3.14159", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void Degrees_WithRelativeTo_KeepsTheFrame()
        {
            var (root, errors) = Load(
                "<model name='m'><frame name='f'/><link name='l'><pose relative_to='f' degrees='true'>0 0 1 0 0 90</pose></link></model>");
            Assert.Empty(errors);
            var link = root.StandaloneModel!.Links.Single();
            Assert.Equal("f", link.PoseRelativeTo);
            AssertPose(link.RawPose, 0, 0, 1, RpyDegrees(0, 0, 90));
        }

        [Fact]
        public void Degrees_ValueWithNewlinesAndTabs_IsParsed()
        {
            var (root, errors) = LoadModel("<pose degrees='true'>\n\t1 2   3\n\t10\t20 30\n</pose>");
            Assert.Empty(errors);
            AssertPose(root.StandaloneModel!.RawPose, 1, 2, 3, RpyDegrees(10, 20, 30));
        }

        [Fact]
        public void Degrees_EmptyPose_IsTheZeroPose()
        {
            var (root, errors) = LoadModel("<pose degrees='true'/>");
            Assert.Empty(errors);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        // ---- quat_xyzw -----------------------------------------------------------------------------------

        [Fact]
        public void Quaternion_IdentityIsTheZeroRotation()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw'>1 2 3 0 0 0 1</pose>");
            Assert.Empty(errors);
            var pose = root.StandaloneModel!.RawPose;
            Assert.Equal(new Vector3d(1, 2, 3), pose.Position);
            Assert.Equal(Quaterniond.Identity, pose.Rotation);
            Assert.Equal("1 2 3 0 0 0", pose.ToString());
        }

        [Fact]
        public void Quaternion_ValuesAreReadAsXyzw_WithWLast()
        {
            double s = System.Math.Sqrt(0.5);
            // x y z w: 90 degrees about x, then about y, then about z.
            var (rx, _) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 {s:R} 0 0 {s:R}</pose>");
            var (ry, _) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 0 {s:R} 0 {s:R}</pose>");
            var (rz, _) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 0 0 {s:R} {s:R}</pose>");
            Assert.Equal(HalfPi, rx.StandaloneModel!.RawPose.Euler.X, 12);
            Assert.Equal(HalfPi, ry.StandaloneModel!.RawPose.Euler.Y, 12);
            Assert.Equal(HalfPi, rz.StandaloneModel!.RawPose.Euler.Z, 12);
        }

        [Theory]
        [InlineData(0.1, 0.2, 0.3)]
        [InlineData(-1.0, 0.5, 2.0)]
        [InlineData(3.0, -1.2, -2.5)]
        [InlineData(0.0, 0.0, 3.14159)]
        public void Quaternion_AnyQuaternion_GivesTheSameRotation(double roll, double pitch, double yaw)
        {
            var q = Rpy(roll, pitch, yaw);
            string text = FormattableString.Invariant($"4 5 6 {q.X:R} {q.Y:R} {q.Z:R} {q.W:R}");
            var (root, errors) = LoadModel($"<pose rotation_format='quat_xyzw'>{text}</pose>");
            Assert.Empty(errors);
            AssertPose(root.StandaloneModel!.RawPose, 4, 5, 6, q);
        }

        [Fact]
        public void Quaternion_NegatedQuaternion_IsTheSameRotation()
        {
            var q = Rpy(0.3, -0.2, 1.1);
            string pos = FormattableString.Invariant($"{q.X:R} {q.Y:R} {q.Z:R} {q.W:R}");
            string neg = FormattableString.Invariant($"{-q.X:R} {-q.Y:R} {-q.Z:R} {-q.W:R}");
            var (a, _) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 {pos}</pose>");
            var (b, _) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 {neg}</pose>");
            Assert.Equal(a.StandaloneModel!.RawPose.ToString(), b.StandaloneModel!.RawPose.ToString());
        }

        [Theory]
        [InlineData("0 0 0 0 0 2 2", 0, 0, HalfPi)]
        [InlineData("0 0 0 3 0 0 3", HalfPi, 0, 0)]
        [InlineData("0 0 0 0 0 0 5", 0, 0, 0)]
        [InlineData("0 0 0 0 0 1e-3 1e-3", 0, 0, HalfPi)]
        public void Quaternion_NonUnitQuaternion_IsNormalized(string text, double roll, double pitch, double yaw)
        {
            var (root, errors) = LoadModel($"<pose rotation_format='quat_xyzw'>{text}</pose>");
            Assert.Empty(errors);
            var e = root.StandaloneModel!.RawPose.Euler;
            Assert.Equal(roll, e.X, 12);
            Assert.Equal(pitch, e.Y, 12);
            Assert.Equal(yaw, e.Z, 12);
        }

        [Fact]
        public void Quaternion_LargeNonUnitQuaternion_IsNormalized()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw'>0 0 0 100 200 300 400</pose>");
            Assert.Empty(errors);
            var q = root.StandaloneModel!.RawPose.Rotation;
            Assert.Equal(1.0, q.Length(), 14);
            Assert.True(RotationAngle(new Quaterniond(4, 1, 2, 3), q) < 1e-12);
        }

        [Fact]
        public void Quaternion_AllZero_BecomesTheIdentityLikeGzMath()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw'>1 2 3 0 0 0 0</pose>");
            Assert.Empty(errors);
            Assert.Equal("1 2 3 0 0 0", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void Quaternion_AtTheGimbalLock_GivesStableText()
        {
            double s = System.Math.Sqrt(0.5);
            var (root, errors) = LoadModel($"<pose rotation_format='quat_xyzw'>0 0 0 0 {s:R} 0 {s:R}</pose>");
            Assert.Empty(errors);
            var pose = root.StandaloneModel!.RawPose;
            Assert.Equal(HalfPi, pose.Euler.Y, 12);
            Assert.Equal(0.0, pose.Euler.X, 12);
            Assert.Equal(0.0, pose.Euler.Z, 12);
        }

        [Fact]
        public void Quaternion_DegreesFalse_IsAccepted()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw' degrees='false'>0 0 0 0 0 0 1</pose>");
            Assert.Empty(errors);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void Quaternion_EmptyPose_IsTheZeroPose()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw'/>");
            Assert.Empty(errors);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void EulerRpy_Explicit_ReadsSixValues()
        {
            var (root, errors) = LoadModel("<pose rotation_format='euler_rpy'>1 2 3 0.1 0.2 0.3</pose>");
            Assert.Empty(errors);
            Assert.Equal("1 2 3 0.1 0.2 0.3", root.StandaloneModel!.RawPose.ToString());
        }

        // ---- Errors --------------------------------------------------------------------------------------

        [Fact]
        public void Quaternion_WithDegreesTrue_IsAnError()
        {
            var (root, errors) = LoadModel("<pose rotation_format='quat_xyzw' degrees='true'>0 0 0 0 0 0 1</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Contains("degrees", error.Message);
            Assert.Contains("quat_xyzw", error.Message);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void Quaternion_WithDegreesTrue_AndNoValue_IsAnError()
        {
            var (_, errors) = LoadModel("<pose rotation_format='quat_xyzw' degrees='true'/>");
            Assert.Contains(errors, e => e.Code == ErrorCode.ParameterError);
        }

        [Theory]
        [InlineData("0 0 0 0 0 1")]          // 6 values
        [InlineData("0 0 0 0 0 0 0 1")]      // 8 values
        [InlineData("0 0 0")]
        [InlineData("0 0 0 0 0 0 1 0")]
        public void Quaternion_WrongNumberOfValues_IsAnError(string text)
        {
            var (root, errors) = LoadModel($"<pose rotation_format='quat_xyzw'>{text}</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Contains("7 values", error.Message);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Theory]
        [InlineData("0 0 0 0 0 0 1")]        // 7 values
        [InlineData("0 0 0 0 0")]            // 5
        [InlineData("0 0 0 0 0 0 0 0")]
        public void Euler_WrongNumberOfValues_IsAnError(string text)
        {
            var (root, errors) = LoadModel($"<pose degrees='true'>{text}</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Contains("6 values", error.Message);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void SevenValues_WithoutAnyAttribute_IsAnError()
        {
            var (root, errors) = LoadModel("<pose>0 0 0 0 0 0 1</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Theory]
        [InlineData("quat_wxyz")]
        [InlineData("QUAT_XYZW")]
        [InlineData("euler")]
        [InlineData("quaternion")]
        [InlineData("rpy")]
        [InlineData("euler_rpy2")]
        public void UnknownRotationFormat_IsAnError(string format)
        {
            var (root, errors) = LoadModel($"<pose rotation_format='{format}'>0 0 0 0 0 0 1</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Contains(format, error.Message);
            Assert.Contains("euler_rpy", error.Message);
            Assert.Contains("quat_xyzw", error.Message);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Theory]
        [InlineData("yes")]
        [InlineData("2")]
        [InlineData("on")]
        public void InvalidDegreesValue_IsAnError(string value)
        {
            var (root, errors) = LoadModel($"<pose degrees='{value}'>0 0 0 0 0 90</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Contains("degrees", error.Message);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Theory]
        [InlineData("degrees='true'", "0 0 0 0 0 nan")]
        [InlineData("degrees='true'", "0 0 0 0 0 inf")]
        [InlineData("degrees='true'", "0 0 0 0 0 x")]
        [InlineData("rotation_format='quat_xyzw'", "0 0 0 0 0 0 nan")]
        [InlineData("rotation_format='quat_xyzw'", "0 0 0 0 0 0 inf")]
        [InlineData("rotation_format='quat_xyzw'", "0 0 0 0 0 0 w")]
        public void NonFiniteOrNonNumericValues_AreAnError(string attributes, string text)
        {
            var (_, errors) = LoadModel($"<pose {attributes}>{text}</pose>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
        }

        [Fact]
        public void InvalidPose_ReportsTheLine()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.12'>\n<model name='m'>\n<pose rotation_format='bogus'>0 0 0 0 0 0</pose>\n<link name='l'/></model></sdf>");
            var error = Assert.Single(errors);
            Assert.Equal(3, error.LineNumber);
        }

        [Fact]
        public void SeveralInvalidPoses_AreAllReported_AndTheValidOnesStillLoad()
        {
            var (root, errors) = Load(
                "<model name='m'><pose degrees='maybe'>0 0 0 0 0 0</pose>" +
                "<link name='a'><pose degrees='true'>0 0 0 0 0 90</pose></link>" +
                "<link name='b'><pose rotation_format='quat_xyzw'>0 0 0 0 0 1</pose></link></model>");
            Assert.Equal(2, errors.Count(e => e.Code == ErrorCode.ParameterError));
            var links = root.StandaloneModel!.Links;
            Assert.Equal(HalfPi, links.Single(l => l.Name == "a").RawPose.Euler.Z, 14);
            Assert.Equal(Pose3d.Zero, links.Single(l => l.Name == "b").RawPose);
        }

        // ---- Everywhere a pose can appear ---------------------------------------------------------------

        private const string DegPose = "<pose degrees='true'>1 2 3 10 20 30</pose>";
        private const string QuatPose = "<pose rotation_format='quat_xyzw'>1 2 3 0 0 0.7071067811865476 0.7071067811865476</pose>";

        private static void AssertDegPose(Pose3d pose) => AssertPose(pose, 1, 2, 3, RpyDegrees(10, 20, 30));
        private static void AssertQuatPose(Pose3d pose) => AssertPose(pose, 1, 2, 3, Rpy(0, 0, HalfPi));

        [Fact]
        public void Poses_OfModelsLinksJointsFramesAndSensors_UseTheAttributes()
        {
            var (root, errors) = Load(
                $"<model name='m'>{DegPose}" +
                $"<frame name='f'>{QuatPose}</frame>" +
                $"<link name='a'>{QuatPose}" +
                $"<sensor name='s' type='imu'>{DegPose}</sensor>" +
                $"<visual name='v'>{QuatPose}<geometry><box><size>1 1 1</size></box></geometry></visual>" +
                $"<collision name='c'>{DegPose}<geometry><box><size>1 1 1</size></box></geometry></collision>" +
                "</link>" +
                "<link name='b'/>" +
                $"<joint name='j' type='fixed'><parent>a</parent><child>b</child>{DegPose}</joint>" +
                "</model>");
            Assert.Empty(errors);
            var model = root.StandaloneModel!;
            AssertDegPose(model.RawPose);
            AssertQuatPose(model.Frames.Single().RawPose);
            var link = model.Links.Single(l => l.Name == "a");
            AssertQuatPose(link.RawPose);
            AssertDegPose(link.Sensors.Single().RawPose);
            AssertQuatPose(link.Visuals.Single().RawPose);
            AssertDegPose(link.Collisions.Single().RawPose);
            AssertDegPose(model.Joints.Single().RawPose);
        }

        [Fact]
        public void Poses_OfWorldLightsFramesAndModels_UseTheAttributes()
        {
            var (root, errors) = Load(
                "<world name='w'>" +
                $"<light name='sun' type='directional'>{DegPose}</light>" +
                $"<light name='lamp' type='point'>{QuatPose}</light>" +
                $"<frame name='wf'>{QuatPose}</frame>" +
                $"<model name='m'>{DegPose}<link name='l'/></model>" +
                "</world>");
            Assert.Empty(errors);
            var world = root.Worlds.Single();
            AssertDegPose(world.Lights.Single(l => l.Name == "sun").RawPose);
            AssertQuatPose(world.Lights.Single(l => l.Name == "lamp").RawPose);
            AssertQuatPose(world.Frames.Single().RawPose);
            AssertDegPose(world.Models.Single().RawPose);
        }

        [Fact]
        public void Poses_OfLightsInsideLinks_UseTheAttributes()
        {
            var (root, errors) = Load($"<model name='m'><link name='l'><light name='spot' type='spot'>{DegPose}</light></link></model>");
            Assert.Empty(errors);
            AssertDegPose(root.StandaloneModel!.Links.Single().Lights.Single().RawPose);
        }

        [Fact]
        public void Poses_OfStandaloneLights_UseTheAttributes()
        {
            var (root, errors) = Load($"<light name='sun' type='directional'>{QuatPose}</light>");
            Assert.Empty(errors);
            AssertQuatPose(root.StandaloneLight!.RawPose);
        }

        [Fact]
        public void Poses_OfNestedModels_UseTheAttributes()
        {
            var (root, errors) = Load(
                $"<model name='outer'><link name='l'/><model name='inner'>{DegPose}<link name='l2'>{QuatPose}</link></model></model>");
            Assert.Empty(errors);
            var inner = root.StandaloneModel!.Models.Single();
            AssertDegPose(inner.RawPose);
            AssertQuatPose(inner.Links.Single().RawPose);
        }

        [Fact]
        public void Poses_OfIncludes_UseTheAttributes()
        {
            var (root, errors) = Load(
                $"<world name='w'><include><uri>file:///does/not/exist</uri><name>a</name>{DegPose}</include>" +
                $"<include><uri>file:///does/not/exist</uri><name>b</name>{QuatPose}</include>" +
                $"<model name='m'><link name='l'/><include><uri>file:///does/not/exist</uri><name>c</name>{DegPose}</include></model></world>");
            Assert.Empty(WithoutIncludeErrors(errors));
            var world = root.Worlds.Single();
            AssertDegPose(world.Includes.Single(i => i.Name == "a").RawPose);
            AssertQuatPose(world.Includes.Single(i => i.Name == "b").RawPose);
            AssertDegPose(world.Models.Single().Includes.Single().RawPose);
        }

        [Fact]
        public void Poses_OfInertials_UseTheAttributes()
        {
            var (root, errors) = Load(
                "<model name='m'><link name='l'><inertial><mass>1</mass>" +
                $"{DegPose}</inertial></link></model>");
            Assert.Empty(errors);
            AssertDegPose(root.StandaloneModel!.Links.Single().Inertial.Pose);
        }

        [Fact]
        public void Poses_OfPluginContent_AreLeftAlone()
        {
            var parser = new SdfParser();
            var (element, errors) = parser.Parse(Sdf(
                "<model name='m'><link name='l'/><plugin name='p' filename='f'>" +
                "<pose degrees='true'>1 2 3 4 5 6</pose><pose>free text</pose></plugin></model>"));
            Assert.Empty(errors);
            var plugin = element!.FindElement("model")!.FindElement("plugin")!;
            var first = plugin.Children.First(c => c.Name == "pose");
            Assert.True(first.HasAttribute("degrees"));
            Assert.Equal("1 2 3 4 5 6", first.Value!.GetAsString());
        }

        // ---- Normalization at the parser and on a tree built in code ---------------------------------------

        [Fact]
        public void Parser_RewritesThePoseElementToRadiansRpyWithoutTheAttributes()
        {
            var (element, errors) = new SdfParser().Parse(Sdf(
                "<model name='m'><pose relative_to='x' degrees='true'>1 2 3 0 0 90</pose><link name='l'/></model>"));
            Assert.Empty(errors);
            var pose = element!.FindElement("model")!.FindElement("pose")!;
            Assert.Equal("1 2 3 0 0 1.5707963267948966", pose.Value!.GetAsString());
            Assert.False(pose.HasAttribute("degrees"));
            Assert.False(pose.HasAttribute("rotation_format"));
            Assert.Equal("x", pose.GetAttribute("relative_to")!.GetAsString());
        }

        [Fact]
        public void Parser_RewritesAQuaternionPoseElement()
        {
            var (element, errors) = new SdfParser().Parse(Sdf(
                "<model name='m'><pose rotation_format='quat_xyzw'>1 2 3 0 0 1 0</pose><link name='l'/></model>"));
            Assert.Empty(errors);
            var pose = element!.FindElement("model")!.FindElement("pose")!;
            var numbers = pose.Value!.GetAsString().Split(' ').Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(6, numbers.Length);
            Assert.Equal(new[] { 1.0, 2.0, 3.0, 0.0, 0.0 }, numbers.Take(5).ToArray());
            Assert.Equal(Pi, System.Math.Abs(numbers[5]), 14);
            Assert.False(pose.HasAttribute("rotation_format"));
        }

        [Fact]
        public void Parser_LeavesAPlainPoseTextUntouched()
        {
            var (element, errors) = new SdfParser().Parse(Sdf("<model name='m'><pose>\n  1.5707  0 0\t0 0 -0\n</pose><link name='l'/></model>"));
            Assert.Empty(errors);
            Assert.Equal("1.5707  0 0\t0 0 -0", element!.FindElement("model")!.FindElement("pose")!.Value!.GetAsString());
        }

        [Fact]
        public void Parser_ReportsInvalidPoseAttributes_AndKeepsTheElement()
        {
            var (element, errors) = new SdfParser().Parse(Sdf("<model name='m'><pose rotation_format='nope'>0 0 0 0 0 0</pose></model>"));
            Assert.Single(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.NotNull(element);
        }

        private static Element BuildModelTree(string poseText, params (string Key, string Value)[] attributes)
        {
            var sdf = new Element { Name = "sdf" };
            sdf.AddAttribute("version", "string", "1.12", true);
            sdf.GetAttribute("version")!.SetFromString("1.12");

            var model = new Element { Name = "model" };
            model.AddAttribute("name", "string", "", true);
            model.GetAttribute("name")!.SetFromString("m");
            sdf.InsertElement(model);

            var pose = new Element { Name = "pose" };
            foreach (var (key, value) in attributes)
            {
                pose.AddAttribute(key, "string", "", false);
                pose.GetAttribute(key)!.SetFromString(value);
            }
            pose.AddValue("string", "0 0 0 0 0 0", false);
            pose.Value!.SetFromString(poseText);
            model.InsertElement(pose);

            var link = new Element { Name = "link" };
            link.AddAttribute("name", "string", "", true);
            link.GetAttribute("name")!.SetFromString("l");
            model.InsertElement(link);
            return sdf;
        }

        [Fact]
        public void LoadFromElement_AppliesDegreesOfATreeBuiltInCode()
        {
            var tree = BuildModelTree("1 2 3 10 20 30", ("degrees", "true"));
            var root = new Root();
            var errors = root.LoadFromElement(tree);
            Assert.Empty(errors);
            AssertPose(root.StandaloneModel!.RawPose, 1, 2, 3, RpyDegrees(10, 20, 30));
            Assert.False(tree.FindElement("model")!.FindElement("pose")!.HasAttribute("degrees"));
        }

        [Fact]
        public void LoadFromElement_AppliesQuaternionsOfATreeBuiltInCode()
        {
            var tree = BuildModelTree("0 0 0 0 0 0.7071067811865476 0.7071067811865476", ("rotation_format", "quat_xyzw"));
            var root = new Root();
            Assert.Empty(root.LoadFromElement(tree));
            Assert.Equal(HalfPi, root.StandaloneModel!.RawPose.Euler.Z, 12);
        }

        [Fact]
        public void LoadFromElement_WithConfig_AppliesTheAttributesToo()
        {
            var tree = BuildModelTree("0 0 0 0 0 180", ("degrees", "true"));
            var root = new Root();
            Assert.Empty(root.LoadFromElement(tree, new ParserConfig()));
            Assert.Equal(Pi, root.StandaloneModel!.RawPose.Euler.Z, 14);
        }

        [Fact]
        public void LoadFromElement_ReportsInvalidPosesOfATreeBuiltInCode()
        {
            var tree = BuildModelTree("0 0 0 0 0 0", ("rotation_format", "quat_xyzw"));
            var root = new Root();
            var errors = root.LoadFromElement(tree);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Equal(Pose3d.Zero, root.StandaloneModel!.RawPose);
        }

        [Fact]
        public void LoadFromElement_DeclaredButUnsetAttributes_MeanTheDefaults()
        {
            var tree = BuildModelTree("0 0 0 0 0 1.5", ("degrees", ""), ("rotation_format", ""));
            var root = new Root();
            Assert.Empty(root.LoadFromElement(tree));
            Assert.Equal("0 0 0 0 0 1.5", root.StandaloneModel!.RawPose.ToString());
        }

        [Fact]
        public void LoadFromElement_AfterTheParser_DoesNotReportErrorsTwice()
        {
            var root = new Root();
            var errors = root.LoadSdfString(Sdf("<model name='m'><pose rotation_format='bogus'>0 0 0 0 0 0</pose><link name='l'/></model>"));
            Assert.Single(errors, e => e.Code == ErrorCode.ParameterError);
        }

        [Fact]
        public void Clone_OfALoadedRoot_KeepsTheNormalizedPose()
        {
            var (root, errors) = LoadModel(DegPose);
            Assert.Empty(errors);
            var clone = root.Clone();
            AssertDegPose(clone.StandaloneModel!.RawPose);
        }

        // ---- Serialization: radians rpy, no attributes, same rotation after reload -------------------------

        [Theory]
        [InlineData("<pose degrees='true'>1 2 3 10 20 30</pose>")]
        [InlineData("<pose degrees='true'>0 0 0 0 90 0</pose>")]
        [InlineData("<pose degrees='true'>0 0 0 45 -90 -45</pose>")]
        [InlineData("<pose degrees='true'>0 0 0 180 0 180</pose>")]
        [InlineData("<pose degrees='true' relative_to='base'>0.5 0.5 0.5 1 2 3</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>1 2 3 0 0 0.7071067811865476 0.7071067811865476</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>0 0 0 0.5 0.5 0.5 0.5</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>0 0 0 0 0.7071067811865476 0 0.7071067811865476</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>0 0 0 0 -0.7071067811865476 0 0.7071067811865476</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>0 0 0 1 0 0 0</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>0 0 0 0 0 0 -1</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw'>7 8 9 3 4 5 6</pose>")]
        [InlineData("<pose rotation_format='quat_xyzw' degrees='false'>0 0 0 0.1 0.2 0.3 0.9</pose>")]
        public void Serialization_WritesRadiansRpyWithoutAttributes_AndReloadsToTheSameRotation(string poseElement)
        {
            var (root, errors) = Load($"<model name='m'><frame name='base'/>{poseElement}<link name='l'/></model>");
            Assert.Empty(errors);
            var original = root.StandaloneModel!.RawPose;

            string xml = root.ToElement().ToString();
            Assert.DoesNotContain("degrees", xml);
            Assert.DoesNotContain("rotation_format", xml);

            var reloaded = new Root();
            Assert.Empty(reloaded.LoadSdfString(xml));
            var pose = reloaded.StandaloneModel!.RawPose;
            Assert.True(RotationAngle(original.Rotation, pose.Rotation) < 1e-12);
            Assert.True((original.Position - pose.Position).Length() < 1e-12);
            Assert.Equal(original.ToString(), pose.ToString());

            // And the text is stable from here on.
            Assert.Equal(xml, reloaded.ToElement().ToString());
        }

        [Fact]
        public void Serialization_OfADegreesPose_WritesTheRadianNumbers()
        {
            var (root, _) = LoadModel("<pose degrees='true'>1 2 3 90 0 -90</pose>");
            var poseText = root.ToElement().FindElement("model")!.FindElement("pose")!.Value!.GetAsString();
            Assert.Equal("1 2 3 1.5707963267948966 0 -1.5707963267948966", poseText);
        }

        [Fact]
        public void Serialization_OfAQuaternionPose_WritesRpyNumbers()
        {
            double s = System.Math.Sqrt(0.5);
            var (root, _) = LoadModel($"<pose rotation_format='quat_xyzw'>1 2 3 0 0 {s:R} {s:R}</pose>");
            var poseText = root.ToElement().FindElement("model")!.FindElement("pose")!.Value!.GetAsString();
            var numbers = poseText.Split(' ').Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(6, numbers.Length);
            Assert.Equal(HalfPi, numbers[5], 12);
        }

        [Fact]
        public void Serialization_KeepsRelativeToAndDropsOnlyTheRotationAttributes()
        {
            var (root, _) = Load("<model name='m'><frame name='f'/><link name='l'><pose relative_to='f' degrees='true'>0 0 0 0 0 90</pose></link></model>");
            var pose = root.ToElement().FindElement("model")!.FindElement("link")!.FindElement("pose")!;
            Assert.Equal("f", pose.GetAttribute("relative_to")!.GetAsString());
            Assert.Equal(1, pose.AttributeCount);
        }

        [Fact]
        public void Serialization_OfAMixedDocument_IsIdempotent()
        {
            var (root, errors) = Load(
                "<world name='w'>" +
                $"<light name='sun' type='directional'>{DegPose}</light>" +
                $"<model name='a'>{QuatPose}<link name='l'>{DegPose}<sensor name='s' type='imu'>{QuatPose}</sensor></link>" +
                $"<joint name='j' type='fixed'><parent>l</parent><child>l2</child>{DegPose}</joint><link name='l2'/></model>" +
                "</world>");
            Assert.Empty(errors);
            string x1 = root.ToElement().ToString();
            var second = new Root();
            Assert.Empty(second.LoadSdfString(x1));
            Assert.Equal(x1, second.ToElement().ToString());
        }

        // ---- Older documents ---------------------------------------------------------------------------

        [Fact]
        public void OlderSdfVersions_StillLoadPlainPoses()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf version='1.6'><model name='m'><pose>1 2 3 0.1 0.2 0.3</pose><link name='l'/></model></sdf>");
            Assert.DoesNotContain(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.Equal("1 2 3 0.1 0.2 0.3", root.StandaloneModel!.RawPose.ToString());
        }
    }
}
