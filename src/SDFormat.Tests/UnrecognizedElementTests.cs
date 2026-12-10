// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The spec check of the parser: unknown elements and attributes and deprecated elements, reported through the
// ParserConfig policies (ported from test/integration/unknown.cc, src/parser_TEST.cc and
// test/integration/deprecated_specs.cc, plus cases of this port).

using System.Collections.Generic;
using System.Linq;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class UnrecognizedElementTests
    {
        private static readonly ErrorCode[] SpecCodes =
        {
            ErrorCode.ElementIncorrectType, ErrorCode.AttributeIncorrectType, ErrorCode.ElementDeprecated,
        };

        private static ParserConfig Config(EnforcementPolicy unrecognized,
            EnforcementPolicy warnings = EnforcementPolicy.Warn, EnforcementPolicy? deprecated = null)
        {
            var config = new ParserConfig { UnrecognizedElementsPolicy = unrecognized, WarningsPolicy = warnings };
            if (deprecated.HasValue)
                config.DeprecatedElementsPolicy = deprecated.Value;
            return config;
        }

        private static List<SdfError> SpecErrors(IEnumerable<SdfError> errors) =>
            errors.Where(e => SpecCodes.Contains(e.Code)).ToList();

        private static string Unknown(string element, string parent) =>
            $"XML Element[{element}], child of element[{parent}], not defined in SDF. " +
            $"Copying[{element}] as children of [{parent}].\n";

        // test/sdf/unrecognized_elements.sdf
        private const string UnrecognizedElementsSdf = @"<?xml version=""1.0"" ?>
<sdf version=""1.6"">
  <model name=""joint_incorrect_tags"" some_attribute=""staheousth"">
    <link name=""link"">
      <pose>0 0 1 0 0 0</pose>
      <not_a_link_element>This should trigger a warning</not_a_link_element>
    </link>
    <not_a_model_element>This should also trigger a warning</not_a_model_element>
  </model>
  <not_an_sdf_element>Warnings time</not_an_sdf_element>
</sdf>";

        // ---- Upstream cases -------------------------------------------------------------------------------

        [Fact]
        public void UnrecognizedElements_ErrPolicy_ReportsEveryUnknownElementInDocumentOrder()
        {
            var (root, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(UnrecognizedElementsSdf);

            Assert.NotNull(root);
            var found = SpecErrors(errors);
            Assert.Equal(3, found.Count);
            Assert.All(found, e => Assert.Equal(ErrorCode.ElementIncorrectType, e.Code));
            Assert.Equal(Unknown("not_a_link_element", "link"), found[0].Message);
            Assert.Equal(Unknown("not_a_model_element", "model"), found[1].Message);
            Assert.Equal(Unknown("not_an_sdf_element", "sdf"), found[2].Message);

            Assert.Equal(SdfParser.StringSource, found[0].FilePath);
            Assert.Equal(6, found[0].LineNumber);
            Assert.Equal("/sdf/model[@name=\"joint_incorrect_tags\"]/link[@name=\"link\"]/not_a_link_element",
                found[0].XmlPath);
        }

        [Theory]
        [InlineData(EnforcementPolicy.Warn)]
        [InlineData(EnforcementPolicy.Log)]
        public void UnrecognizedElements_WarnOrLogPolicy_ReturnsNoError(EnforcementPolicy policy)
        {
            var (_, errors) = new SdfParser(Config(policy)).Parse(UnrecognizedElementsSdf);
            Assert.Empty(errors);
        }

        [Fact]
        public void UnrecognizedElements_WarnPolicy_GoesToTheWarnings()
        {
            var parser = new SdfParser(Config(EnforcementPolicy.Warn));
            parser.Parse(UnrecognizedElementsSdf);

            // The unknown attribute goes through the warnings policy (WARN by default) and comes first, as
            // upstream reads the attributes of an element before its children.
            Assert.Equal(4, parser.Warnings.Count);
            Assert.Equal(ErrorCode.AttributeIncorrectType, parser.Warnings[0].Code);
            Assert.Equal(Unknown("not_a_link_element", "link"), parser.Warnings[1].Message);
            Assert.Equal(Unknown("not_an_sdf_element", "sdf"), parser.Warnings[3].Message);
        }

        [Fact]
        public void UnrecognizedElements_LogPolicy_IsDropped()
        {
            var parser = new SdfParser(Config(EnforcementPolicy.Log, EnforcementPolicy.Log));
            var (_, errors) = parser.Parse(UnrecognizedElementsSdf);
            Assert.Empty(errors);
            Assert.Empty(parser.Warnings);
        }

        [Fact]
        public void UnrecognizedElements_WithNamespaces_AreAllowed()
        {
            const string xml = @"<?xml version=""1.0"" ?>
<sdf version=""1.8"" xmlns:third_party_software=""custom_ns_uri"">
  <model name=""namespaced_tags"" third_party_software:attr=""x"">
    <link name=""link"">
      <pose>0 0 1 0 0 0</pose>
      <third_party_software:not_a_link_element>
        This should be ignored because it's namespaced
      </third_party_software:not_a_link_element>
    </link>
    <third_party_software:not_a_model_element>
      This should also be ignored
    </third_party_software:not_a_model_element>
  </model>
  <third_party_software:not_an_sdf_element>
    Ignore this one too
  </third_party_software:not_an_sdf_element>
</sdf>";
            var parser = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err));
            var (_, errors) = parser.Parse(xml);
            Assert.Empty(errors);
            Assert.Empty(parser.Warnings);
        }

        private static string OldElementModel(string version) => $@"<?xml version=""1.0"" ?>
