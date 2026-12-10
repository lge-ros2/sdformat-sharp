// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The serialized text must be stable: Load -> ToElement -> ToString gives the same bytes again when its own
// output is loaded and serialized. Poses used to drift (-0.819931 -> -0.8199310000000001, 0 -> -0).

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
    public class SerializationIdempotenceTests
    {
        private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

        public static IEnumerable<object[]> SampleFiles() =>
            Directory.EnumerateFiles(DataDir, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".sdf") || f.EndsWith(".world"))
                .Select(f => Path.GetRelativePath(DataDir, f))
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new object[] { f });

        private static readonly Regex PoseElement = new(@"<pose[^>]*>([^<]*)</pose>", RegexOptions.Compiled);

        private static string Serialize(Root root) => root.ToElement().ToString();

        private static string Reserialize(string xml)
        {
            var root = new Root();
            root.LoadSdfString(xml);
            return Serialize(root);
        }

        private static string FirstDifference(string a, string b)
        {
            var la = a.Split('\n');
            var lb = b.Split('\n');
            for (int i = 0; i < System.Math.Max(la.Length, lb.Length); i++)
            {
                string x = i < la.Length ? la[i] : "<end>";
                string y = i < lb.Length ? lb[i] : "<end>";
                if (x != y)
                    return $"line {i + 1}:\n  first : {x}\n  second: {y}";
            }
            return "<none>";
        }

        private static List<string> PoseTexts(string xml) =>
            PoseElement.Matches(xml).Select(m => m.Groups[1].Value).ToList();

        // ---- Every sample file -----------------------------------------------------------------------------

        [Fact]
        public void SampleFiles_AreFound()
        {
            Assert.NotEmpty(SampleFiles());
            Assert.Contains(SampleFiles(), f => ((string)f[0]).Replace('\\', '/').StartsWith("pose/"));
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void SecondCycle_GivesTheSameBytesAsTheFirst(string file)
        {
            var original = new Root();
            original.Load(Path.Combine(DataDir, file));

            string x1 = Serialize(original);
            string x2 = Reserialize(x1);

            Assert.True(x1 == x2, $"{file} is not stable on the second cycle, first difference at {FirstDifference(x1, x2)}");
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void ThirdCycle_GivesTheSameBytesAsTheSecond(string file)
        {
            var original = new Root();
            original.Load(Path.Combine(DataDir, file));

            string x1 = Serialize(original);
            string x2 = Reserialize(x1);
            string x3 = Reserialize(x2);

            Assert.True(x2 == x3, $"{file}: {FirstDifference(x2, x3)}");
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void SerializedPoses_NeverContainNegativeZero(string file)
        {
            var original = new Root();
            original.Load(Path.Combine(DataDir, file));
            string x1 = Serialize(original);

            foreach (var text in PoseTexts(x1))
            {
                var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                Assert.DoesNotContain(tokens, t => t.StartsWith("-0") && double.Parse(t, CultureInfo.InvariantCulture) == 0.0);
            }
        }

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void SerializedPoses_HaveSixFiniteNumbers_AndNoRotationAttributes(string file)
        {
            var original = new Root();
            original.Load(Path.Combine(DataDir, file));
            string x1 = Serialize(original);

            Assert.DoesNotContain("rotation_format=", x1);
            Assert.DoesNotContain("degrees=", x1);
            foreach (var text in PoseTexts(x1))
            {
                var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal(6, tokens.Length);
                Assert.All(tokens, t => Assert.True(double.IsFinite(double.Parse(t, CultureInfo.InvariantCulture)), t));
            }
        }

        // ---- The CLOiSim style samples: authored numbers survive -------------------------------------------

        private static string SerializeSample(string relativePath)
        {
            var root = new Root();
            root.Load(Path.Combine(DataDir, relativePath));
            return Serialize(root);
        }

        [Fact]
        public void CloisimStylePoses_KeepTheirAuthoredNumbers()
        {
            string x1 = SerializeSample("pose/cloisim_style.sdf");
            var poses = PoseTexts(x1);

            Assert.Contains("-0.819931 1.234567 0 0 0 1.5707", poses);
            Assert.Contains("0.1 0.2 0.3 3.14159 0 -1.5708", poses);
            Assert.Contains("0 0 0 1.5707 -1.5707 1.5707", poses);
            Assert.Contains("0.185 0 0.218 0 0 0", poses);
            Assert.Contains("-0.0225 0.0355 0.12 -3.14159 1E-06 3.14159", poses);
            Assert.Contains("0 0.287 0 -1.5708 0 0", poses);
            Assert.Contains("0 0 0.1 0.5236 0.7854 1.0472", poses);
            Assert.Contains("555.814 -123.456789 0 0 0 -3.14159", poses);
            Assert.Contains("0.01 0.02 0.03 0.04 0.05 0.06", poses);
            Assert.Contains("0.25 0 0.4 0.6 -0.4 2.1", poses);
        }

        [Fact]
        public void PitchAtTheGimbalLock_IsPrintedAsAuthored_NotAsAnEquivalentRpy()
        {
            var poses = PoseTexts(SerializeSample("pose/cloisim_style.sdf"));

            Assert.Contains("1 2 3 0 1.5707963267948966 0", poses);
            Assert.Contains("1 2 3 0.3 -1.5707963267948966 0.4", poses);
            Assert.Contains("-4.5 6.25 0.75 0.1 1.5708 -0.2", poses);
        }

        [Fact]
        public void AnglesOutsideTheRange_ArePrintedAsAuthored()
        {
            var poses = PoseTexts(SerializeSample("pose/cloisim_style.sdf"));
            Assert.Contains("0 0 0 7 -8.5 12.566370614359172", poses);
        }

        [Fact]
        public void NumberForms_AreWrittenAsPlainNumbers()
        {
            var x1 = SerializeSample("pose/number_forms.sdf");
            var poses = PoseTexts(x1);

            // negative zero, tabs, multiple spaces and line breaks all collapse to single spaces
            Assert.Contains("0.1 0.2 0.3 0.4 0.5 0.6", poses);
            Assert.Contains("1.5 2.5 3.5 0.1 0.2 0.3", poses);
            Assert.Contains("7 8 9 -0.1 -0.2 -0.3", poses);
            Assert.Contains("1 0.5 5 0.25 -0.75 2", poses);
            Assert.Contains("0.1234567890123 -9.87654321098765 1234567.891 0.1000000000000001 3.141592653589793 -3.141592653589793", poses);
            Assert.Contains("1 2 3 0 0 0", poses);
            Assert.Contains("0.5 -0.5 0 0 0 1.5707", poses);
            Assert.DoesNotContain(poses, p => p.Contains('\t') || p.Contains('\n') || p.Contains("  "));
        }

        [Fact]
        public void NumberForms_ScientificNotationKeepsItsValues()
        {
            var x1 = SerializeSample("pose/number_forms.sdf");
            var doc = new Root();
            Assert.Empty(doc.LoadSdfString(x1));
            var links = doc.StandaloneModel!.Links;

            var scientific = links.Single(l => l.Name == "scientific").RawPose;
            Assert.Equal(new Vector3d(1e-6, -2.5e-3, 100), scientific.Position);
            Assert.Equal(new Vector3d(1e-7, -0.3, 1.5), scientific.Euler);

            var extremes = links.Single(l => l.Name == "tiny_and_huge").RawPose;
            Assert.Equal(new Vector3d(1e-300, 1e300, 5e-324), extremes.Position);
            Assert.Equal(new Vector3d(1e-15, -1e-15, 2e-16), extremes.Euler);
        }

        [Fact]
        public void NegativeZeroPoses_AreWrittenAsTheDefaultOrZeros()
        {
            var x1 = SerializeSample("pose/number_forms.sdf");
            var doc = new Root();
            doc.LoadSdfString(x1);
            Assert.Equal(Pose3d.Zero, doc.StandaloneModel!.RawPose);
            Assert.Equal(Pose3d.Zero, doc.StandaloneModel.Links.Single(l => l.Name == "negative_zero").RawPose);
            Assert.DoesNotContain("-0 ", x1.Replace("\n", " ") + " ");
        }

        [Fact]
        public void RotationFormats_AreWrittenAsRadiansRpy()
        {
            var x1 = SerializeSample("pose/rotation_formats.sdf");
            Assert.DoesNotContain("degrees=", x1);
            Assert.DoesNotContain("rotation_format=", x1);

            var poses = PoseTexts(x1);
            Assert.Contains("0.5 0.25 0.125 0.1 0.2 0.3", poses);       // explicit euler_rpy / degrees=false
            Assert.Contains("0 0 0 0 0 1.5707963267948966", poses);      // degrees 90 about z
            Assert.Contains("0 0 0 0 0 0.7853981633974483", poses);      // degrees 45 (joint)
        }

        [Fact]
        public void RotationFormats_ReloadToTheSameRotations()
        {
            var original = new Root();
            Assert.Empty(original.Load(Path.Combine(DataDir, "pose/rotation_formats.sdf")));
            var reloaded = new Root();
            Assert.Empty(reloaded.LoadSdfString(Serialize(original)));

            var a = original.Worlds.Single().Models.ToDictionary(m => m.Name);
            var b = reloaded.Worlds.Single().Models.ToDictionary(m => m.Name);
            foreach (var (name, model) in a)
            {
                Assert.Equal(model.RawPose, b[name].RawPose);
                foreach (var link in model.Links)
                    Assert.Equal(link.RawPose, b[name].Links.Single(l => l.Name == link.Name).RawPose);
            }
        }

        // ---- Generated documents ----------------------------------------------------------------------------

        private static string ModelWithPoses(IEnumerable<string> poses)
        {
            var links = poses.Select((p, i) => $"<link name='l{i}'><pose>{p}</pose></link>");
            return $"<sdf version='1.12'><model name='m'>{string.Concat(links)}</model></sdf>";
        }

        [Fact]
        public void RandomPoses_AreStableOnTheSecondCycle_AndKeepTheirText()
        {
            var rng = new Random(424242);
            var texts = new List<string>();
            for (int i = 0; i < 400; i++)
            {
                var tokens = new string[6];
                for (int c = 0; c < 6; c++)
                {
                    int digits = rng.Next(1, 7);
                    double scale = c < 3 ? 100.0 : 3.2;
                    double v = System.Math.Round((rng.NextDouble() * 2 - 1) * scale, digits);
                    tokens[c] = System.Math.Abs(v) < 0.001 ? "0" : v.ToString("0.######", CultureInfo.InvariantCulture);
                }
                texts.Add(string.Join(" ", tokens));
            }

            var root = new Root();
            Assert.Empty(root.LoadSdfString(ModelWithPoses(texts)));
            string x1 = Serialize(root);
            Assert.Equal(x1, Reserialize(x1));

            // Poses equal to the zero pose are omitted; everything else keeps its numbers.
            var written = PoseTexts(x1);
            Assert.Equal(texts.Where(t => t != "0 0 0 0 0 0").ToList(), written);
        }

        [Fact]
        public void RandomGimbalLockPoses_AreStable()
        {
            var rng = new Random(77);
            var texts = new List<string>();
            double[] pitches = { 1.5707963267948966, -1.5707963267948966, 1.5707963267948968, 1.5707, -1.5707, 1.5708, -1.5708, 1.5707963, 1.570796327 };
            for (int i = 0; i < 100; i++)
            {
                double pitch = pitches[i % pitches.Length];
                texts.Add(FormattableString.Invariant($"1 2 3 {System.Math.Round((rng.NextDouble() * 2 - 1) * 3, 4)} {pitch:R} {System.Math.Round((rng.NextDouble() * 2 - 1) * 3, 4)}"));
            }

            var root = new Root();
            Assert.Empty(root.LoadSdfString(ModelWithPoses(texts)));
            string x1 = Serialize(root);
            Assert.Equal(x1, Reserialize(x1));
            Assert.Equal(texts, PoseTexts(x1));
        }

        [Fact]
        public void PosesBuiltFromQuaternions_AreStableAfterOneCycle()
        {
            var rng = new Random(2025);
            var model = new Model { Name = "m" };
            for (int i = 0; i < 200; i++)
            {
                var q = new Quaterniond(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5).Normalized();
                var link = new Link { Name = "l" + i };
                link.RawPose = new Pose3d(new Vector3d(rng.NextDouble(), rng.NextDouble(), rng.NextDouble()), q);
                model.Links.Add(link);
            }
            var root = new Root { StandaloneModel = model };

            string x1 = Serialize(root);
            string x2 = Reserialize(x1);
            Assert.True(x1 == x2, FirstDifference(x1, x2));
        }

        [Fact]
        public void PosesBuiltFromOperations_AreStableAfterOneCycle()
        {
            var a = Pose3d.Parse("1 2 3 0.1 0.2 0.3");
            var b = Pose3d.Parse("-0.5 0.25 0.125 1.5707 0 -1.5708");
            var model = new Model { Name = "m" };
            foreach (var (name, pose) in new[]
            {
                ("product", a * b), ("inverse", a.Inverse()), ("both", (a * b).Inverse() * a), ("self", b * b),
                ("gimbal", Pose3d.Zero * Pose3d.Parse("0 0 0 0.3 1.5707963267948966 0.4")),
            })
            {
                model.Links.Add(new Link { Name = name, RawPose = pose });
            }
            var root = new Root { StandaloneModel = model };

            string x1 = Serialize(root);
            string x2 = Reserialize(x1);
            Assert.True(x1 == x2, FirstDifference(x1, x2));
        }

        // ---- Idempotence is independent of the culture ----------------------------------------------------

        [Theory]
        [InlineData("de-DE")]
        [InlineData("tr-TR")]
        public void SerializedText_IsIdenticalInOtherCultures(string culture)
        {
            string expected = SerializeSample("pose/cloisim_style.sdf");
            string expectedSecond = Reserialize(expected);

            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                string actual = SerializeSample("pose/cloisim_style.sdf");
                Assert.Equal(expected, actual);
                Assert.Equal(expectedSecond, Reserialize(actual));
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }
    }
}
