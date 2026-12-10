// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Shared fixture of the Include*Tests: a temp directory that holds model trees (model.config + model.sdf)
// and helpers to load worlds that include them.

using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public abstract class IncludeTestBase : IDisposable
    {
        /// <summary>Root of the model tree of this test (one fresh temp directory per test).</summary>
        protected string Dir { get; }

        protected IncludeTestBase()
        {
            Dir = Path.Combine(Path.GetTempPath(), "sdfinc_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(Dir, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            GC.SuppressFinalize(this);
        }

        // ---- Files ---------------------------------------------------------------------------------------

        /// <summary>Write <paramref name="content"/> to <paramref name="relative"/> under <see cref="Dir"/>.</summary>
        protected string Write(string relative, string content)
        {
            var path = Path.Combine(Dir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }

        protected static string SdfDoc(string body, string version = "1.12") =>
            "<?xml version=\"1.0\"?>\n<sdf version=\"" + version + "\">\n" + body + "\n</sdf>";

        protected static string ModelConfig(string name, params (string version, string file)[] sdfs) =>
            "<?xml version=\"1.0\"?>\n<model>\n  <name>" + name + "</name>\n  <version>1.0</version>\n" +
            string.Concat(sdfs.Select(s => "  <sdf version=\"" + s.version + "\">" + s.file + "</sdf>\n")) +
            "</model>\n";

        /// <summary>
        /// Create <c>Dir/dirName/{model.config, model.sdf}</c>; <paramref name="modelBody"/> is what goes inside
        /// &lt;sdf&gt; (one or more &lt;model&gt; / &lt;actor&gt; / &lt;light&gt; elements).
        /// </summary>
        protected string AddModel(string dirName, string modelBody, string version = "1.12")
        {
            Write(Path.Combine(dirName, "model.sdf"), SdfDoc(modelBody, version));
            Write(Path.Combine(dirName, "model.config"), ModelConfig(dirName, (version, "model.sdf")));
            return Path.Combine(Dir, dirName);
        }

        /// <summary>A one-link model, optionally with a pose.</summary>
        protected static string Box(string name, string link = "base", string? pose = null, string extra = "") =>
            "<model name=\"" + name + "\">" + (pose == null ? "" : "<pose>" + pose + "</pose>") +
            "<link name=\"" + link + "\"/>" + extra + "</model>";

        // ---- Loading -------------------------------------------------------------------------------------

        /// <summary>A parser config in which <c>prefix</c> (default <c>model://</c>) resolves in <see cref="Dir"/>.</summary>
        protected ParserConfig Config(string prefix = "model://")
        {
            var config = new ParserConfig();
            config.AddUriPath(prefix, Dir);
            return config;
        }

        protected static string Inc(string uri, string children = "", string attributes = "") =>
            "<include" + attributes + "><uri>" + uri + "</uri>" + children + "</include>";

        protected static (World world, List<SdfError> errors) LoadWorld(string worldBody, ParserConfig config, string version = "1.12")
        {
            var root = new Root();
            var errors = root.LoadSdfString(SdfDoc("<world name=\"w\">" + worldBody + "</world>", version), config);
            Assert.Single(root.Worlds);
            return (root.Worlds[0], errors);
        }

        protected static (Model model, List<SdfError> errors) LoadModel(string modelBody, ParserConfig config, string name = "m")
        {
            var root = new Root();
            var errors = root.LoadSdfString(SdfDoc("<model name=\"" + name + "\">" + modelBody + "</model>"), config);
            Assert.NotNull(root.StandaloneModel);
            return (root.StandaloneModel!, errors);
        }

        // ---- Assertions ----------------------------------------------------------------------------------

        protected static void AssertNoErrors(IEnumerable<SdfError> errors)
        {
            var list = errors.ToList();
            Assert.True(list.Count == 0, "unexpected errors:\n" + string.Join("\n", list));
        }

        protected static SdfError AssertError(IEnumerable<SdfError> errors, ErrorCode code, string? messagePart = null)
        {
            var list = errors.ToList();
            var match = list.FirstOrDefault(e => e.Code == code &&
                (messagePart == null || e.Message.Contains(messagePart, StringComparison.Ordinal)));
            Assert.True(match != null,
                $"expected an error {code}" + (messagePart == null ? "" : $" containing '{messagePart}'") +
                ", got:\n" + string.Join("\n", list));
            return match!;
        }

        protected static void AssertPose(double x, double y, double z, double roll, double pitch, double yaw, Pose3d actual)
        {
            const double tolerance = 1e-6;
            Assert.InRange(actual.Position.X, x - tolerance, x + tolerance);
            Assert.InRange(actual.Position.Y, y - tolerance, y + tolerance);
            Assert.InRange(actual.Position.Z, z - tolerance, z + tolerance);
            var expected = new Pose3d(x, y, z, roll, pitch, yaw);
            // Compare the rotations through the quaternions, as one rotation has several euler spellings.
            var q = actual.Rotation;
            var e = expected.Rotation;
            double dot = System.Math.Abs(q.W * e.W + q.X * e.X + q.Y * e.Y + q.Z * e.Z);
            Assert.InRange(dot, 1 - tolerance, 1 + tolerance);
        }
    }
}
