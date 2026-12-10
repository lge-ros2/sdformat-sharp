// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Chained conversion 1.4..1.11 -> 1.12, intermediate targets, unsupported versions, argument
// handling and robustness of Converter (empty elements, same-name attributes and elements,
// siblings, deep nesting, whitespace, idempotence).

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class ConverterChainTests
    {
        private static readonly string[] Versions =
            { "1.4", "1.5", "1.6", "1.7", "1.8", "1.9", "1.10", "1.11", "1.12" };

        private static string SetVersion(string xml, string version) =>
            xml.Replace("version='1.4'", $"version='{version}'");

        // ================================================================== one document, every route

        // A 1.4 document that touches rules of every step.
        private const string Everything14 = @"<sdf version='1.4'>
  <world name='w'>
    <physics type='ode'><gravity>0 0 -3</gravity><magnetic_field>1 2 3</magnetic_field><max_step_size>0.002</max_step_size></physics>
    <actor name='a' static='true'><link name='al'/></actor>
    <model name='m'>
      <pose frame='world'>1 0 0 0 0 0</pose>
      <link name='base'>
        <inertial><pose frame=''>0 0 0.1 0 0 0</pose><mass>1</mass></inertial>
        <visual name='v'><pose frame='base'>0 0 0 0 0 0</pose></visual>
      </link>
      <link name='arm'>
        <sensor name='imu' type='imu'>
          <imu><noise><type>gaussian</type><rate><mean>0.1</mean><stddev>0.2</stddev></rate><accel><bias_mean>0.3</bias_mean></accel></noise></imu>
        </sensor>
      </link>
      <joint name='j' type='universal'>
        <pose frame='base'>0 0 1 0 0 0</pose>
        <parent>base</parent><child>arm</child>
        <axis><xyz>0 0 1</xyz></axis>
        <axis2><xyz>1 0 0</xyz></axis2>
      </joint>
    </model>
  </world>
</sdf>";

        private const string Everything112 = @"<sdf version='1.12'>
  <world name='w'>
    <physics type='ode'><max_step_size>0.002</max_step_size></physics>
    <actor name='a'><link name='al'/><static>true</static></actor>
    <model name='m'>
      <pose relative_to='world'>1 0 0 0 0 0</pose>
      <link name='base'>
        <inertial><pose>0 0 0.1 0 0 0</pose><mass>1</mass></inertial>
        <visual name='v'><pose relative_to='base'>0 0 0 0 0 0</pose></visual>
      </link>
      <link name='arm'>
        <sensor name='imu' type='imu'>
          <imu>
            <angular_velocity>
              <x><noise type='gaussian'><mean>0.1</mean><stddev>0.2</stddev></noise></x>
              <y><noise type='gaussian'><mean>0.1</mean><stddev>0.2</stddev></noise></y>
              <z><noise type='gaussian'><mean>0.1</mean><stddev>0.2</stddev></noise></z>
            </angular_velocity>
            <linear_acceleration>
              <x><noise type='gaussian'><bias_mean>0.3</bias_mean></noise></x>
              <y><noise type='gaussian'><bias_mean>0.3</bias_mean></noise></y>
              <z><noise type='gaussian'><bias_mean>0.3</bias_mean></noise></z>
            </linear_acceleration>
          </imu>
        </sensor>
      </link>
      <joint name='j' type='universal'>
        <pose relative_to='base'>0 0 1 0 0 0</pose>
        <parent>base</parent><child>arm</child>
        <axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>
        <axis2><xyz expressed_in='__model__'>1 0 0</xyz></axis2>
      </joint>
    </model>
    <gravity>0 0 -3</gravity>
    <magnetic_field>1 2 3</magnetic_field>
  </world>
</sdf>";

        [Fact]
        public void Chain_From14_ToLatest_AllStepsAreApplied()
        {
            var doc = Raw(Everything14);
            var errors = Converter.ConvertToLatest(doc);
            Assert.Empty(errors);
            AssertTree(Everything112, doc);
        }

        [Theory]
        [InlineData("1.4")]
        [InlineData("1.5")]
        [InlineData("1.6")]
        [InlineData("1.7")]
        [InlineData("1.8")]
        [InlineData("1.9")]
        [InlineData("1.10")]
        [InlineData("1.11")]
        [InlineData("1.12")]
        public void Chain_EveryStartVersion_ReachesLatestWithTheVersionStamped(string from)
        {
            var doc = Raw($"<sdf version='{from}'><world name='w'><model name='m'><link name='l'/></model></world></sdf>");
            var errors = Converter.ConvertToLatest(doc);
            Assert.Empty(errors);
            Assert.Equal("1.12", doc.Version());
            AssertTree("<sdf version='1.12'><world name='w'><model name='m'><link name='l'/></model></world></sdf>", doc);
        }

        [Theory]
        [InlineData("1.4", "1.12")]
        [InlineData("1.4", "1.5")]
        [InlineData("1.4", "1.7")]
        [InlineData("1.5", "1.8")]
        [InlineData("1.6", "1.12")]
        [InlineData("1.7", "1.9")]
        [InlineData("1.8", "1.12")]
        [InlineData("1.9", "1.10")]
        [InlineData("1.10", "1.12")]
        [InlineData("1.11", "1.12")]
        public void Chain_OneShotEqualsStepByStep(string from, string to)
        {
            string xml = SetVersion(Everything14, from);

            var oneShot = Raw(xml);
            Assert.Empty(Converter.Convert(oneShot, to));

            var stepwise = Raw(xml);
            int i = Array.IndexOf(Versions, from);
            int end = Array.IndexOf(Versions, to);
            for (i++; i <= end; i++)
                Assert.Empty(Converter.Convert(stepwise, Versions[i]));

            Assert.Equal(Dump(stepwise), Dump(oneShot));
            Assert.Equal(to, oneShot.Version());
        }

        [Fact]
        public void Chain_StepByStep_StopsWhereAsked()
        {
            // 1.4 -> 1.5: use_parent_model_frame added, actor static is an element
            var doc = Raw(Everything14);
            Assert.Empty(Converter.Convert(doc, "1.5"));
            Assert.Equal("1.5", doc.Version());
            Assert.Equal("true", doc.At("world/model/joint/axis/use_parent_model_frame").Txt());
            Assert.Equal("true", doc.At("world/model/joint/axis2/use_parent_model_frame").Txt());
            Assert.Equal("true", doc.At("world/actor/static").Txt());
            // nothing from later steps yet
            Assert.NotNull(doc.TryAt("world/physics/gravity"));
            Assert.Equal("base", doc.At("world/model/joint/pose").Attr("frame"));
            Assert.NotNull(doc.TryAt("world/model/link#1/sensor/imu/noise"));

            // 1.5 -> 1.6: gravity/magnetic_field and the IMU noise
            Assert.Empty(Converter.Convert(doc, "1.6"));
            Assert.Null(doc.TryAt("world/physics/gravity"));
            Assert.Equal("0 0 -3", doc.At("world/gravity").Txt());
            Assert.Equal("1 2 3", doc.At("world/magnetic_field").Txt());
            Assert.Null(doc.TryAt("world/model/link#1/sensor/imu/noise"));
            Assert.Equal("0.1", doc.At("world/model/link#1/sensor/imu/angular_velocity/z/noise/mean").Txt());
            Assert.Equal("base", doc.At("world/model/joint/pose").Attr("frame"));

            // 1.6 -> 1.7: frame -> relative_to, use_parent_model_frame -> expressed_in
            Assert.Empty(Converter.Convert(doc, "1.7"));
            Assert.Equal("base", doc.At("world/model/joint/pose").Attr("relative_to"));
            Assert.Null(doc.At("world/model/joint/pose").GetAttribute("frame"));
            Assert.Equal("__model__", doc.At("world/model/joint/axis/xyz").Attr("expressed_in"));
            Assert.Null(doc.TryAt("world/model/joint/axis/use_parent_model_frame"));
            Assert.Equal("", doc.At("world/model/link#0/inertial/pose").Attr("relative_to"));

            // 1.7 -> 1.8: the empty inertial relative_to goes
            Assert.Empty(Converter.Convert(doc, "1.8"));
            Assert.Null(doc.At("world/model/link#0/inertial/pose").GetAttribute("relative_to"));
            Assert.Equal("base", doc.At("world/model/link#0/visual/pose").Attr("relative_to"));

            Assert.Empty(Converter.Convert(doc, "1.12"));
            AssertTree(Everything112, doc);
        }

        [Fact]
        public void Chain_IntermediateTarget_LeavesLaterRulesUnapplied()
        {
            var doc = Raw(Everything14);
            Assert.Empty(Converter.Convert(doc, "1.6"));
            Assert.Equal("1.6", doc.Version());
            Assert.Equal("true", doc.At("world/model/joint/axis/use_parent_model_frame").Txt());
            Assert.Equal("base", doc.At("world/model/joint/pose").Attr("frame"));
            Assert.Equal("0 0 -3", doc.At("world/gravity").Txt());
        }

        [Fact]
        public void Chain_StartingInTheMiddle_SkipsEarlierRules()
        {
            // a 1.6 file is not subject to the 1.4 / 1.5 rules even if it looks like 1.4 content
            var doc = Raw(
                "<sdf version='1.6'><world name='w'><physics><gravity>0 0 -1</gravity></physics>" +
                "<actor name='a' static='true'/>" +
                "<model name='m'><joint name='j' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint></model></world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            AssertTree(
                "<sdf version='1.12'><world name='w'><physics><gravity>0 0 -1</gravity></physics>" +
                "<actor name='a' static='true'/>" +
                "<model name='m'><joint name='j' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint></model></world></sdf>", doc);
        }

        [Fact]
        public void Chain_ConvertingToTheCurrentVersion_IsANoOp()
        {
            var doc = Raw(Everything112);
            string before = Dump(doc);
            Assert.Empty(Converter.Convert(doc, "1.12"));
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal(before, Dump(doc));
        }

        [Fact]
        public void Chain_ConvertingToTheSameIntermediateVersion_IsANoOp()
        {
            var doc = Raw(Everything14);
            string before = Dump(doc);
            Assert.Empty(Converter.Convert(doc, "1.4"));
            Assert.Equal(before, Dump(doc));
        }

        [Fact]
        public void Chain_ErrorsOfSeveralStepsAreCollectedInOrder()
        {
            // 1.6 -> 1.7 produces "frame='' " relative_to values; the 1.7 -> 1.8 unflatten then
            // reports every pose of a flattened link that does not carry the prefix
            var doc = Raw(
                "<sdf version='1.6'><world name='w'><model name='m'>" +
                "<link name='A::l'><visual name='v'><pose frame=''>0 0 0 0 0 0</pose></visual><collision name='c'><pose frame='x'>0 0 0 0 0 0</pose></collision></link>" +
                "</model></world></sdf>");
            var errors = Converter.ConvertToLatest(doc);

            Assert.Equal(2, errors.Count);
            Assert.All(errors, e =>
            {
                Assert.Equal(ErrorCode.ConversionError, e.Code);
                Assert.Equal("Pose attribute 'relative_to' does not start with A", e.Message);
            });
            // everything converted anyway
            Assert.Equal("1.12", doc.Version());
            Assert.Equal("", doc.At("world/model/model[A]/link[l]/visual/pose").Attr("relative_to"));
            Assert.Equal("x", doc.At("world/model/model[A]/link[l]/collision/pose").Attr("relative_to"));
        }

        // ================================================================== unsupported versions

        [Theory]
        [InlineData("1.2", "1.12")]
        [InlineData("1.0", "1.12")]
        [InlineData("1.1", "1.12")]
        [InlineData("0.9", "1.12")]
        [InlineData("2.0", "1.12")]
        [InlineData("1.13", "1.12")]
        [InlineData("1.99", "1.12")]
        [InlineData("1.40", "1.12")]
        [InlineData("1", "1.12")]
        [InlineData("1.4.0", "1.12")]
        [InlineData("v1.4", "1.12")]
        [InlineData(" 1.4", "1.12")]
        [InlineData("1.4 ", "1.12")]
        [InlineData("", "1.12")]
        [InlineData("latest", "1.12")]
        [InlineData("1.2", "1.3")]
        [InlineData("1.2", "1.4")]
        public void Unsupported_OriginalVersion_IsAnError_TheTreeIsUntouched(string original, string target)
        {
            const string body = "<world name='w'><physics><gravity>0 0 -1</gravity></physics><actor name='a' static='true'/></world>";
            var doc = Raw($"<sdf version='{original}'>{body}</sdf>");
            string before = Dump(doc);

            var errors = Converter.Convert(doc, target);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal($"Unable to convert from SDF version {original} to {target}", error.Message);
            Assert.Equal(before, Dump(doc));
            Assert.Equal(original, doc.Version());
        }

        [Fact]
        public void Unsupported_ConvertToLatest_FromTooOldVersion()
        {
            // 1.2 -> 1.3 (and older) is deliberately not part of the chain; the error is the contract
            var doc = Raw("<sdf version='1.2'><world name='w'/></sdf>");
            var error = Assert.Single(Converter.ConvertToLatest(doc));
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Unable to convert from SDF version 1.2 to 1.12", error.Message);
            Assert.Equal("1.2", doc.Version());
        }

        [Theory]
        [InlineData("1.12", "1.4")]
        [InlineData("1.12", "1.11")]
        [InlineData("1.11", "1.10")]
        [InlineData("1.7", "1.5")]
        [InlineData("1.7", "1.6")]
        [InlineData("1.5", "1.4")]
        [InlineData("1.4", "1.3")]
        [InlineData("1.3", "1.2")]
        [InlineData("1.4", "1.13")]
        [InlineData("1.4", "2.0")]
        [InlineData("1.6", "banana")]
        [InlineData("1.6", "")]
        [InlineData("1.6", "1.6.0")]
        [InlineData("1.6", "1.60")]
        public void Unsupported_TargetVersion_IsAnError_TheTreeIsUntouched(string original, string target)
        {
            var doc = Raw($"<sdf version='{original}'><world name='w'><physics><gravity>0 0 -1</gravity></physics></world></sdf>");
            string before = Dump(doc);

            var errors = Converter.Convert(doc, target);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal($"Unable to convert from SDF version {original} to {target}", error.Message);
            Assert.Equal(before, Dump(doc));
        }

        [Fact]
        public void Unsupported_FailedConversion_CanBeFollowedByASupportedOne()
        {
            var doc = Raw("<sdf version='1.4'><world name='w'><actor name='a' static='true'/></world></sdf>");
            Assert.Single(Converter.Convert(doc, "1.3"));
            Assert.Equal("1.4", doc.Version());
            Assert.Empty(Converter.Convert(doc, "1.5"));
            Assert.Equal("true", doc.At("world/actor/static").Txt());
        }

        [Fact]
        public void MissingVersionAttribute_IsAnErrorAndNothingChanges()
        {
            var doc = Raw("<sdf><world name='w'><physics><gravity>0 0 -1</gravity></physics></world></sdf>");
            string before = Dump(doc);
            var error = Assert.Single(Converter.ConvertToLatest(doc));
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Unable to determine original SDF version", error.Message);
            Assert.Equal(before, Dump(doc));
        }

        [Fact]
        public void NonSdfRoot_IsLeftAlone_WhateverTheTarget()
        {
            var model = Raw("<model name='m' version='1.4'><joint name='j' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint></model>");
            string before = Dump(model);
            Assert.Empty(Converter.Convert(model, "1.12"));
            Assert.Empty(Converter.Convert(model, "nonsense"));
            Assert.Empty(Converter.ConvertToLatest(model));
            Assert.Equal(before, Dump(model));
        }

        [Fact]
        public void Arguments_AreChecked()
        {
            Assert.Throws<ArgumentNullException>(() => Converter.ConvertToLatest(null!));
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(null!, "1.12"));
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(Raw("<sdf version='1.4'/>"), (string)null!));
        }

        // ================================================================== robustness

        [Fact]
        public void Robust_EmptyDocuments_AndEmptyElements_DoNotThrow()
        {
            string[] bodies =
            {
                "",
                "<world/>",
                "<world name='w'/><world name='x'/>",
                "<model/>",
                "<model name='m'><joint/><joint name='j'/><link/></model>",
                "<world><physics/><model><link><sensor><imu/></sensor></link></model></world>",
                "<world><physics><gravity/><magnetic_field/></physics></world>",
                "<model name='m'><joint name='j' type='revolute'><axis/><axis2/></joint></model>",
                "<model name='m'><joint name='j' type='revolute'><axis><use_parent_model_frame/></axis></joint></model>",
                "<world><actor/><actor name='a'/><actor static=''/></world>",
                "<model name='m'><pose/><pose frame=''/><link name='l'><inertial/><inertial><pose/></inertial></link></model>",
                "<model name='m'><link name='l'><sensor name='s' type='imu'><imu><noise/></imu></sensor></link></model>",
            };

            foreach (string body in bodies)
            {
                var doc = Raw($"<sdf version='1.4'>{body}</sdf>");
                var errors = Converter.ConvertToLatest(doc);
                Assert.True(errors.Count == 0, $"body '{body}' gave: {Messages(errors)}");
                Assert.Equal("1.12", doc.Version());
            }

            // an <sdf> without any children, in each version
            foreach (string version in Versions.Take(Versions.Length - 1))
            {
                var doc = Raw($"<sdf version='{version}'/>");
                Assert.Empty(Converter.ConvertToLatest(doc));
                Assert.Empty(doc.Children);
            }
        }

        [Fact]
        public void Robust_EmptyElementsGetTheirDefaultsWhereRulesAskForThem()
        {
            // 1.4 actor without name still gets its static element, 1.5 empty IMU gets its two groups
            var doc = Raw("<sdf version='1.4'><world><actor static='true'/></world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("true", doc.At("world/actor/static").Txt());

            doc = Raw("<sdf version='1.5'><model name='m'><link name='l'><sensor name='s' type='imu'><imu/></sensor></link></model></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.NotNull(doc.TryAt("model/link/sensor/imu/angular_velocity"));
            Assert.NotNull(doc.TryAt("model/link/sensor/imu/linear_acceleration"));
        }

        [Fact]
        public void Robust_Comments_DoNotChangeTheResult()
        {
            string plain = Everything14;
            string commented = plain
                .Replace("<world name='w'>", "<!-- first --><world name='w'><!-- inside world -->")
                .Replace("<physics type='ode'>", "<!-- physics --><physics type='ode'><!-- gravity follows -->")
                .Replace("<axis><xyz>0 0 1</xyz></axis>", "<axis><!-- the axis --><xyz>0 0 1</xyz><!-- end --></axis>")
                .Replace("</sdf>", "<!-- last --></sdf>");
            Assert.Contains("<!--", commented);

            var a = Raw(plain);
            var b = Raw(commented);
            Assert.Empty(Converter.ConvertToLatest(a));
            Assert.Empty(Converter.ConvertToLatest(b));
            Assert.Equal(Dump(a), Dump(b));
        }

        [Fact]
        public void Robust_WhitespaceAndLineEndings_DoNotChangeTheResult()
        {
            string compact = System.Text.RegularExpressions.Regex.Replace(Everything14, @">\s+<", "><");
            string crlf = Everything14.Replace("\r\n", "\n").Replace("\n", "\r\n");
            string tabs = Everything14.Replace("  ", "\t");
            string padded = Everything14
                .Replace("<gravity>0 0 -3</gravity>", "<gravity>\n   0 0 -3\n</gravity>")
                .Replace("<static>", "<static>")
                .Replace("<xyz>0 0 1</xyz>", "<xyz>  0 0 1  </xyz>");

            var baseline = Raw(Everything14);
            Assert.Empty(Converter.ConvertToLatest(baseline));
            foreach (string variant in new[] { compact, crlf, tabs, padded })
            {
                var doc = Raw(variant);
                Assert.Empty(Converter.ConvertToLatest(doc));
                Assert.Equal(Dump(baseline), Dump(doc));
            }
        }

        [Fact]
        public void Robust_AttributeValuesWithSpaces_AreMovedExactly()
        {
            var doc = Raw("<sdf version='1.6'><model name='m'><pose frame=' a  b '>0 0 0 0 0 0</pose><link name='my link'/></model></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal(" a  b ", doc.At("model/pose").Attr("relative_to"));
            Assert.Equal("my link", doc.At("model/link").Attr("name"));
        }

        [Fact]
        public void Robust_SameNameForAttributeAndElement()
        {
            // actor with both a static attribute and a static element
            var doc = Raw("<sdf version='1.4'><world name='w'><actor name='a' static='true'><name>n</name><static>false</static></actor></world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            var actor = doc.At("world/actor");
            Assert.Equal("a", actor.Attr("name"));
            Assert.Equal(new[] { "n", "false", "true" }, actor.Children.Select(c => c.Txt()!).ToArray());

            // gravity element that carries an attribute named like itself
            doc = Raw("<sdf version='1.5'><world name='w'><physics><gravity gravity='x' name='y'>0 0 -2</gravity></physics></world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("x", doc.At("world/gravity").Attr("gravity"));
            Assert.Equal("y", doc.At("world/gravity").Attr("name"));

            // pose with relative_to AND a child element of that name
            doc = Raw("<sdf version='1.6'><model name='m'><pose frame='f'>0 0 0 0 0 0<relative_to>child</relative_to></pose></model></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("f", doc.At("model/pose").Attr("relative_to"));
            Assert.Equal("child", doc.At("model/pose/relative_to").Txt());

            // an element named "frame" next to a pose with a frame attribute
            doc = Raw("<sdf version='1.6'><model name='m'><frame name='frame'><pose frame='frame'>0 0 0 0 0 0</pose></frame><pose frame='frame'>0 0 0 0 0 0</pose></model></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("frame", doc.At("model/frame/pose").Attr("relative_to"));
            Assert.Equal("frame", doc.At("model/pose").Attr("relative_to"));
        }

        [Fact]
        public void Robust_ManySiblings_AreAllConverted_Independently()
        {
            const int n = 200;
            string body = string.Concat(Enumerable.Range(0, n).Select(i =>
                $"<model name='m{i}'><pose frame='f{i}'>0 0 0 0 0 0</pose>" +
                $"<joint name='j{i}' type='revolute'><axis><xyz>0 0 1</xyz>{(i % 2 == 0 ? "<use_parent_model_frame>true</use_parent_model_frame>" : "")}</axis></joint>" +
                $"<link name='l{i}'><inertial><pose relative_to=''>0 0 0 0 0 0</pose></inertial></link></model>"));
            var doc = Raw($"<sdf version='1.6'><world name='w'>{body}</world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));

            for (int i = 0; i < n; i++)
            {
                var m = doc.At($"world/model#{i}");
                Assert.Equal($"f{i}", m.At("pose").Attr("relative_to"));
                var xyz = m.At("joint/axis/xyz");
                Assert.Equal(i % 2 == 0 ? "__model__" : null, xyz.Attr("expressed_in"));
                Assert.Null(m.At("link/inertial/pose").GetAttribute("relative_to"));
            }
        }

        [Fact]
        public void Robust_DeepNesting_IsConvertedOnEveryLevel()
        {
            const int depth = 300;
            string xml = "<sdf version='1.6'><world name='w'>" +
                         string.Concat(Enumerable.Range(0, depth).Select(i =>
                             $"<model name='m{i}'><pose frame='f{i}'>0 0 0 0 0 0</pose><joint name='j{i}' type='revolute'><axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></joint>")) +
                         string.Concat(Enumerable.Repeat("</model>", depth)) + "</world></sdf>";
            var doc = Raw(xml);
            Assert.Empty(Converter.ConvertToLatest(doc));

            var m = doc.At("world/model");
            for (int i = 0; i < depth; i++)
            {
                Assert.Equal($"f{i}", m.At("pose").Attr("relative_to"));
                Assert.Equal("__model__", m.At("joint/axis/xyz").Attr("expressed_in"));
                if (i < depth - 1) m = m.At("model");
            }
            Assert.Null(m.TryAt("model"));
        }

        [Fact]
        public void Robust_ConvertingTwice_IsIdempotent()
        {
            var doc = Raw(Everything14);
            Assert.Empty(Converter.ConvertToLatest(doc));
            string once = Dump(doc);
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal(once, Dump(doc));
        }

        [Fact]
        public void Robust_ConversionOfAClone_DoesNotTouchTheOriginal()
        {
            var original = Raw(Everything14);
            string before = Dump(original);
            var clone = original.Clone();
            Assert.Empty(Converter.ConvertToLatest(clone));
            Assert.Equal(before, Dump(original));
            Assert.NotEqual(before, Dump(clone));
        }

        [Fact]
        public void Robust_UnknownElementsAndNamespacedContent_AreKept()
        {
            var doc = Raw("<sdf version='1.4'><world name='w'><custom_thing a='1'><nested>text</nested></custom_thing>" +
                          "<model name='m'><my:data>7</my:data><joint name='j' type='revolute'><axis><xyz>0 0 1</xyz><vendor_tag>x</vendor_tag></axis></joint></model></world></sdf>");
            Assert.Empty(Converter.ConvertToLatest(doc));
            Assert.Equal("text", doc.At("world/custom_thing/nested").Txt());
            Assert.Equal("1", doc.At("world/custom_thing").Attr("a"));
            Assert.Equal("7", doc.At("world/model/my:data").Txt());
            Assert.Equal("x", doc.At("world/model/joint/axis/vendor_tag").Txt());
            Assert.Equal("__model__", doc.At("world/model/joint/axis/xyz").Attr("expressed_in"));
        }

        [Fact]
        public void Robust_ParsedVersionAttribute_ChangesEvenIfTheRestFails()
        {
            // the version is stamped before the rules run (as upstream), so an erroring rule
            // does not leave the document half-versioned
            var doc = Raw("<sdf version='1.7'><world name='w'><model name='m'><link name='A::l'><visual name='v'><pose relative_to='bad'/></visual></link></model></world></sdf>");
            var errors = Converter.ConvertToLatest(doc);
            Assert.Single(errors);
            Assert.Equal("1.12", doc.Version());
        }

        // ================================================================== sample files

        [Theory]
        [InlineData("test_converter_v1_4.sdf")]
        [InlineData("test_converter_v1_5.sdf")]
        [InlineData("test_converter_v1_6.sdf")]
        [InlineData("test_converter_v1_7.sdf")]
        public void SampleFiles_ConvertTheSameInOneShotAndStepByStep(string file)
        {
            string xml = File.ReadAllText(DataFile(file));

            var oneShot = Raw(xml);
            string from = oneShot.Version();
            Assert.Empty(Converter.ConvertToLatest(oneShot));

            var stepwise = Raw(xml);
            for (int i = Array.IndexOf(Versions, from) + 1; i < Versions.Length; i++)
                Assert.Empty(Converter.Convert(stepwise, Versions[i]));

            Assert.Equal(Dump(stepwise), Dump(oneShot));
            Assert.Equal("1.12", oneShot.Version());
        }
    }
}
