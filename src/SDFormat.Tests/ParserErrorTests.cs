// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Error reporting of the parser entry points: malformed XML, the <sdf> root and its version, error metadata.

using System.Collections.Generic;
using System.Linq;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class ParserErrorTests
    {
        // ---- Malformed XML --------------------------------------------------------------------------------

        public static IEnumerable<object[]> MalformedXml() => new[]
        {
            // text, line of the error
            new object[] { "<sdf version='1.12'>\n<model name='m'>\n</sdf>", 3 },                  // mismatched end tag
            new object[] { "<sdf version='1.12'>\n<model name='m'>\n", 3 },                        // unclosed tags at the end
            new object[] { "<sdf version='1.12'>\n\n\n<model name='m'>", 4 },                      // unclosed tag
            new object[] { "<sdf version='1.12'>\n  <model name='a & b'/>\n</sdf>", 2 },          // lone ampersand
            new object[] { "<sdf version='1.12'/>\ngarbage", 2 },                                  // text after the root
            new object[] { "<sdf version='1.12'/>\n<sdf version='1.12'/>", 2 },                    // a second root element
            new object[] { "<sdf version='1.12' version='1.12'/>", 1 },                            // duplicate attribute
            new object[] { "<sdf version='1.12'>\n<model name='a' name='b'/>\n</sdf>", 2 },        // duplicate attribute
            new object[] { "<sdf version=1.12/>", 1 },                                             // unquoted attribute
            new object[] { "<sdf version='1.12'\n", 1 },                                           // unfinished start tag
            new object[] { "<sdf version='1.12'>\n<model name='<'/></sdf>", 2 },                   // '<' in an attribute
            new object[] { "<sdf version='1.12'>\n<!-- never closed\n</sdf>", 3 },                 // unterminated comment
            new object[] { "<sdf version='1.12'>\n<![CDATA[ never closed\n</sdf>", 3 },           // unterminated CDATA
            new object[] { "just some text", 1 },                                                  // not XML at all
            new object[] { "<1sdf/>", 1 },                                                         // invalid name
            new object[] { "<sdf>\n&#xZZ;</sdf>", 2 },                                             // invalid character reference
        };

        [Theory]
        [MemberData(nameof(MalformedXml))]
        public void Parse_MalformedXml_ReportsAStringReadErrorWithTheLine(string xml, int line)
        {
            var (root, errors) = new SdfParser().Parse(xml);

            Assert.Null(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.StringRead, error.Code);
            Assert.StartsWith("Error parsing XML from string: ", error.Message);
            Assert.Equal(SdfParser.StringSource, error.FilePath);
            Assert.Equal(line, error.LineNumber);
        }

        [Theory]
        [MemberData(nameof(MalformedXml))]
        public void LoadSdfString_MalformedXml_ReportsTheXmlErrorThenTheFailure(string xml, int line)
        {
            var root = new Root();
            var errors = root.LoadSdfString(xml);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.StringRead, errors[0].Code);
            Assert.StartsWith("Error parsing XML from string: ", errors[0].Message);
            Assert.Equal(line, errors[0].LineNumber);

            // Upstream: "Unable to read SDF string: <the string>"
            Assert.Equal(ErrorCode.StringRead, errors[1].Code);
            Assert.Equal("Unable to read SDF string: " + xml, errors[1].Message);
            Assert.All(errors, e => Assert.Equal(SdfParser.StringSource, e.FilePath));
            Assert.All(errors, e => Assert.Equal(line, e.LineNumber));

            Assert.Equal(0, root.WorldCount);
            Assert.Null(root.StandaloneModel);
            Assert.Null(root.Element);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\n\n")]
        [InlineData("<?xml version='1.0'?>")]
        [InlineData("<!-- only a comment -->")]
        public void Parse_DocumentWithoutARootElement_IsAnError(string xml)
        {
            var (root, errors) = new SdfParser().Parse(xml);

            Assert.Null(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.StringRead, error.Code);
            Assert.Equal(1, error.LineNumber);
        }

        [Fact]
        public void Parse_UnknownNamedEntity_StaysAsWritten()
        {
            // tinyxml2 leaves an entity it does not know in the text.
            var (root, errors) = new SdfParser().Parse("<sdf version='1.12'><custom>a &bogus; b &amp; c &#65;</custom></sdf>");

            Assert.Empty(errors);
            Assert.Equal("a &bogus; b & c A", root!.FindElement("custom")!.Value!.GetAsString());
        }

        [Fact]
        public void Parse_Null_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() => new SdfParser().Parse(null!));
            Assert.Throws<System.ArgumentNullException>(() => new SdfParser().ParseFile(null!));
        }

        [Fact]
        public void Parse_StringWithAByteOrderMark_Loads()
        {
            var (root, errors) = new SdfParser().Parse((char)0xFEFF + ParserSamples.ModelSdf);

            Assert.Empty(errors);
            Assert.Equal("sdf", root!.Name);
        }

        [Fact]
        public void Parse_AcceptsAnyWellFormedRoot_TheSdfCheckIsLeftToTheRoot()
        {
            // The converter and plugin loading parse fragments, so the parser itself does not insist on <sdf>.
            var (root, errors) = new SdfParser().Parse("<plugin name='p' filename='f'><x>1</x></plugin>");

            Assert.Empty(errors);
            Assert.Equal("plugin", root!.Name);
            Assert.Equal("1", root.FindElement("x")!.Value!.GetAsString());
        }

        // ---- The <sdf> root -------------------------------------------------------------------------------

        [Theory]
        [InlineData("<model name='m'><link name='l'/></model>", "model")]
        [InlineData("<world name='w'/>", "world")]
        [InlineData("<light name='l' type='point'/>", "light")]
        [InlineData("<Sdf version='1.12'/>", "Sdf")]
        [InlineData("<foo/>", "foo")]
        public void LoadSdfString_RootThatIsNotSdf_IsAParsingError(string xml, string rootName)
        {
            var root = new Root();
            var errors = root.LoadSdfString(xml);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.Equal("XML does not seem to be an SDFormat or an URDF string.", errors[0].Message);
            Assert.Equal("/" + rootName, errors[0].XmlPath is { } p ? p.Split('[')[0] : null);
            Assert.Equal(ErrorCode.StringRead, errors[1].Code);
            Assert.StartsWith("Unable to read SDF string: ", errors[1].Message);
            Assert.All(errors, e => Assert.Equal(1, e.LineNumber));
            Assert.Equal(0, root.WorldCount);
            Assert.Null(root.StandaloneModel);
        }

        [Fact]
        public void LoadSdfString_UrdfRoot_IsReportedAsUnsupported()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<robot name='r'><link name='l'/></robot>");

            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.Contains("URDF is not supported", errors[0].Message);
            Assert.Equal(ErrorCode.StringRead, errors[^1].Code);
            Assert.Null(root.StandaloneModel);
        }

        [Fact]
        public void LoadSdfString_EmptySdf_LoadsNothingWithoutErrors()
        {
            foreach (var xml in new[] { "<sdf version='1.12'/>", "<sdf version='1.12'></sdf>", "<sdf version='1.12'>\n  <!-- empty -->\n</sdf>" })
            {
                var root = new Root();
                var errors = root.LoadSdfString(xml);

                Assert.Empty(errors);
                Assert.Equal(0, root.WorldCount);
                Assert.Null(root.StandaloneModel);
                Assert.Null(root.StandaloneLight);
                Assert.Null(root.StandaloneActor);
                Assert.Equal("1.12", root.Version);
            }
        }

        [Fact]
        public void LoadSdfString_SdfWithoutVersion_IsAnAttributeMissingError()
        {
            var root = new Root();
            var errors = root.LoadSdfString("<sdf>\n" + ParserSamples.Model + "\n</sdf>");

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.AttributeMissing, errors[0].Code);
            Assert.Equal("Required attribute[version] in element[sdf] is not specified in SDF.", errors[0].Message);
            Assert.Equal("/sdf", errors[0].XmlPath);
            Assert.Equal(1, errors[0].LineNumber);
            Assert.Equal(ErrorCode.StringRead, errors[1].Code);
            Assert.Null(root.StandaloneModel);
        }

        [Theory]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("1.0")]
        [InlineData("1.2")]
        [InlineData("2.0")]
        [InlineData("1.13")]
        [InlineData("0.9")]
        [InlineData("1")]
        [InlineData(" 1.12")]
        public void LoadSdfString_UnsupportedVersion_ReportsConversionAndVersionErrorsAndLoadsNothing(string version)
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(ParserSamples.Model, version));

            Assert.Contains(errors, e => e.Code == ErrorCode.ConversionError);
            var invalid = Assert.Single(errors, e => e.Code == ErrorCode.AttributeInvalid);
            Assert.Equal(
                $"SDF version attribute[{version}] should match the latest version[1.12] when loading DOM objects.",
                invalid.Message);
            Assert.All(errors, e => Assert.Equal(SdfParser.StringSource, e.FilePath));
            Assert.All(errors, e => Assert.Equal(1, e.LineNumber));
            Assert.Null(root.StandaloneModel);
            Assert.Null(root.Element);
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
        public void LoadSdfString_SupportedVersion_LoadsAtTheLatestVersion(string version)
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(ParserSamples.Model, version));

            Assert.Empty(errors);
            Assert.Equal("1.12", root.Version);
            Assert.Equal("m", root.StandaloneModel!.Name);
            Assert.Equal(version, root.Element!.OriginalVersion);
        }

        [Fact]
        public void Parse_RemembersTheDeclaredVersion_AndConverts()
        {
            var (root, errors) = new SdfParser().Parse(ParserSamples.Sdf(ParserSamples.Model, "1.6"));

            Assert.Empty(errors);
            Assert.Equal("1.6", root!.OriginalVersion);
            Assert.Equal("1.12", root.GetAttribute("version")!.GetAsString());
        }

        [Fact]
        public void Parse_UnsupportedVersion_KeepsTheTreeAndTheDeclaredVersion()
        {
            var (root, errors) = new SdfParser().Parse(ParserSamples.Sdf(ParserSamples.Model, "1.0"));

            Assert.NotNull(root);
            Assert.Equal("1.0", root!.GetAttribute("version")!.GetAsString());
            Assert.Equal("1.0", root.OriginalVersion);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal(SdfParser.StringSource, error.FilePath);
            Assert.Equal(1, error.LineNumber);
            Assert.Equal("/sdf", error.XmlPath);
        }

        // ---- Top-level elements ---------------------------------------------------------------------------

        [Fact]
        public void LoadSdfString_StandaloneModelLightAndActor()
        {
            var model = new Root();
            Assert.Empty(model.LoadSdfString(ParserSamples.ModelSdf));
            Assert.Equal("m", model.StandaloneModel!.Name);
            Assert.Null(model.StandaloneLight);
            Assert.Null(model.StandaloneActor);

            var light = new Root();
            Assert.Empty(light.LoadSdfString(ParserSamples.Sdf("<light name='sun' type='directional'/>")));
            Assert.Equal("sun", light.StandaloneLight!.Name);
            Assert.Null(light.StandaloneModel);

            var actor = new Root();
            Assert.Empty(actor.LoadSdfString(ParserSamples.Sdf("<actor name='walker'><link name='l'/></actor>")));
            Assert.Equal("walker", actor.StandaloneActor!.Name);
            Assert.Null(actor.StandaloneModel);
        }

        [Fact]
        public void LoadSdfString_WorldAndModel_LoadsBoth()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf("<world name='w'/>" + ParserSamples.Model));

            Assert.Empty(errors);
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
            Assert.Equal("m", root.StandaloneModel!.Name);
        }

        [Fact]
        public void LoadSdfString_TwoModels_KeepsTheFirstAndReportsTheRest()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<model name='a'><link name='l'/></model>\n<model name='b'><link name='l'/></model>"));

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ElementIncorrectType, error.Code);
            Assert.Equal("Root object can only contain one model. Using the first one found", error.Message);
            Assert.Equal(1, error.LineNumber);
            Assert.Equal("a", root.StandaloneModel!.Name);
        }

        [Fact]
        public void LoadSdfString_TwoLightsAndTwoActors_KeepTheFirstAndReportTheRest()
        {
            var lights = new Root();
            var lightErrors = lights.LoadSdfString(ParserSamples.Sdf(
                "<light name='a' type='point'/><light name='b' type='point'/>"));
            var lightError = Assert.Single(lightErrors);
            Assert.Equal(ErrorCode.ElementIncorrectType, lightError.Code);
            Assert.Equal("Root object can only contain one light. Using the first one found.", lightError.Message);
            Assert.Equal("a", lights.StandaloneLight!.Name);

            var actors = new Root();
            var actorErrors = actors.LoadSdfString(ParserSamples.Sdf(
                "<actor name='a'><link name='l'/></actor><actor name='b'><link name='l'/></actor>"));
            var actorError = Assert.Single(actorErrors);
            Assert.Equal(ErrorCode.ElementIncorrectType, actorError.Code);
            Assert.Equal("Root object can only contain one actor. Using the first one found.", actorError.Message);
            Assert.Equal("a", actors.StandaloneActor!.Name);
        }

        [Fact]
        public void LoadSdfString_ModelAndLight_OnlyOneOfThemIsKept()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(ParserSamples.Model + "<light name='l2' type='point'/>"));

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ElementIncorrectType, error.Code);
            Assert.Equal(
                "Root object can only contain one of model, light or actor, but found more than one type of element. Skipping this light.",
                error.Message);
            Assert.NotNull(root.StandaloneModel);
            Assert.Null(root.StandaloneLight);
        }

        [Fact]
        public void LoadSdfString_LightAndActor_OnlyTheLightIsKept()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<light name='l' type='point'/><actor name='a'><link name='l'/></actor>"));

            var error = Assert.Single(errors);
            Assert.Contains("Skipping this actor.", error.Message);
            Assert.NotNull(root.StandaloneLight);
            Assert.Null(root.StandaloneActor);
        }

        [Fact]
        public void LoadSdfString_ModelAndActor_OnlyTheModelIsKept()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(ParserSamples.Model + "<actor name='a'><link name='l'/></actor>"));

            Assert.Single(errors);
            Assert.NotNull(root.StandaloneModel);
            Assert.Null(root.StandaloneActor);
        }

        [Fact]
        public void LoadSdfString_DuplicateWorldNames_ReportsDuplicateNameButKeepsBothWorlds()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf("<world name='w'/>\n<world name='w'/>"));

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.DuplicateName, error.Code);
            Assert.Equal(
                "World with name[w] already exists. Each world must have a unique name. Skipping this world.", error.Message);
            Assert.Equal(2, error.LineNumber);
            Assert.Equal(2, root.WorldCount);
        }

        [Fact]
        public void LoadSdfString_DistinctWorlds_LoadWithoutErrors()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf("<world name='a'/><world name='b'/><world name='c'/>"));

            Assert.Empty(errors);
            Assert.Equal(new[] { "a", "b", "c" }, root.Worlds.Select(w => w.Name));
        }

        // ---- Unknown elements and attributes --------------------------------------------------------------

        [Theory]
        [InlineData(EnforcementPolicy.Warn)]
        [InlineData(EnforcementPolicy.Err)]
        [InlineData(EnforcementPolicy.Log)]
        public void LoadSdfString_UnknownElementsAndAttributes_AreKeptAndReportedByPolicy(EnforcementPolicy policy)
        {
            // As upstream's readXml: unknown content stays in the tree; Err makes it an error, Warn a warning
            // (Root.Warnings), Log drops the finding.
            var config = new ParserConfig
            {
                WarningsPolicy = policy,
                UnrecognizedElementsPolicy = policy,
                DeprecatedElementsPolicy = policy,
            };
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<model name='m' bogus_attr='1'><link name='l'/><bogus_element>text</bogus_element></model>"), config);

            var reported = policy == EnforcementPolicy.Err ? errors : root.Warnings.ToList();
            if (policy == EnforcementPolicy.Log)
            {
                Assert.Empty(errors);
                Assert.Empty(root.Warnings);
            }
            else
            {
                Assert.Contains(reported, e => e.Message.Contains("bogus_attr"));
                Assert.Contains(reported, e => e.Message.Contains("bogus_element"));
                if (policy == EnforcementPolicy.Warn) Assert.Empty(errors);
            }
            var element = root.StandaloneModel!.Element!;
            Assert.Equal("1", element.GetAttribute("bogus_attr")!.GetAsString());
            Assert.Equal("text", element.FindElement("bogus_element")!.Value!.GetAsString());
        }

        [Fact]
        public void LoadSdfString_CustomNamespacedElements_AreKept()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<model name='m' xmlns:my='urn:my' my:flag='yes'><link name='l'/><my:extra><my:inner>3</my:inner></my:extra></model>"));

            Assert.Empty(errors);
            var element = root.StandaloneModel!.Element!;
            Assert.Equal("yes", element.GetAttribute("my:flag")!.GetAsString());
            Assert.Equal("3", element.FindElement("my:extra")!.FindElement("my:inner")!.Value!.GetAsString());
        }

        [Fact]
        public void LoadSdfString_UndeclaredNamespacePrefix_IsAccepted()
        {
            // tinyxml2 does not process namespaces; neither does the parser.
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<model name='m'><link name='l'/><gz:extra gz:attr='1'/></model>"));

            Assert.Empty(errors);
            var extra = root.StandaloneModel!.Element!.FindElement("gz:extra")!;
            Assert.Equal("1", extra.GetAttribute("gz:attr")!.GetAsString());
        }

        // ---- Error metadata -------------------------------------------------------------------------------

        [Fact]
        public void PoseErrors_CarryTheSourceTheLineAndTheXmlPath()
        {
            var xml = ParserSamples.Sdf(
                "<model name='m'>\n  <pose degrees='maybe'>0 0 0 0 0 0</pose>\n  <link name='l'/>\n</model>");

            var (_, errors) = new SdfParser().Parse(xml);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Equal(SdfParser.StringSource, error.FilePath);
            Assert.Equal(2, error.LineNumber);
            Assert.Equal("/sdf/model[@name=\"m\"]/pose", error.XmlPath);
        }

        [Fact]
        public void ErrorsOfLoadSdfString_AllHaveASourceAndALine()
        {
            // A pose error from the parser, a DOM error and a root level error in one document.
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<model name='a'>\n<pose degrees='x'>0 0 0 0 0 0</pose><link name='l'/></model>\n" +
                "<model name='b'><link name='l'/></model>\n" +
                "<world name='w'><include><uri>file:///no/such/model</uri></include></world>"));

            Assert.True(errors.Count >= 3);
            Assert.Contains(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.Contains(errors, e => e.Code == ErrorCode.UriLookup);
            Assert.Contains(errors, e => e.Code == ErrorCode.ElementIncorrectType);
            Assert.All(errors, e => Assert.Equal(SdfParser.StringSource, e.FilePath));
            Assert.All(errors, e => Assert.True(e.LineNumber >= 1, e.ToString()));
        }

        [Fact]
        public void DomErrors_AreLocatedOnTheTopLevelElementTheyCameFrom()
        {
            var root = new Root();
            var errors = root.LoadSdfString(ParserSamples.Sdf(
                "<world name='first'/>\n\n\n<world name='w'><include><uri>file:///no/such/model</uri></include></world>"));

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.UriLookup, error.Code);
            Assert.Equal(4, error.LineNumber);
            Assert.Equal("/sdf/world[@name=\"w\"]", error.XmlPath);
        }

        // ---- SdfError -------------------------------------------------------------------------------------

        [Fact]
        public void SdfError_Defaults()
        {
            var error = new SdfError();

            Assert.Equal(ErrorCode.None, error.Code);
            Assert.False(error.HasError);
            Assert.False((bool)error);
            Assert.Equal(string.Empty, error.Message);
            Assert.Null(error.FilePath);
            Assert.Null(error.LineNumber);
            Assert.Null(error.XmlPath);
        }

        [Fact]
        public void SdfError_Constructors()
        {
            var plain = new SdfError(ErrorCode.FileRead, "m");
            Assert.True(plain.HasError);
            Assert.True((bool)plain);
            Assert.Equal("m", plain.Message);
            Assert.Null(plain.FilePath);
            Assert.Null(plain.LineNumber);

            var withFile = new SdfError(ErrorCode.FileRead, "m", "f.sdf");
            Assert.Equal("f.sdf", withFile.FilePath);
            Assert.Null(withFile.LineNumber);

            var withLine = new SdfError(ErrorCode.FileRead, "m", "f.sdf", 7);
            Assert.Equal("f.sdf", withLine.FilePath);
            Assert.Equal(7, withLine.LineNumber);
        }

        [Fact]
        public void SdfError_ToString_FollowsUpstreamsFormat()
        {
            // upstream: "Error Code <n>: [<xml path>:<file>:L<line>]: Msg: <message>"
            Assert.Equal("Error Code 0: Msg: ", new SdfError().ToString());
            Assert.Equal("Error Code 1: Msg: boom", new SdfError(ErrorCode.FileRead, "boom").ToString());
            Assert.Equal("Error Code 1: [:a.sdf]: Msg: boom", new SdfError(ErrorCode.FileRead, "boom", "a.sdf").ToString());
            Assert.Equal("Error Code 1: [:a.sdf:L12]: Msg: boom", new SdfError(ErrorCode.FileRead, "boom", "a.sdf", 12).ToString());

            var all = new SdfError(ErrorCode.ElementInvalid, "bad", "a.sdf", 3) { XmlPath = "/sdf/world[@name=\"w\"]" };
            Assert.Equal("Error Code 9: [/sdf/world[@name=\"w\"]:a.sdf:L3]: Msg: bad", all.ToString());

            var xmlOnly = new SdfError(ErrorCode.ElementMissing, "x") { XmlPath = "/sdf/model" };
            Assert.Equal("Error Code 8: [/sdf/model]: Msg: x", xmlOnly.ToString());

            var lineOnly = new SdfError(ErrorCode.ElementMissing, "x") { LineNumber = 5 };
            Assert.Equal("Error Code 8: [:L5]: Msg: x", lineOnly.ToString());
        }

        [Fact]
        public void SdfError_ToString_OfALoadedFile_NamesThePathAndTheLine()
        {
            var (_, errors) = new SdfParser().Parse(ParserSamples.Sdf("<model name='m'>\n<pose degrees='x'/></model>"));

            Assert.Equal(
                "Error Code 34: [/sdf/model[@name=\"m\"]/pose:<data-string>:L2]: " +
                "Msg: Invalid boolean value found for attribute //pose[@degrees].",
                Assert.Single(errors).ToString());
        }

        [Fact]
        public void ErrorCode_ValuesAreUpstreams()
        {
            // include/sdf/Error.hh, in declaration order
            Assert.Equal(0, (int)ErrorCode.None);
            Assert.Equal(1, (int)ErrorCode.FileRead);
            Assert.Equal(4, (int)ErrorCode.AttributeMissing);
            Assert.Equal(5, (int)ErrorCode.AttributeInvalid);
            Assert.Equal(8, (int)ErrorCode.ElementMissing);
            Assert.Equal(9, (int)ErrorCode.ElementInvalid);
            Assert.Equal(11, (int)ErrorCode.ElementIncorrectType);
            Assert.Equal(14, (int)ErrorCode.UriLookup);
            Assert.Equal(30, (int)ErrorCode.StringRead);
            Assert.Equal(34, (int)ErrorCode.ParameterError);
            Assert.Equal(37, (int)ErrorCode.Warning);
            Assert.Equal(39, (int)ErrorCode.ConversionError);
            Assert.Equal(40, (int)ErrorCode.ParsingError);
            Assert.Equal(42, (int)ErrorCode.XmlError);
        }
    }
}
