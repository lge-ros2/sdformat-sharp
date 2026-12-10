// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Round-trip: Load -> ToElement() -> ToString() -> Load must give the same DOM.
//
// Describe() writes one line per entity with the fields that ToElement() writes. The per-area detail
// lives in the partial hooks below, implemented in RoundTripTests.<Area>.cs; when ToElement() learns to
// write a field, describe that field in the area's hook so the round trip covers it.

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public partial class RoundTripTests
    {
        private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

        public static IEnumerable<object[]> SampleFiles() =>
            Directory.EnumerateFiles(DataDir, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".sdf") || f.EndsWith(".world"))
                .Select(f => Path.GetRelativePath(DataDir, f))
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new object[] { f });

        [Theory]
        [MemberData(nameof(SampleFiles))]
        public void LoadToElementLoad_KeepsTheDom(string file)
        {
            var original = new Root();
            var originalErrors = original.Load(Path.Combine(DataDir, file));

            var xml = original.ToElement().ToString();
            var reloaded = new Root();
            var errors = reloaded.LoadSdfString(xml);

            // Serializing must not add errors. Some samples include URIs that do not resolve here; those
            // includes stay unresolved and report the same error again when the output is loaded. Compared without
            // the location: the reload reads a string, so file path and line differ by design.
            static string Key(SdfError e) => $"{e.Code}: {e.Message}";
            var added = errors.Select(Key).Except(originalErrors.Select(Key)).ToList();
            Assert.True(added.Count == 0,
                $"re-loading the serialized {file} failed:\n{string.Join("\n", added)}\n--- serialized ---\n{xml}");
            Assert.Equal(Describe(original), Describe(reloaded));
        }

        // ---- Per-area hooks (RoundTripTests.<Area>.cs) ----------------------------------------------------
        // Each appends lines describing the fields of one entity; `indent` is the entity's own indent.

        static partial void DescribeWorld(StringBuilder sb, World world, string indent);
        static partial void DescribeActor(StringBuilder sb, Actor actor, string indent);
        static partial void DescribeModel(StringBuilder sb, Model model, string indent);
        static partial void DescribeLink(StringBuilder sb, Link link, string indent);
        static partial void DescribeVisual(StringBuilder sb, Visual visual, string indent);
        static partial void DescribeCollision(StringBuilder sb, Collision collision, string indent);
        static partial void DescribeGeometry(StringBuilder sb, Geometry geometry, string indent);
        static partial void DescribeSensor(StringBuilder sb, Sensor sensor, string indent);
        static partial void DescribeJoint(StringBuilder sb, Joint joint, string indent);
        static partial void DescribeLight(StringBuilder sb, Light light, string indent);

        // ---- Structure -----------------------------------------------------------------------------------

        private static string Describe(Root root)
        {
            var sb = new StringBuilder();
            foreach (var world in root.Worlds)
                Describe(sb, world);
            if (root.StandaloneModel != null)
                Describe(sb, root.StandaloneModel, "");
            if (root.StandaloneLight != null)
                Describe(sb, root.StandaloneLight, "");
            if (root.StandaloneActor != null)
                Describe(sb, root.StandaloneActor, "");
            return sb.ToString();
        }

        private static void Describe(StringBuilder sb, World world)
        {
            sb.AppendLine($"world {world.Name}");
            DescribeWorld(sb, world, "");
            foreach (var model in world.Models)
                Describe(sb, model, "  ");
            foreach (var actor in world.Actors)
                Describe(sb, actor, "  ");
            foreach (var light in world.Lights)
                Describe(sb, light, "  ");
            foreach (var frame in world.Frames)
                Describe(sb, frame, "  ");
            foreach (var joint in world.Joints)
                Describe(sb, joint, "  ");
            foreach (var inc in world.Includes)
                Describe(sb, inc, "  ");
        }

        private static void Describe(StringBuilder sb, Actor actor, string indent)
        {
            sb.AppendLine($"{indent}actor {actor.Name} {Pose(actor)}");
            DescribeActor(sb, actor, indent);
        }

        private static void Describe(StringBuilder sb, Model model, string indent)
        {
            sb.AppendLine($"{indent}model {model.Name} {Pose(model)}");
            DescribeModel(sb, model, indent);
            var inner = indent + "  ";
            foreach (var link in model.Links)
            {
                sb.AppendLine($"{inner}link {link.Name} {Pose(link)}");
                DescribeLink(sb, link, inner);
                var leaf = inner + "  ";
                foreach (var v in link.Visuals)
                {
                    sb.AppendLine($"{leaf}visual {v.Name} {Pose(v)} {v.Geom.Type}");
                    DescribeVisual(sb, v, leaf);
                    DescribeGeometry(sb, v.Geom, leaf);
                }
                foreach (var c in link.Collisions)
                {
                    sb.AppendLine($"{leaf}collision {c.Name} {Pose(c)} {c.Geom.Type}");
                    DescribeCollision(sb, c, leaf);
                    DescribeGeometry(sb, c.Geom, leaf);
                }
                foreach (var s in link.Sensors)
                {
                    sb.AppendLine($"{leaf}sensor {s.Name} {s.Type}");
                    DescribeSensor(sb, s, leaf);
                }
                foreach (var l in link.Lights)
                    Describe(sb, l, leaf);
            }
            foreach (var joint in model.Joints)
                Describe(sb, joint, inner);
            foreach (var frame in model.Frames)
                Describe(sb, frame, inner);
            foreach (var inc in model.Includes)
                Describe(sb, inc, inner);
            foreach (var nested in model.Models)
                Describe(sb, nested, inner);
        }

        private static void Describe(StringBuilder sb, Joint joint, string indent)
        {
            sb.AppendLine($"{indent}joint {joint.Name} {joint.Type} {joint.ParentName} -> {joint.ChildName} {Pose(joint)}");
            if (joint.Axis != null)
                sb.AppendLine($"{indent}  axis {joint.Axis.Xyz}");
            if (joint.Axis2 != null)
                sb.AppendLine($"{indent}  axis2 {joint.Axis2.Xyz}");
            DescribeJoint(sb, joint, indent);
        }

        private static void Describe(StringBuilder sb, Light light, string indent)
        {
            sb.AppendLine($"{indent}light {light.Name} {light.Type} {Pose(light)}");
            DescribeLight(sb, light, indent);
        }

        private static void Describe(StringBuilder sb, Frame frame, string indent) =>
            sb.AppendLine($"{indent}frame {frame.Name} attached_to={frame.AttachedTo} {Pose(frame)}");

        private static void Describe(StringBuilder sb, Include inc, string indent) =>
            sb.AppendLine($"{indent}include {inc.Uri} name={inc.Name} merge={inc.Merge}");

        // ---- Formatting helpers for the hooks ------------------------------------------------------------

        /// <summary>A double rounded to 1e-6, so float noise does not fail the comparison.</summary>
        internal static string Num(double v)
        {
            if (double.IsInfinity(v) || double.IsNaN(v))
                return v.ToString(CultureInfo.InvariantCulture);
            return (System.Math.Round(v, 6) + 0.0).ToString(CultureInfo.InvariantCulture);  // + 0.0: -0 -> 0
        }

        internal static string Num(Vector3d v) => $"{Num(v.X)} {Num(v.Y)} {Num(v.Z)}";

        internal static string Num(Color c) => $"{Num(c.R)} {Num(c.G)} {Num(c.B)} {Num(c.A)}";

        internal static string Pose(SdfNamedPosedElement e) =>
            string.IsNullOrEmpty(e.PoseRelativeTo) ? $"[{Num(e.RawPose)}]" : $"[{Num(e.RawPose)} @{e.PoseRelativeTo}]";

        /// <summary>
        /// Poses are stored as quaternions; rpy -> quaternion -> rpy near gimbal lock (pitch = ±pi/2)
        /// moves the last digits (~1e-11), so compare at 1e-6.
        /// </summary>
        internal static string Num(Pose3d pose) =>
            string.Join(" ", pose.ToString()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(v => Num(double.Parse(v, CultureInfo.InvariantCulture))));

        internal static string Num(Noise n) =>
            $"noise {n.Type} mean={Num(n.Mean)} stddev={Num(n.StdDev)} bias_mean={Num(n.BiasMean)} " +
            $"bias_stddev={Num(n.BiasStdDev)} precision={Num(n.Precision)} " +
            $"dyn_bias_stddev={Num(n.DynamicBiasStdDev)} dyn_bias_corr={Num(n.DynamicBiasCorrelationTime)}";
    }
}
