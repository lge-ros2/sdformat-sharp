// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// PrintConfig applied to the string output (Element::ToString, Param::GetAsString, SDF::ToString), against
// libsdformat's test/integration/print_config.cc and the ToString tests of pose_1_9_sdf.cc.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class PrintConfigOutputTests
    {
        private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

        private static Element Parse(string xml)
        {
            var (root, errors) = new SdfParser().Parse(xml);
            Assert.Empty(errors);
            Assert.NotNull(root);
            return root!;
        }

        private static Element ParseElement(string body, params string[] path)
        {
            var element = Parse($"<sdf version='1.12'>{body}</sdf>");
            foreach (var name in path)
            {
                element = element.FindElement(name)!;
                Assert.NotNull(element);
            }
            return element;
        }

        private static PrintConfig Precision(int precision) => new PrintConfig { OutPrecision = precision };

        private static PrintConfig Degrees() => new PrintConfig { RotationInDegrees = true };

        // A hand built <pose> as the 1.9 tests of libsdformat make it.
        private static Element PoseElement(string text, string? degrees = null, string? rotationFormat = null,
            string? relativeTo = null)
        {
            var pose = new Element { Name = "pose" };
            pose.AddValue("pose", "0 0 0 0 0 0", true);
            pose.AddAttribute("relative_to", "string", "", false);
            pose.AddAttribute("degrees", "bool", "false", false);
            pose.AddAttribute("rotation_format", "string", "euler_rpy", false);
            if (relativeTo != null) pose.GetAttribute("relative_to")!.SetFromString(relativeTo);
            if (degrees != null) pose.GetAttribute("degrees")!.SetFromString(degrees);
            if (rotationFormat != null) pose.GetAttribute("rotation_format")!.SetFromString(rotationFormat);
            pose.GetValue()!.SetFromString(text);
            return pose;
        }

        private static string[] Tokens(string text) =>
            text.Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries);

        // ---- Default config -----------------------------------------------------------------------------

        public static IEnumerable<object[]> SampleFiles() =>
            Directory.EnumerateFiles(DataDir, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".sdf") || f.EndsWith(".world"))
                .Select(f => Path.GetRelativePath(DataDir, f))
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new object[] { f });

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void DefaultConfig_WritesTheSameTextAsToString(string file)
        {
            var root = new Root();
            root.Load(Path.Combine(DataDir, file));
            var element = root.ToElement();

            Assert.Equal(element.ToString(""), element.ToString("", new PrintConfig()));
            Assert.Equal(element.ToString("  "), element.ToString("  ", new PrintConfig { PreserveIncludes = true }));

            var doc = new SdfDocument { RootElement = element };
            Assert.Equal(doc.ToXmlString(), doc.ToXmlString(new PrintConfig()));
        }

        [Fact]
        public void DefaultConfig_KeepsTheValuesAsStored()
        {
            var element = ParseElement(
                "<model name='m'><pose degrees='true'>1 2 3  10 20 30</pose><link name='l'/></model>", "model");
            var radius = ParseElement("<a><radius>1.23456789123456789</radius></a>", "a", "radius");

            Assert.Equal("1.23456789123456789", radius.GetValue()!.GetAsString(new PrintConfig()));
            Assert.Equal(element.ToString(""), element.ToString("", new PrintConfig()));
            // Maximum precision is the default, however it is spelled.
            Assert.Equal("1.23456789123456789", radius.GetValue()!.GetAsString(Precision(int.MaxValue)));
            Assert.Equal("1.23456789123456789", radius.GetValue()!.GetAsString(Precision(-1)));
        }

        [Fact]
        public void NullConfig_Throws()
        {
            var element = new Element { Name = "a" };
            Assert.Throws<ArgumentNullException>(() => element.ToString("", (PrintConfig)null!));
            Assert.Throws<ArgumentNullException>(() => element.ToString("", null!, new List<SdfError>()));
            Assert.Throws<ArgumentNullException>(() => new SdfDocument().ToXmlString((PrintConfig)null!));
        }

        // ---- OutPrecision (print_config.cc OutPrecision) ------------------------------------------------

        [Fact]
        public void OutPrecision_RewritesTheNumbersOfAValue()
        {
            const string xml = @"
<model name='M1'>
  <link name='L1'>
    <visual name='v1'>
      <geometry><sphere><radius>1.23456789123456789</radius></sphere></geometry>
      <material>
        <diffuse>0.15 0.6 0.87525741223854215 1</diffuse>
        <render_order>0.16</render_order>
      </material>
    </visual>
    <sensor name='camera' type='camera'>
      <camera><distortion><center>0.1512345678912345678 1.4</center></distortion></camera>
    </sensor>
  </link>
  <joint name='j1' type='revolute'><axis><xyz>1.5707963267948966 0.34 0.56</xyz></axis></joint>
</model>";
            var model = ParseElement(xml, "model");
            var link = model.FindElement("link")!;
            var visual = link.FindElement("visual")!;
            var cases = new (Element Element, string Six, string Two)[]
            {
                (visual.FindElement("geometry")!.FindElement("sphere")!.FindElement("radius")!, "1.23457", "1.2"),
                (visual.FindElement("material")!.FindElement("diffuse")!, "0.15 0.6 0.875257 1", "0.15 0.6 0.88 1"),
                (visual.FindElement("material")!.FindElement("render_order")!, "0.16", "0.16"),
                (link.FindElement("sensor")!.FindElement("camera")!.FindElement("distortion")!.FindElement("center")!,
                    "0.151235 1.4", "0.15 1.4"),
                (model.FindElement("joint")!.FindElement("axis")!.FindElement("xyz")!, "1.5708 0.34 0.56", "1.6 0.34 0.56"),
            };

            foreach (var (element, six, two) in cases)
            {
                var param = element.GetValue()!;
                Assert.Equal(six, param.GetAsString(Precision(6)));
                Assert.Equal(two, param.GetAsString(Precision(2)));
                Assert.Equal(param.GetAsString(), param.GetAsString(Precision(int.MaxValue)));
            }

            // The same through ToString.
            Assert.Contains("<radius>1.23457</radius>", model.ToString("", Precision(6)));
            Assert.Contains("<xyz>1.6 0.34 0.56</xyz>", model.ToString("", Precision(2)));
        }

        [Fact]
        public void OutPrecision_LeavesTextAndIntegersAlone()
        {
            var model = ParseElement(
                "<model name='1.23456789'><link name='l'><inertial><mass>100</mass></inertial>" +
                "<visual name='v'><geometry><mesh><uri>1.23456789</uri></mesh></geometry></visual></link></model>",
                "model");

            // Integer tokens are left alone, the name attribute and the text elements are not numbers.
            string text = model.ToString("", Precision(2));
            Assert.Contains("name='1.23456789'", text);
            Assert.Contains("<mass>100</mass>", text);
            Assert.Contains("<uri>1.23456789</uri>", text);
        }

        [Fact]
        public void OutPrecision_DoesNotTouchPluginContent()
        {
            var plugin = ParseElement(
                "<plugin name='p' filename='f'><gain>0.123456789</gain><pose>0.123456789 0 0 0 0 0.123456789</pose></plugin>",
                "plugin");

            Assert.Equal(plugin.ToString(""), plugin.ToString("", Precision(3)));
            Assert.Equal(plugin.ToString(""), plugin.ToString("", Degrees()));
            Assert.Equal("0.123456789", plugin.FindElement("gain")!.GetValue()!.GetAsString(Precision(3)));
        }

        [Fact]
        public void OutPrecision_TypedParams()
        {
            var element = new Element { Name = "v" };
            element.AddValue("float", "0", false);
            element.GetValue()!.SetFromString("0.16");
            // A float is rounded to a float before it is written.
            Assert.Equal("0.159999996", element.GetValue()!.GetAsString(Precision(9)));
            Assert.Equal("0.16", element.GetValue()!.GetAsString(Precision(6)));

            var vector = new Param("", "vector3", "0 0 0", false);
            vector.SetFromString("100 0.123456 7");
            Assert.Equal("1e+02 0.12 7", vector.GetAsString(Precision(2)));

            // Not numbers: unchanged.
            var integer = new Param("", "int", "0", false);
            integer.SetFromString("12345");
            Assert.Equal("12345", integer.GetAsString(Precision(2)));
            var text = new Param("", "string", "", false);
            text.SetFromString("0.123456");
            Assert.Equal("0.123456", text.GetAsString(Precision(2)));
        }

        [Fact]
        public void OutPrecision_DefaultAndMinMaxValues()
        {
            var param = new Param("k", "double", "0.123456789", false, "0.0123456789", "9.87654321");
            param.SetFromString("1.23456789");
            Assert.Equal("1.23", param.GetAsString(Precision(3)));
            Assert.Equal("0.123", param.GetDefaultAsString(Precision(3)));
            Assert.Equal("0.0123", param.GetMinValueAsString(Precision(3)));
            Assert.Equal("9.88", param.GetMaxValueAsString(Precision(3)));
            Assert.Null(new Param("k", "double", "1", false).GetMinValueAsString(Precision(3)));
        }

        // The C %g output of std::setprecision: ties to even on the exact value, exponent below -4 or from the precision on.
        [Theory]
        [InlineData(100.0, 2, "1e+02")]
        [InlineData(0.0001234, 3, "0.000123")]
        [InlineData(0.00001234, 3, "1.23e-05")]
        [InlineData(123456.0, 6, "123456")]
        [InlineData(1234567.0, 6, "1.23457e+06")]
        [InlineData(0.125, 2, "0.12")]
        [InlineData(0.375, 2, "0.38")]
        [InlineData(2.5, 1, "2")]
        [InlineData(3.5, 1, "4")]
        [InlineData(2.675, 3, "2.67")]
        [InlineData(0.15, 1, "0.1")]
        [InlineData(9.99999, 3, "10")]
        [InlineData(0.99999, 2, "1")]
        [InlineData(1e-5, 6, "1e-05")]
        [InlineData(1e22, 17, "1e+22")]
        [InlineData(0.34, 17, "0.34000000000000002")]
        [InlineData(1.0 / 3.0, 17, "0.33333333333333331")]
        [InlineData(-1.5707963267948966, 6, "-1.5708")]
        [InlineData(-0.5, 3, "-0.5")]
        [InlineData(5e-324, 3, "4.94e-324")]
        [InlineData(1.7976931348623157e308, 17, "1.7976931348623157e+308")]
        [InlineData(12345.678, 0, "1e+04")]
        public void OutPrecision_FormatsLikeSetprecision(double value, int precision, string expected)
        {
            var param = new Param("", "double", "0", false);
            param.SetFromString(value.ToString("R", CultureInfo.InvariantCulture));
            Assert.Equal(expected, param.GetAsString(Precision(precision)));
        }

        [Fact]
        public void OutPrecision_AgreesWithTheExactFormattingOfTheRuntime()
        {
            // .NET Core formats the exact value, ties to even, like the C library.
            var random = new Random(20240607);
            for (int i = 0; i < 3000; i++)
            {
                double value = (i % 3) switch
                {
                    0 => random.NextDouble(),
                    1 => (random.NextDouble() - 0.5) * 1000.0,
                    _ => System.Math.Round(random.NextDouble() * 1000.0, random.Next(1, 6)),
                };
                int precision = random.Next(1, 18);

                var param = new Param("", "double", "0", false);
                param.SetFromString(value.ToString("R", CultureInfo.InvariantCulture));
                string expected = value.ToString("G" + precision, CultureInfo.InvariantCulture).Replace('E', 'e');
                if (value == 0) expected = "0";
                Assert.True(expected == param.GetAsString(Precision(precision)),
                    $"{value:R} at {precision} digits: expected {expected}, got {param.GetAsString(Precision(precision))}");
            }
        }

        // ---- Poses (pose_1_9_sdf.cc ToString tests) -----------------------------------------------------

        [Fact]
        public void Pose_OutPrecision_WithoutAttributes()
        {
            var pose = PoseElement("1 2 3  0.4 0.5 0.6");
            Assert.Contains("0.4 0.5 0.6", pose.ToString("", Precision(6)));
            Assert.Equal("<pose>1 2 3 0.4 0.5 0.6</pose>\n", pose.ToString("", Precision(6)));
        }

        [Fact]
        public void Pose_OutPrecision_DegreesFalse_KeepsTheAttribute()
        {
            var text = PoseElement("1 2 3  0.4 0.5 0.6", degrees: "false").ToString("", Precision(6));
            Assert.Contains("degrees='false'", text);
            Assert.Contains("0.4 0.5 0.6", text);
        }

        [Fact]
        public void Pose_OutPrecision_DegreesTrue_WritesDegrees()
        {
            var text = PoseElement("1 2 3  0.4 0.5 0.6", degrees: "true").ToString("", Precision(6));
            Assert.Contains("degrees='true'", text);
            // Three spaces separate the position when the rotation form is explicit.
            Assert.Contains(">1 2 3   0.4 0.5 0.6<", text);
        }

        [Fact]
        public void Pose_OutPrecision_EulerRpy()
        {
            var text = PoseElement("1 2 3  0.4 0.5 0.6", rotationFormat: "euler_rpy").ToString("", Precision(6));
            Assert.Contains("rotation_format='euler_rpy'", text);
            Assert.Contains("0.4 0.5 0.6", text);

            text = PoseElement("1 2 3  0.4 0.5 0.6", degrees: "true", rotationFormat: "euler_rpy").ToString("", Precision(6));
            Assert.Contains("degrees='true'", text);
            Assert.Contains("rotation_format='euler_rpy'", text);
            Assert.Contains("0.4 0.5 0.6", text);
        }

        [Fact]
        public void Pose_OutPrecision_Quaternion()
        {
            var text = PoseElement("1 2 3   0.7071068 0 0 0.7071068", rotationFormat: "quat_xyzw").ToString("", Precision(6));
            Assert.Contains("rotation_format='quat_xyzw'", text);
            Assert.Contains("0.707107 0 0 0.707107", text);

            text = PoseElement("1 2 3   0.7071068 0 0 0.7071068", degrees: "false", rotationFormat: "quat_xyzw")
                .ToString("", Precision(6));
            Assert.Contains("degrees='false'", text);
            Assert.Contains("0.707107 0 0 0.707107", text);

            text = PoseElement("1 1.0 -1.5707963267948966  0.707106781 0 0 0.707106781", rotationFormat: "quat_xyzw")
                .ToString("", Precision(2));
            Assert.Contains(">1 1 -1.6   0.71 0 0 0.71<", text);
        }

        [Fact]
        public void Pose_InvalidPose_IsWrittenAsStoredAndReported()
        {
            // degrees with a quaternion is not a pose.
            var pose = PoseElement("1 2 3   0.7071068 0 0 0.7071068", degrees: "true", rotationFormat: "quat_xyzw");
            var errors = new List<SdfError>();
            string text = pose.ToString("", Degrees(), errors);

            Assert.Equal(pose.ToString(""), text);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);

            // Too few numbers.
            errors.Clear();
            pose = PoseElement("1 2 3");
            Assert.Equal(pose.ToString(""), pose.ToString("", Precision(3), errors));
            Assert.Single(errors);
        }

        // ---- Rotation in degrees ------------------------------------------------------------------------

        [Fact]
        public void RotationInDegrees_WritesDegreesAndTheAttributes()
        {
            var pose = PoseElement("1 2 3  1.5707963267948966 0 0.7853981633974483", relativeTo: "base");
            Assert.Equal(
                "<pose degrees='true' rotation_format='euler_rpy' relative_to='base'>1 2 3   90 0 45</pose>\n",
                pose.ToString("", Degrees()));
        }

        [Fact]
        public void RotationInDegrees_ReplacesTheAttributesOfTheElement()
        {
            // A quaternion pose becomes euler degrees; the config overrides degrees/rotation_format.
            var pose = PoseElement("1 2 3   0.7071067811865476 0 0 0.7071067811865476", rotationFormat: "quat_xyzw");
            var text = pose.ToString("", Degrees());
            Assert.Equal(1, Regex.Matches(text, "rotation_format=").Count);
            Assert.Contains("rotation_format='euler_rpy'", text);
            Assert.Matches(@">1 2 3   9(0|0\.0000000000000\d+|9\.9999999999999\d+) 0 0<", text);

            pose = PoseElement("0 0 0  10 20 30", degrees: "true", rotationFormat: "euler_rpy");
            // 30 degrees went through radians once: the conversion back is only exact to the last digits.
            Assert.Equal("<pose degrees='true' rotation_format='euler_rpy'>0 0 0   10 20 30</pose>\n",
                pose.ToString("", new PrintConfig { RotationInDegrees = true, OutPrecision = 12 }));
        }

        [Fact]
        public void RotationInDegrees_AppliesToEveryPoseOfATree()
        {
            var model = ParseElement(
                "<model name='m'><pose>0 0 1  0 0 1.5707963267948966</pose>" +
                "<link name='l'><pose relative_to='__model__'>1 0 0  3.141592653589793 0 0</pose></link></model>",
                "model");

            string text = model.ToString("", Degrees());
            Assert.Contains("<pose degrees='true' rotation_format='euler_rpy'>0 0 1   0 0 90</pose>", text);
            Assert.Contains(
                "<pose degrees='true' rotation_format='euler_rpy' relative_to='__model__'>1 0 0   180 0 0</pose>", text);
            // The values the config did not ask for stay as they are.
            Assert.Contains("<model name='m'>", text);
        }

        [Fact]
        public void RotationInDegrees_WithPrecision()
        {
            var pose = PoseElement("1.123456789 2 3  0.1 0.2 0.3");
            var config = new PrintConfig { RotationInDegrees = true, OutPrecision = 4 };
            Assert.Equal("<pose degrees='true' rotation_format='euler_rpy'>1.123 2 3   5.73 11.46 17.19</pose>\n",
                pose.ToString("", config));
        }

        [Fact]
        public void RotationInDegrees_PoseWithoutValue_IsUnchanged()
        {
            var pose = ParseElement("<model name='m'><pose/></model>", "model", "pose");
            Assert.Equal("<pose/>\n", pose.ToString("", Degrees()));
        }

        // ---- Rotation snap ------------------------------------------------------------------------------

        [Fact]
        public void RotationSnap_SnapsAngleWithinTheTolerance()
        {
            var config = new PrintConfig();
            Assert.True(config.SetRotationSnapToDegrees(45, 0.5));

            // 89.9 and 90.2 degrees snap to 90, 91 does not; -44.8 snaps to -45.
            var pose = PoseElement(
                $"1 2 3  {89.9 * System.Math.PI / 180} {91 * System.Math.PI / 180} {-44.8 * System.Math.PI / 180}");
            var text = pose.ToString("", config);
            Assert.StartsWith("<pose degrees='true' rotation_format='euler_rpy'>1 2 3   90 ", text);
            var rotation = Tokens(Regex.Match(text, ">([^<]*)<").Groups[1].Value);
            Assert.Equal("90", rotation[3]);
            Assert.StartsWith("91", rotation[4]);
            Assert.Equal("-45", rotation[5]);
        }

        [Theory]
        [InlineData(90.4, 90.0)]
        [InlineData(89.6, 90.0)]
        [InlineData(0.4, 0.0)]
        [InlineData(-0.4, 0.0)]
        [InlineData(180.3, 180.0)]
        [InlineData(-179.7, -180.0)]
        public void RotationSnap_ToMultiplesOfTheInterval(double degrees, double snapped)
        {
            var config = new PrintConfig();
            Assert.True(config.SetRotationSnapToDegrees(90, 0.5));
            var pose = PoseElement(
                $"0 0 0  0 0 {(degrees * System.Math.PI / 180).ToString("R", CultureInfo.InvariantCulture)}");
            var rotation = Tokens(Regex.Match(pose.ToString("", config), ">([^<]*)<").Groups[1].Value);
            Assert.Equal(snapped, double.Parse(rotation[5], CultureInfo.InvariantCulture));
        }

        [Fact]
        public void RotationSnap_ToleranceIsExclusive()
        {
            var config = new PrintConfig();
            Assert.True(config.SetRotationSnapToDegrees(10, 1));
            var pose = PoseElement("0 0 0  0 0 0.0174533");   // 1.0000003... degrees, outside of the tolerance of 0
            var rotation = Tokens(Regex.Match(pose.ToString("", config), ">([^<]*)<").Groups[1].Value);
            Assert.StartsWith("1.0000", rotation[5]);
        }

        // ---- Round trip ---------------------------------------------------------------------------------

        private static readonly Regex PoseText = new(@"<pose[^>]*>([^<]*)</pose>", RegexOptions.Compiled);

        private static List<double[]> Poses(string xml) =>
            PoseText.Matches(xml).Cast<Match>()
                .Select(m => Tokens(m.Groups[1].Value).Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray())
                .ToList();

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void RotationInDegrees_ReloadsToTheSameRotation(string file)
        {
            var root = new Root();
            root.Load(Path.Combine(DataDir, file));
            var element = root.ToElement();
            string radians = element.ToString("");

            string degrees = element.ToString("", Degrees());
            var reloaded = new Root();
            var errors = reloaded.LoadSdfString(degrees);
            Assert.DoesNotContain(errors, e => e.Code != ErrorCode.Warning && !e.Message.Contains("include", StringComparison.OrdinalIgnoreCase));

            var expected = Poses(radians);
            var actual = Poses(reloaded.ToElement().ToString(""));
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].Length, actual[i].Length);
                for (int j = 0; j < expected[i].Length; j++)
                    Assert.True(System.Math.Abs(expected[i][j] - actual[i][j]) < 1e-9,
                        $"pose {i} value {j}: {expected[i][j]} vs {actual[i][j]}");
            }
        }

        [Fact]
        public void RotationInDegrees_RoundTripOfTheRotation()
        {
            const string xml = @"<sdf version='1.12'><model name='m'>
  <pose>1 2 3  0.1 -0.2 3.0</pose>
  <link name='l'><pose relative_to='__model__'>0.5 0 0  1.5707963267948966 0 -1.5707963267948966</pose></link>
</model></sdf>";
            var original = new Root();
            Assert.Empty(original.LoadSdfString(xml));

            var doc = new SdfDocument { RootElement = original.ToElement() };
            string degrees = doc.ToXmlString(Degrees());
            Assert.Contains("degrees='true'", degrees);

            var reloaded = new Root();
            Assert.Empty(reloaded.LoadSdfString(degrees));

            var a = original.StandaloneModel!;
            var b = reloaded.StandaloneModel!;
            AssertSameRotation(a.RawPose, b.RawPose);
            AssertSameRotation(a.LinkByIndex(0)!.RawPose, b.LinkByIndex(0)!.RawPose);
            Assert.Equal("__model__", b.LinkByIndex(0)!.PoseRelativeTo);

            // Written again as radians it is the original text up to rounding.
            Assert.Contains("0.1 -0.2 3", reloaded.ToElement().ToString("").Replace("0.10000000000000002", "0.1"));
        }

        private static double QuatDot(Quaterniond a, Quaterniond b) =>
            System.Math.Abs(a.W * b.W + a.X * b.X + a.Y * b.Y + a.Z * b.Z);

        private static void AssertSameRotation(Pose3d a, Pose3d b)
        {
            Assert.True((a.Position - b.Position).Length() < 1e-12);
            Assert.True(QuatDot(a.Rotation.Normalized(), b.Rotation.Normalized()) > 1 - 1e-12);
        }

        [Fact]
        public void RotationSnap_ReloadsToTheSnappedRotation()
        {
            var config = new PrintConfig();
            Assert.True(config.SetRotationSnapToDegrees(90, 1));

            var model = ParseElement(
                $"<model name='m'><pose>0 0 0  0 0 {(89.8 * System.Math.PI / 180).ToString("R", CultureInfo.InvariantCulture)}</pose><link name='l'/></model>",
                "model");
            var doc = new SdfDocument { RootElement = Parse("<sdf version='1.12'/>") };
            doc.RootElement!.InsertElement(model.Clone());

            var reloaded = new Root();
            Assert.Empty(reloaded.LoadSdfString(doc.ToXmlString(config)));
            AssertSameRotation(new Pose3d(0, 0, 0, 0, 0, System.Math.PI / 2), reloaded.StandaloneModel!.RawPose);
        }

        // ---- SdfDocument --------------------------------------------------------------------------------

        [Fact]
        public void SdfDocument_ToXmlString_AppliesTheConfig()
        {
            var doc = new SdfDocument
            {
                RootElement = ParseElement("<model name='m'><pose>0 0 0  0 0 1.5707963267948966</pose><link name='l'/></model>", "model"),
            };

            // A root that is not <sdf> is wrapped, as for the default output.
            string text = doc.ToXmlString(Degrees());
            Assert.StartsWith("<?xml version='1.0' ?>" + Environment.NewLine + "<sdf version='", text);
            Assert.Contains("<pose degrees='true' rotation_format='euler_rpy'>0 0 0   0 0 90</pose>", text);
            Assert.EndsWith("</sdf>", text);

            var errors = new List<SdfError>();
            Assert.Equal(text, doc.ToXmlString(Degrees(), errors));
            Assert.Empty(errors);
        }

        // ---- PreserveIncludes (print_config.cc PreserveIncludes) ----------------------------------------

        [Fact]
        public void PreserveIncludes_WritesTheIncludeInPlaceOfTheExpansion()
        {
            var include = ParseElement(
                "<include><uri>box</uri><name>test_box</name><pose>1 2 3 0 0 0</pose></include>", "include");
            var model = ParseElement("<model name='test_box'><link name='link'/></model>", "model");
            model.IncludeElement = include;

            var config = Precision(6);
            // By default the included model is expanded.
            Assert.Equal(model.ToString(""), model.ToString("", config));
            Assert.Contains("<link name='link'/>", model.ToString("", config));

            config.PreserveIncludes = true;
            Assert.Equal(include.ToString(""), model.ToString("", config));
            Assert.Equal(include.ToString("  "), model.ToString("  ", config));

            var parent = ParseElement("<model name='test2'/>", "model");
            parent.InsertElement(model);
            string nested = parent.ToString("", config);
            Assert.Contains("  <include>", nested);
            Assert.DoesNotContain("<link", nested);
        }

        [Fact]
        public void PreserveIncludes_AppliesTheConfigToTheInclude()
        {
            var include = ParseElement("<include><uri>box</uri><pose>0 0 0  0 0 1.5707963267948966</pose></include>", "include");
            var model = ParseElement("<model name='m'/>", "model");
            model.IncludeElement = include;

            var config = new PrintConfig { PreserveIncludes = true, RotationInDegrees = true };
            Assert.Contains("<pose degrees='true' rotation_format='euler_rpy'>0 0 0   0 0 90</pose>", model.ToString("", config));
        }

        // ---- Param owner --------------------------------------------------------------------------------

        [Fact]
        public void ParamKnowsItsElement()
        {
            var element = new Element { Name = "pose" };
            element.AddValue("pose", "0 0 0 0 0 0", false);
            element.AddAttribute("relative_to", "string", "", false);
            Assert.Same(element, element.GetValue()!.ParentElement);
            Assert.Same(element, element.GetAttribute("relative_to")!.ParentElement);

            var clone = element.Clone();
            Assert.Same(clone, clone.GetValue()!.ParentElement);
            Assert.Same(clone, clone.GetAttribute("relative_to")!.ParentElement);
        }
    }
}