<sdf version=""{version}"">
  <model name=""default"">
    <joint name=""joint_WA"" type=""revolute"">
      <parent>world</parent>
      <child>A</child>
      <axis>
        <xyz>0 1 0</xyz>
        <use_parent_model_frame>1</use_parent_model_frame>
      </axis>
    </joint>
    <link name=""A""/>
  </model>
</sdf>";

        [Fact]
        public void OldElementsInNewSchemas_AreConvertedFromOldVersions()
        {
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(OldElementModel("1.6"));
            Assert.Empty(SpecErrors(errors));
        }

        [Fact]
        public void OldElementsInNewSchemas_AreUnknownInNewVersions()
        {
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(OldElementModel("1.8"));
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal(Unknown("use_parent_model_frame", "axis"), error.Message);
        }

        [Fact]
        public void ElementRemovedAfterDeprecation_IsReportedWithItsLine()
        {
            const string xml = @"<?xml version=""1.0"" ?>
    <sdf version=""1.9"">
      <model name=""test_model"">
        <link name=""link_0""/>
        <link name=""link_1""/>
        <joint name=""joint"" type=""revolute"">
          <parent>link_0</parent>
          <child>link_1</child>
          <axis>
            <initial_position>0.1</initial_position> <!-- Removed in 1.9 -->
          </axis>
        </joint>
      </model>
    </sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(xml);
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal(ErrorCode.ElementIncorrectType, error.Code);
            Assert.Equal(10, error.LineNumber);
        }

        // ---- Deprecated elements --------------------------------------------------------------------------

        private const string DeprecatedJoint = @"<sdf version=""1.12"">
  <model name=""m"">
    <link name=""a""/>
    <link name=""b""/>
    <joint name=""j"" type=""screw"">
      <parent>a</parent>
      <child>b</child>
      <thread_pitch>2</thread_pitch>
    </joint>
  </model>
</sdf>";

        [Fact]
        public void DeprecatedElement_ErrPolicy_IsAnError()
        {
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Warn, deprecated: EnforcementPolicy.Err))
                .Parse(DeprecatedJoint);
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal(ErrorCode.ElementDeprecated, error.Code);
            Assert.Equal("SDF Element[thread_pitch] is deprecated\n", error.Message);
            Assert.Equal("/sdf/model[@name=\"m\"]/joint[@name=\"j\"]/thread_pitch", error.XmlPath);
            Assert.Equal(8, error.LineNumber);
        }

        [Fact]
        public void DeprecatedElement_FollowsTheWarningsPolicyUnlessSet()
        {
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Warn, EnforcementPolicy.Err)).Parse(DeprecatedJoint);
            Assert.Equal(ErrorCode.ElementDeprecated, Assert.Single(SpecErrors(errors)).Code);

            // CanEmitWarningWithErrorEnforcmentPolicy: an explicit WARN wins over the warnings policy ERR.
            var parser = new SdfParser(Config(EnforcementPolicy.Warn, EnforcementPolicy.Err, EnforcementPolicy.Warn));
            (_, errors) = parser.Parse(DeprecatedJoint);
            Assert.Empty(SpecErrors(errors));
            Assert.Contains(parser.Warnings, w => w.Message.Contains("SDF Element[thread_pitch] is deprecated"));
        }

        [Fact]
        public void DeprecatedElement_DefaultConfig_IsOnlyAWarning()
        {
            var parser = new SdfParser(new ParserConfig());
            var (_, errors) = parser.Parse(DeprecatedJoint);
            Assert.Empty(errors);
            Assert.Equal(ErrorCode.ElementDeprecated, Assert.Single(parser.Warnings).Code);
        }

        // ---- Attributes -----------------------------------------------------------------------------------

        [Fact]
        public void UnknownAttribute_GoesThroughTheWarningsPolicy()
        {
            const string xml = "<sdf version='1.12'>\n<model name='m' bogus='1' ns:custom='2'>\n<link name='l'/>\n</model>\n</sdf>";

            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err)).Parse(xml);
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal(ErrorCode.AttributeIncorrectType, error.Code);
            Assert.Equal("XML Attribute[bogus] in element[model] not defined in SDF.\n", error.Message);
            Assert.Equal("/sdf/model[@name=\"m\"][@bogus=\"1\"]", error.XmlPath);
            Assert.Equal(2, error.LineNumber);

            // The unrecognized elements policy does not apply to attributes.
            (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Warn)).Parse(xml);
            Assert.Empty(errors);
        }

        [Fact]
        public void PoseAttributes_AreKnown()
        {
            const string xml = @"<sdf version='1.12'><model name='m' canonical_link='l' placement_frame='l'>
  <pose relative_to='l' degrees='true' rotation_format='euler_rpy'>0 0 0 0 0 90</pose>
  <link name='l'><pose relative_to='__model__'>0 0 0 0 0 0</pose></link>
  <frame name='f' attached_to='l'/>
</model></sdf>";
            var parser = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err, EnforcementPolicy.Err));
            var (_, errors) = parser.Parse(xml);
            Assert.Empty(errors);
            Assert.Empty(parser.Warnings);
        }

        // ---- Port specific cases --------------------------------------------------------------------------

        [Fact]
        public void TyposInSensorNoise_AreReported()
        {
            const string xml = @"<sdf version='1.12'><model name='m'><link name='l'>
  <sensor name='cam' type='camera'>
    <camera>
      <image><width>320</width><height>240</height></image>
      <noise><type>gaussian</type><mean>0</mean><stdev>0.007</stdev></noise>
    </camera>
  </sensor>
  <sensor name='lidar' type='gpu_lidar'>
    <lidar>
      <scan><horizontal><samples>10</samples></horizontal></scan>
      <range><min>0.1</min><max>10</max></range>
      <noise><type>gaussian</type><stddev>0.01</stddev></noise>
    </lidar>
  </sensor>
  <sensor name='imu' type='imu'>
    <imu><angular_velocity><x><noise type='gaussian'><stdev>0.1</stdev></noise></x></angular_velocity></imu>
  </sensor>
</link></model></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(xml);
            var found = SpecErrors(errors);
            Assert.Equal(2, found.Count);
            Assert.Equal(Unknown("stdev", "noise"), found[0].Message);
            Assert.Equal("/sdf/model[@name=\"m\"]/link[@name=\"l\"]/sensor[@name=\"cam\"]/camera/noise/stdev",
                found[0].XmlPath);
            Assert.Equal(5, found[0].LineNumber);
            Assert.Equal("/sdf/model[@name=\"m\"]/link[@name=\"l\"]/sensor[@name=\"imu\"]/imu/angular_velocity/x/noise/stdev",
                found[1].XmlPath);
        }

        [Fact]
        public void PluginContent_IsNotChecked_ButItsAttributesAre()
        {
            const string xml = @"<sdf version='1.12'><world name='w'>
  <plugin name='p' filename='libp.so' bogus='x'>
    <anything><goes attr='1'>here</goes></anything>
  </plugin>
  <model name='m'><link name='l'/>
    <plugin name='q' filename='libq.so'><ros><namespace>/a</namespace></ros></plugin>
  </model>
</world></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err)).Parse(xml);
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal("XML Attribute[bogus] in element[plugin] not defined in SDF.\n", error.Message);
        }

        [Fact]
        public void IncludeContent_IsCheckedAgainstTheIncludeDescription()
        {
            const string xml = @"<sdf version='1.12'><world name='w'>
  <include merge='false' bogus='1'>
    <uri>model://box</uri>
    <name>b</name>
    <static>true</static>
    <pose frmae='x'>1 0 0 0 0 0</pose>
    <plugin name='p' filename='libp.so'><free_form/></plugin>
    <experimental:params/>
    <not_an_include_element/>
  </include>
  <model name='m'><link name='l'/>
    <include><uri>model://a</uri><placement_frame>x</placement_frame><pose>0 0 0 0 0 0</pose></include>
  </model>
</world></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err)).Parse(xml);
            var found = SpecErrors(errors);
            Assert.Equal(3, found.Count);
            Assert.Equal("XML Attribute[bogus] in element[include] not defined in SDF.\n", found[0].Message);
            Assert.Equal("XML Attribute[frmae] in element[pose] not defined in SDF.\n", found[1].Message);
            Assert.Equal(Unknown("not_an_include_element", "include"), found[2].Message);
        }

        [Fact]
        public void Include_WhereTheSpecHasNone_IsNotReported()
        {
            // <include> is resolved wherever it is written; it is checked only where the parent describes one.
            const string xml = "<sdf version='1.12'><include><uri>model://a</uri><bogus/></include></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(xml);
            Assert.Empty(SpecErrors(errors));
        }

        [Fact]
        public void ContentOfAnUnknownElement_IsNotChecked()
        {
            const string xml = "<sdf version='1.12'><model name='m'><link name='l'/><custom><link><bogus a='1'/></link></custom></model></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err)).Parse(xml);
            Assert.Equal(Unknown("custom", "model"), Assert.Single(SpecErrors(errors)).Message);
        }

        [Fact]
        public void NestedModels_UseTheModelDescription()
        {
            const string xml = @"<sdf version='1.12'><model name='outer'>
  <model name='inner' canonical_link='l'>
    <link name='l'><mass>1</mass></link>
    <model name='deepest'><link name='d'/><static>true</static></model>
  </model>
</model></sdf>";
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err)).Parse(xml);
            var error = Assert.Single(SpecErrors(errors));
            Assert.Equal(Unknown("mass", "link"), error.Message);
            Assert.Equal("/sdf/model[@name=\"outer\"]/model[@name=\"inner\"]/link[@name=\"l\"]/mass", error.XmlPath);
        }

        [Fact]
        public void UnknownContent_StaysInTheTree()
        {
            var (root, _) = new SdfParser(Config(EnforcementPolicy.Err)).Parse(UnrecognizedElementsSdf);
            var model = root!.FindElement("model")!;
            Assert.NotNull(model.FindElement("not_a_model_element"));
            Assert.NotNull(model.FindElement("link")!.FindElement("not_a_link_element"));
            Assert.Equal("staheousth", model.GetAttribute("some_attribute")!.GetAsString());
        }

        [Fact]
        public void DocumentsThatAreNotSdf_AreNotChecked()
        {
            var parser = new SdfParser(Config(EnforcementPolicy.Err, EnforcementPolicy.Err));
            var (_, errors) = parser.Parse("<model name='m'><bogus/></model>");
            Assert.Empty(errors);

            // A version that cannot be converted is not checked against the 1.12 spec either.
            (_, errors) = parser.Parse("<sdf version='0.5'><model name='m'><bogus/></model></sdf>");
            Assert.Empty(SpecErrors(errors));
        }

        [Fact]
        public void Warnings_AreClearedOnEveryParse()
        {
            var parser = new SdfParser(new ParserConfig());
            parser.Parse(UnrecognizedElementsSdf);
            Assert.NotEmpty(parser.Warnings);
            parser.Parse("<sdf version='1.12'><model name='m'><link name='l'/></model></sdf>");
            Assert.Empty(parser.Warnings);
        }

        [Fact]
        public void DefaultParser_FollowsTheGlobalConfig()
        {
            Assert.Same(ParserConfig.GlobalConfig, new SdfParser().Config);
        }

        [Fact]
        public void ParseFile_ReportsTheFile()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("m.sdf", UnrecognizedElementsSdf);
            var (_, errors) = new SdfParser(Config(EnforcementPolicy.Err)).ParseFile(path);
            var found = SpecErrors(errors);
            Assert.Equal(3, found.Count);
            Assert.All(found, e => Assert.Equal(path, e.FilePath));
        }
    }
}
