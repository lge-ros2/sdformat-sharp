// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Root.Load(path): files that are missing, unreadable, malformed or encoded in unusual ways, and the file path and
// line number every error of a file load carries.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class RootLoadTests
    {
        private const string WorldFile = "<?xml version='1.0'?>\n<sdf version='1.12'>\n  <world name='w'>\n    <model name='m'>\n      <link name='l'/>\n    </model>\n  </world>\n</sdf>\n";

        private static string Dom(Root root) => root.ToElement().ToString();

        // ---- Files that cannot be loaded ------------------------------------------------------------------

        [Fact]
        public void Load_MissingFile_ReportsFileReadErrors()
        {
            using var dir = new ParserTempDir();
            var path = Path.Combine(dir.Path, "missing.sdf");

            var root = new Root();
            var errors = root.Load(path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.Equal($"Error finding file [{path}].", errors[0].Message);
            Assert.Equal(ErrorCode.FileRead, errors[1].Code);
            Assert.Equal($"Unable to read file: [{path}]", errors[1].Message);
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.All(errors, e => Assert.Equal(1, e.LineNumber));
            Assert.Equal(0, root.WorldCount);
        }

        [Fact]
        public void Load_FileInAMissingDirectory_IsAFileReadError()
        {
            var root = new Root();
            var errors = root.Load("/this/directory/does/not/exist/a.sdf");

            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.Equal(ErrorCode.FileRead, errors[^1].Code);
        }

        [Fact]
        public void Load_EmptyPath_IsAFileReadError()
        {
            var errors = new Root().Load("");

            Assert.Equal(2, errors.Count);
            Assert.All(errors, e => Assert.Equal(ErrorCode.FileRead, e.Code));
        }

        [Fact]
        public void Load_DirectoryWithoutAModelConfig_ReportsWhatIsMissing()
        {
            using var dir = new ParserTempDir();

            var root = new Root();
            var errors = root.Load(dir.Path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.Equal($"Could not find model.config or manifest.xml in [{dir.Path}]", errors[0].Message);
            Assert.Equal($"Unable to read file: [{dir.Path}]", errors[1].Message);
            Assert.All(errors, e => Assert.Equal(dir.Path, e.FilePath));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   \n\t\n")]
        [InlineData("<?xml version='1.0'?>")]
        public void Load_EmptyFile_IsAFileReadError(string content)
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("empty.sdf", content);

            var root = new Root();
            var errors = root.Load(path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.StartsWith($"Error parsing XML in file [{path}]: ", errors[0].Message);
            Assert.Equal($"Unable to read file: [{path}]", errors[1].Message);
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.All(errors, e => Assert.True(e.LineNumber >= 1));
        }

        [Fact]
        public void Load_BinaryFile_IsAFileReadError()
        {
            using var dir = new ParserTempDir();
            var path = dir.WriteBytes("binary.sdf", new byte[] { 0x00, 0x01, 0xFF, 0xFE, 0x42, 0x13, 0x00 });

            var errors = new Root().Load(path);

            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
        }

        [Fact]
        public void Load_MalformedXml_ReportsTheLineAndThePath()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("bad.sdf", "<sdf version='1.12'>\n  <world name='w'>\n    <model name='m'>\n  </world>\n</sdf>\n");

            var root = new Root();
            var errors = root.Load(path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.StartsWith($"Error parsing XML in file [{path}]: ", errors[0].Message);
            Assert.Equal(path, errors[0].FilePath);
            Assert.Equal(4, errors[0].LineNumber);
            Assert.Equal(ErrorCode.FileRead, errors[1].Code);
            Assert.Equal($"Unable to read file: [{path}]", errors[1].Message);
            Assert.Equal(4, errors[1].LineNumber);
            Assert.Equal(0, root.WorldCount);
        }

        [Fact]
        public void Load_NonSdfXml_IsAParsingError()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("other.sdf", "<?xml version='1.0'?>\n<html><body>hi</body></html>\n");

            var errors = new Root().Load(path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.Equal("XML does not seem to be an SDFormat or an URDF file.", errors[0].Message);
            Assert.Equal(path, errors[0].FilePath);
            Assert.Equal(2, errors[0].LineNumber);
            Assert.Equal(ErrorCode.FileRead, errors[1].Code);
            Assert.Equal($"Unable to read file: [{path}]", errors[1].Message);
        }

        [Fact]
        public void Load_UrdfFile_IsReportedAsUnsupported()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("r.urdf", "<robot name='r'><link name='l'/></robot>");

            var root = new Root();
            var errors = root.Load(path);

            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.Contains("URDF is not supported", errors[0].Message);
            Assert.Equal(ErrorCode.FileRead, errors[^1].Code);
            Assert.Null(root.StandaloneModel);
        }

        [Fact]
        public void Load_SdfWithoutAVersion_IsNotLoaded()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("nover.sdf", "<sdf>\n<model name='m'><link name='l'/></model>\n</sdf>\n");

            var root = new Root();
            var errors = root.Load(path);

            Assert.Equal(ErrorCode.AttributeMissing, errors[0].Code);
            Assert.Equal(path, errors[0].FilePath);
            Assert.Equal(1, errors[0].LineNumber);
            Assert.Equal(ErrorCode.FileRead, errors[^1].Code);
            Assert.Null(root.StandaloneModel);
        }

        [Theory]
        [InlineData("1.0")]
        [InlineData("1.2")]
        [InlineData("2.0")]
        [InlineData("not-a-version")]
        public void Load_UnsupportedVersion_IsNotLoaded(string version)
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("old.sdf", ParserSamples.Sdf(ParserSamples.Model, version));

            var root = new Root();
            var errors = root.Load(path);

            Assert.Contains(errors, e => e.Code == ErrorCode.ConversionError);
            Assert.Contains(errors, e => e.Code == ErrorCode.AttributeInvalid);
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.All(errors, e => Assert.Equal(1, e.LineNumber));
            Assert.Null(root.StandaloneModel);
        }

        // ---- Files that load ------------------------------------------------------------------------------

        [Theory]
        [InlineData("a.sdf")]
        [InlineData("a.world")]
        [InlineData("a.xml")]
        [InlineData("noextension")]
        [InlineData("UPPER.SDF")]
        public void Load_ExtensionDoesNotMatter(string name)
        {
            using var dir = new ParserTempDir();
            var path = dir.Write(name, WorldFile);

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
            Assert.Equal("m", root.WorldByIndex(0)!.Models.Single().Name);
        }

        [Fact]
        public void Load_SdfAndWorldExtensions_GiveTheSameDom()
        {
            using var dir = new ParserTempDir();
            var sdf = new Root();
            var world = new Root();

            Assert.Empty(sdf.Load(dir.Write("a.sdf", WorldFile)));
            Assert.Empty(world.Load(dir.Write("a.world", WorldFile)));

            Assert.Equal(Dom(sdf), Dom(world));
        }

        [Fact]
        public void Load_RelativePath()
        {
            using var dir = new ParserTempDir();
            var full = dir.Write("rel.sdf", WorldFile);
            var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), full);
            Assert.False(Path.IsPathRooted(relative));

            var root = new Root();
            var errors = root.Load(relative);

            Assert.Empty(errors);
            Assert.Equal(1, root.WorldCount);
        }

        [Fact]
        public void Load_RelativePathWithDots()
        {
            using var dir = new ParserTempDir();
            dir.Write("sub/a.sdf", WorldFile);

            var errors = new Root().Load(Path.Combine(dir.Path, "sub", "..", "sub", ".", "a.sdf"));

            Assert.Empty(errors);
        }

        [Fact]
        public void Load_Utf8ByteOrderMark()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("bom.sdf", WorldFile, new UTF8Encoding(true));
            Assert.Equal(0xEF, File.ReadAllBytes(path)[0]);

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
        }

        [Theory]
        [InlineData("utf-16")]
        [InlineData("utf-16BE")]
        [InlineData("utf-32")]
        public void Load_WideEncodingsWithAByteOrderMark(string encodingName)
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("wide.sdf", WorldFile, Encoding.GetEncoding(encodingName));

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
        }

        [Fact]
        public void Load_EncodingDeclaredInTheXmlDeclaration()
        {
            using var dir = new ParserTempDir();
            var text = "<?xml version='1.0' encoding='ISO-8859-1'?>\n<sdf version='1.12'><model name='café'><link name='l'/></model></sdf>";
            var path = dir.WriteBytes("latin1.sdf", Encoding.GetEncoding("ISO-8859-1").GetBytes(text));

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("café", root.StandaloneModel!.Name);
        }

        [Fact]
        public void Load_CrLfLineEndings_CountOneLinePerBreak()
        {
            using var dir = new ParserTempDir();
            var xml = "<?xml version='1.0'?>\r\n<sdf version='1.12'>\r\n  <model name='m'>\r\n    <pose degrees='x'>0 0 0 0 0 0</pose>\r\n    <link name='l'/>\r\n  </model>\r\n</sdf>\r\n";
            var path = dir.Write("crlf.sdf", xml);

            var errors = new Root().Load(path);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ParameterError, error.Code);
            Assert.Equal(4, error.LineNumber);
            Assert.Equal(path, error.FilePath);
        }

        [Fact]
        public void Load_LfAndCrLf_ReportTheSameLines()
        {
            using var dir = new ParserTempDir();
            var lf = "<sdf version='1.12'>\n<model name='m'>\n<link name='l'/>\n<pose degrees='x'/>\n</model>\n</sdf>\n";
            var lfErrors = new Root().Load(dir.Write("lf.sdf", lf));
            var crlfErrors = new Root().Load(dir.Write("crlf.sdf", lf.Replace("\n", "\r\n")));

            Assert.Equal(lfErrors.Select(e => e.LineNumber), crlfErrors.Select(e => e.LineNumber));
            Assert.Equal(4, Assert.Single(lfErrors).LineNumber);
        }

        [Fact]
        public void Load_NonAsciiNames()
        {
            using var dir = new ParserTempDir();
            var xml = "<sdf version='1.12'><world name='월드_ü'><model name='로봇_é中'><link name='ä'/></model></world></sdf>";
            var path = dir.Write("월드_ü/로봇.sdf", xml);

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("월드_ü", root.WorldByIndex(0)!.Name);
            Assert.Equal("로봇_é中", root.WorldByIndex(0)!.Models.Single().Name);
            Assert.True(root.WorldNameExists("월드_ü"));
        }

        [Fact]
        public void Load_NonAsciiPath_IsReportedVerbatimInErrors()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("한글_ü/bad.sdf", "<sdf version='1.12'>\n<model name='m'>\n</sdf>");

            var errors = new Root().Load(path);

            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.Contains(path, errors[0].Message);
        }

        [Fact]
        public void Load_XmlDeclarationCommentsAndProcessingInstructions()
        {
            using var dir = new ParserTempDir();
            var xml = "<?xml version='1.0' encoding='UTF-8'?>\n<!-- c -->\n<?pi data?>\n<sdf version='1.12'><!-- c --><model name='m'><link name='l'/></model></sdf>\n<!-- after -->\n";

            var root = new Root();
            var errors = root.Load(dir.Write("decl.sdf", xml));

            Assert.Empty(errors);
            Assert.Equal("m", root.StandaloneModel!.Name);
        }

        [Fact]
        public void Load_FileWhileAnotherHandleHasItOpen()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("shared.sdf", WorldFile);
            using var other = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            var errors = new Root().Load(path);

            Assert.Empty(errors);
        }

        [Fact]
        public void Load_WithAConfig_GivesTheSameResultAsWithout()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("cfg.sdf", WorldFile);
            var plain = new Root();
            var configured = new Root();

            Assert.Empty(plain.Load(path));
            Assert.Empty(configured.Load(path, new ParserConfig { WarningsPolicy = EnforcementPolicy.Err }));

            Assert.Equal(Dom(plain), Dom(configured));
        }

        [Fact]
        public void Load_OldVersionFile_IsConvertedAndKeepsItsDeclaredVersion()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("v16.sdf", ParserSamples.Sdf("<model name='m'><link name='l'/></model>", "1.6"));

            var root = new Root();
            var errors = root.Load(path);

            Assert.Empty(errors);
            Assert.Equal("1.12", root.Version);
            Assert.Equal("1.6", root.Element!.OriginalVersion);
        }

        // ---- Directories ----------------------------------------------------------------------------------

        [Fact]
        public void Load_DirectoryWithAModelConfig_LoadsTheModelFileItNames()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", "<?xml version='1.0'?>\n<model><name>cfg</name><sdf version='1.12'>my_model.sdf</sdf></model>");
            var modelFile = dir.Write("my_model.sdf", ParserSamples.ModelSdf);

            var root = new Root();
            var errors = root.Load(dir.Path);

            Assert.Empty(errors);
            Assert.Equal("m", root.StandaloneModel!.Name);
            Assert.Equal(modelFile, root.Element!.FilePath);
        }

        [Fact]
        public void Load_DirectoryWithAModelConfig_PicksTheNewestSupportedVersion()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config",
                "<model><name>cfg</name><sdf version='1.5'>old.sdf</sdf><sdf version='1.12'>new.sdf</sdf><sdf version='9.9'>future.sdf</sdf></model>");
            dir.Write("old.sdf", ParserSamples.Sdf("<model name='old'><link name='l'/></model>", "1.5"));
            dir.Write("new.sdf", ParserSamples.Sdf("<model name='new'><link name='l'/></model>"));
            dir.Write("future.sdf", ParserSamples.Sdf("<model name='future'><link name='l'/></model>"));

            var root = new Root();
            var errors = root.Load(dir.Path);

            Assert.Equal("new", root.StandaloneModel!.Name);
            var warning = Assert.Single(errors);
            Assert.Equal(ErrorCode.Warning, warning.Code);
            Assert.Equal("Ignoring version 9.9 for model cfg because is newer than this sdf parser (version 1.12)", warning.Message);
            Assert.Equal(Path.Combine(dir.Path, "model.config"), warning.FilePath);
        }

        [Fact]
        public void Load_DirectoryWithTheDeprecatedManifest_WarnsAndLoads()
        {
            using var dir = new ParserTempDir();
            dir.Write("manifest.xml", "<model><name>cfg</name><sdf version='1.12'>m.sdf</sdf></model>");
            dir.Write("m.sdf", ParserSamples.ModelSdf);

            var root = new Root();
            var errors = root.Load(dir.Path);

            var warning = Assert.Single(errors);
            Assert.Equal(ErrorCode.Warning, warning.Code);
            Assert.Contains("manifest.xml for a model is deprecated", warning.Message);
            Assert.Equal("m", root.StandaloneModel!.Name);
        }

        [Fact]
        public void Load_DirectoryWithAConfigWithoutVersion_WarnsAndUsesTheFirstSdfTag()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", "<model><name>cfg</name><sdf>m.sdf</sdf></model>");
            dir.Write("m.sdf", ParserSamples.ModelSdf);

            var root = new Root();
            var errors = root.Load(dir.Path);

            var warning = Assert.Single(errors);
            Assert.Equal(ErrorCode.Warning, warning.Code);
            Assert.Contains("Can not find the XML attribute 'version'", warning.Message);
            Assert.Equal("m", root.StandaloneModel!.Name);
        }

        [Theory]
        [InlineData("<model><name>cfg</name></model>", "Failure to detect an sdf tag in the model config file for model: cfg")]
        [InlineData("<model><name>cfg</name><sdf version='1.12'></sdf></model>", "Failure to detect an sdf tag in the model config file for model: cfg")]
        [InlineData("<other/>", "No <model> element in configFile[")]
        public void Load_DirectoryWithAnUnusableConfig_IsAParsingError(string config, string message)
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", config);

            var errors = new Root().Load(dir.Path);

            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.Contains(message, errors[0].Message);
            Assert.Equal(Path.Combine(dir.Path, "model.config"), errors[0].FilePath);
            Assert.Equal(ErrorCode.FileRead, errors[^1].Code);
        }

        [Fact]
        public void Load_DirectoryWithAMalformedConfig_IsAParsingError()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", "<model>\n<name>cfg</name>\n");

            var errors = new Root().Load(dir.Path);

            Assert.Equal(ErrorCode.ParsingError, errors[0].Code);
            Assert.StartsWith("Error parsing XML in file [", errors[0].Message);
            Assert.Equal(3, errors[0].LineNumber);
        }

        [Fact]
        public void Load_DirectoryWhoseModelFileIsMissing_IsAFileReadError()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", "<model><name>cfg</name><sdf version='1.12'>gone.sdf</sdf></model>");

            var errors = new Root().Load(dir.Path);

            Assert.Equal(ErrorCode.FileRead, errors[0].Code);
            Assert.Equal(ErrorCode.FileRead, errors[^1].Code);
        }

        // ---- Errors carry the file path and the line ------------------------------------------------------

        [Fact]
        public void Load_EveryErrorHasThePathAndALine()
        {
            using var dir = new ParserTempDir();
            var xml =
                "<?xml version='1.0'?>\n" +                                                                 // 1
                "<sdf version='1.9'>\n" +                                                                   // 2
                "  <world name='w'>\n" +                                                                    // 3
                "    <include><uri>file:///no/such/model</uri></include>\n" +                               // 4
                "    <model name='m'>\n" +                                                                  // 5
                "      <pose rotation_format='bogus'>0 0 0 0 0 0</pose>\n" +                                // 6
                "      <link name='l'/>\n" +                                                                // 7
                "    </model>\n" +                                                                          // 8
                "  </world>\n" +                                                                            // 9
                "  <world name='w'/>\n" +                                                                   // 10
                "  <model name='a'><link name='l'/></model>\n" +                                            // 11
                "  <model name='b'><link name='l'/></model>\n" +                                            // 12
                "  <light name='x' type='point'/>\n" +                                                      // 13
                "</sdf>\n";
            var path = dir.Write("many.sdf", xml);

            var root = new Root();
            var errors = root.Load(path);

            Assert.Contains(errors, e => e.Code == ErrorCode.ParameterError);
            Assert.Contains(errors, e => e.Code == ErrorCode.UriLookup);
            Assert.Contains(errors, e => e.Code == ErrorCode.DuplicateName);
            Assert.Contains(errors, e => e.Code == ErrorCode.ElementIncorrectType);
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.All(errors, e => Assert.True(e.LineNumber >= 1, e.ToString()));

            // The ones the parser found point at the element itself, ...
            Assert.Equal(6, errors.Single(e => e.Code == ErrorCode.ParameterError).LineNumber);
            Assert.Equal(10, errors.Single(e => e.Code == ErrorCode.DuplicateName).LineNumber);
            // ... the ones of the DOM at the top-level element they came from.
            Assert.Equal(3, errors.Single(e => e.Code == ErrorCode.UriLookup).LineNumber);
            Assert.Equal(new[] { 11, 13 }, errors.Where(e => e.Code == ErrorCode.ElementIncorrectType).Select(e => e.LineNumber!.Value));
        }

        [Fact]
        public void Load_ErrorsFoundByTheParser_AreAnnotatedWithTheFile()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("poses.sdf",
                "<sdf version='1.12'>\n<model name='m'>\n<pose degrees='yes please'/>\n<link name='l'>\n<pose rotation_format='quat_xyzw'>1 2</pose>\n</link>\n</model>\n</sdf>\n");

            var errors = new Root().Load(path);

            Assert.Equal(2, errors.Count);
            Assert.Equal(new[] { 3, 5 }, errors.Select(e => e.LineNumber!.Value));
            Assert.All(errors, e => Assert.Equal(ErrorCode.ParameterError, e.Code));
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
            Assert.Equal("/sdf/model[@name=\"m\"]/pose", errors[0].XmlPath);
            Assert.Equal("/sdf/model[@name=\"m\"]/link[@name=\"l\"]/pose", errors[1].XmlPath);
            Assert.Equal(
                $"Error Code 34: [/sdf/model[@name=\"m\"]/pose:{path}:L3]: Msg: " + errors[0].Message,
                errors[0].ToString());
        }

        [Fact]
        public void Load_ConversionErrors_AreAnnotatedWithTheFile()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("v10.sdf", "\n\n<sdf version='1.0'>\n<model name='m'><link name='l'/></model>\n</sdf>\n");

            var errors = new Root().Load(path);

            var conversion = Assert.Single(errors, e => e.Code == ErrorCode.ConversionError);
            Assert.Equal(path, conversion.FilePath);
            Assert.Equal(3, conversion.LineNumber);
            Assert.Equal("/sdf", conversion.XmlPath);
        }

        [Fact]
        public void Load_ParseFileAndRootLoad_AgreeOnTheErrors()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("agree.sdf", "<sdf version='1.12'>\n<model name='m'>\n<pose degrees='x'/><link name='l'/></model>\n</sdf>");

            var (_, parseErrors) = new SdfParser().ParseFile(path);
            var loadErrors = new Root().Load(path);

            Assert.Equal(parseErrors.Select(e => e.ToString()), loadErrors.Select(e => e.ToString()));
        }

        // ---- Load versus LoadSdfString --------------------------------------------------------------------

        public static IEnumerable<object[]> Documents() => new[]
        {
            new object[] { WorldFile },
            new object[] { ParserSamples.Sdf("<model name='m'><link name='l'/></model><light name='x' type='point'/>") },
            new object[] { ParserSamples.Sdf("<world name='w'/><world name='w'/>") },
            new object[] { ParserSamples.Sdf("<model name='m'>\n<pose degrees='x'/><link name='l'/></model>") },
            new object[] { ParserSamples.Sdf("<world name='w'><include><uri>file:///no/such/model</uri></include></world>") },
            new object[] { ParserSamples.Sdf("<model name='m'><pose degrees='true' >90 0 0 90 0 0</pose><link name='l'/></model>") },
            new object[] { ParserSamples.Sdf("<model name='m'><link name='l'/></model>", "1.6") },
            new object[] { ParserSamples.Sdf("<model name='m'><link name='l'/></model>", "1.1") },
            new object[] { "<sdf>\n</sdf>" },
            new object[] { "<model name='m'/>" },
            new object[] { "<sdf version='1.12'>\n<world name='w'>\n" },
        };

        [Theory]
        [MemberData(nameof(Documents))]
        public void Load_AndLoadSdfString_GiveTheSameDomAndTheSameErrors(string xml)
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("same.sdf", xml);

            var fromFile = new Root();
            var fileErrors = fromFile.Load(path);
            var fromString = new Root();
            var stringErrors = fromString.LoadSdfString(xml);

            Assert.Equal(Dom(fromFile), Dom(fromString));
            Assert.Equal(fromFile.WorldCount, fromString.WorldCount);
            Assert.Equal(fromFile.Version, fromString.Version);

            // The text of the failure summary differs by design ("Unable to read file: [path]" versus "Unable
            // to read SDF string: ..."), as upstream.
            bool IsSummary(SdfError e) => e.Message.StartsWith("Unable to read ");
            var fileMain = fileErrors.Where(e => !IsSummary(e)).ToList();
            var stringMain = stringErrors.Where(e => !IsSummary(e)).ToList();
            Assert.Equal(fileMain.Count, stringMain.Count);
            // Reading a file fails with FileRead, reading a string with StringRead.
            ErrorCode Same(ErrorCode c) => c == ErrorCode.StringRead ? ErrorCode.FileRead : c;
            for (int i = 0; i < fileMain.Count; i++)
            {
                Assert.Equal(Same(fileMain[i].Code), Same(stringMain[i].Code));
                Assert.Equal(fileMain[i].LineNumber, stringMain[i].LineNumber);
                Assert.Equal(fileMain[i].XmlPath, stringMain[i].XmlPath);
                if (fileMain[i].Code != ErrorCode.FileRead)
                {
                    Assert.Equal(
                        fileMain[i].Message.Replace(path, "<source>").Replace("URDF file.", "URDF source."),
                        stringMain[i].Message.Replace(SdfParser.StringSource, "<source>").Replace("URDF string.", "URDF source."));
                }
                Assert.Equal(path, fileMain[i].FilePath);
                Assert.Equal(SdfParser.StringSource, stringMain[i].FilePath);
            }

            Assert.Equal(fileErrors.Count, stringErrors.Count);
            Assert.Equal(fileErrors.Select(e => Same(e.Code)), stringErrors.Select(e => Same(e.Code)));
        }

        // ---- Loading more than once -----------------------------------------------------------------------

        [Fact]
        public void Load_SameFileTwice_AppendsTheWorldAndReportsTheDuplicate()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("twice.sdf", WorldFile);
            var root = new Root();

            Assert.Empty(root.Load(path));
            var errors = root.Load(path);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.DuplicateName, error.Code);
            Assert.Equal(path, error.FilePath);
            Assert.Equal(3, error.LineNumber);
            Assert.Equal(2, root.WorldCount);
        }

        [Fact]
        public void Load_DifferentWorldsOneAfterTheOther_AppendsThem()
        {
            using var dir = new ParserTempDir();
            var root = new Root();

            Assert.Empty(root.Load(dir.Write("a.sdf", ParserSamples.WorldSdf("a"))));
            Assert.Empty(root.Load(dir.Write("b.sdf", ParserSamples.WorldSdf("b"))));

            Assert.Equal(new[] { "a", "b" }, root.Worlds.Select(w => w.Name));
            Assert.Same(root.WorldByIndex(1), root.WorldByName("b"));
        }

        [Fact]
        public void Load_StandaloneModelTwice_ReplacesTheFirst()
        {
            var root = new Root();

            Assert.Empty(root.LoadSdfString(ParserSamples.Sdf("<model name='first'><link name='l'/></model>")));
            Assert.Empty(root.LoadSdfString(ParserSamples.Sdf("<model name='second'><link name='l'/></model>")));

            Assert.Equal("second", root.StandaloneModel!.Name);
        }

        [Fact]
        public void Load_AFailedLoad_LeavesWhatWasLoadedBefore()
        {
            using var dir = new ParserTempDir();
            var root = new Root();
            Assert.Empty(root.Load(dir.Write("ok.sdf", WorldFile)));

            var errors = root.Load(dir.Write("bad.sdf", "<sdf"));

            Assert.NotEmpty(errors);
            Assert.Equal(1, root.WorldCount);
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
        }

        [Fact]
        public void Load_ModelFileAfterALight_ReplacesIt()
        {
            var root = new Root();
            Assert.Empty(root.LoadSdfString(ParserSamples.Sdf("<light name='x' type='point'/>")));
            Assert.Empty(root.LoadSdfString(ParserSamples.ModelSdf));

            Assert.NotNull(root.StandaloneModel);
            Assert.Null(root.StandaloneLight);
        }

        // ---- Root helpers ---------------------------------------------------------------------------------

        [Fact]
        public void Clone_IsADeepCopy()
        {
            var root = new Root();
            Assert.Empty(root.LoadSdfString(ParserSamples.Sdf("<world name='a'><model name='m'><link name='l'/></model></world><world name='b'/>")));

            var clone = root.Clone();

            Assert.Equal(Dom(root), Dom(clone));
            Assert.Equal(root.Version, clone.Version);
            Assert.NotSame(root.WorldByIndex(0), clone.WorldByIndex(0));
            clone.WorldByIndex(0)!.Name = "renamed";
            clone.ClearWorlds();
            Assert.Equal("a", root.WorldByIndex(0)!.Name);
            Assert.Equal(2, root.WorldCount);
        }

        [Fact]
        public void Clone_OfAStandaloneModel_AndOfAnEmptyRoot()
        {
            var root = new Root();
            Assert.Empty(root.LoadSdfString(ParserSamples.ModelSdf));

            var clone = root.Clone();
            Assert.Equal("m", clone.StandaloneModel!.Name);
            Assert.NotSame(root.StandaloneModel, clone.StandaloneModel);

            var empty = new Root().Clone();
            Assert.Equal(0, empty.WorldCount);
            Assert.Null(empty.Element);
            Assert.Null(empty.StandaloneModel);
        }

        [Fact]
        public void LoadFromElement_OfAParsedFile_NamesTheFileInTheErrors()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("tree.sdf", "<sdf version='1.12'>\n<model name='m'>\n<link name='l'/>\n</model>\n<model name='n'><link name='l'/></model>\n</sdf>");
            var (tree, parseErrors) = new SdfParser().ParseFile(path);
            Assert.Empty(parseErrors);

            var root = new Root();
            var errors = root.LoadFromElement(tree!);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ElementIncorrectType, error.Code);
            Assert.Equal(path, error.FilePath);
            Assert.Equal(2, error.LineNumber);
        }

        [Fact]
        public void LoadFromElement_OfATreeBuiltInCode_HasNoSourceToName()
        {
            var tree = new Element { Name = "sdf" };
            tree.AddAttribute("version", "string", "1.12", true);
            var model = tree.AddElement("model");
            model.AddAttribute("name", "string", "m", true);
            model.AddElement("link").AddAttribute("name", "string", "l", true);
            var second = tree.AddElement("model");
            second.AddAttribute("name", "string", "n", true);
            second.AddElement("link").AddAttribute("name", "string", "l", true);

            var errors = new Root().LoadFromElement(tree);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ElementIncorrectType, error.Code);
            Assert.Null(error.FilePath);
        }

        [Fact]
        public void AddWorld_RejectsADuplicateName()
        {
            var root = new Root();
            Assert.Empty(root.AddWorld(new World { Name = "w" }));

            var errors = root.AddWorld(new World { Name = "w" });

            Assert.Equal(ErrorCode.DuplicateName, Assert.Single(errors).Code);
            Assert.Equal(1, root.WorldCount);
            Assert.Null(root.WorldByIndex(1));
            Assert.Null(root.WorldByIndex(-1));
            Assert.Null(root.WorldByName("x"));
        }

        [Fact]
        public void ClearActorLightModel_ClearsTheStandaloneElements()
        {
            var root = new Root { StandaloneModel = new Model(), StandaloneLight = new Light(), StandaloneActor = new Actor() };

            root.ClearActorLightModel();

            Assert.Null(root.StandaloneModel);
            Assert.Null(root.StandaloneLight);
            Assert.Null(root.StandaloneActor);
        }

        // ---- WorldNamesFromFile ---------------------------------------------------------------------------

        [Fact]
        public void WorldNamesFromFile_ListsTheWorlds()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("worlds.sdf", ParserSamples.Sdf("<world name='a'/><world name='b'/><model name='m'><link name='l'/></model>"));

            var errors = Root.WorldNamesFromFile(path, out var names);

            Assert.Empty(errors);
            Assert.Equal(new[] { "a", "b" }, names);
        }

        [Fact]
        public void WorldNamesFromFile_FileWithoutWorlds_IsAnElementInvalidError()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("model.sdf", ParserSamples.ModelSdf);

            var errors = Root.WorldNamesFromFile(path, out var names);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ElementInvalid, error.Code);
            Assert.Equal("Failed to read the world tag.", error.Message);
            Assert.Equal(path, error.FilePath);
            Assert.Empty(names);
        }

        [Fact]
        public void WorldNamesFromFile_DoesNotBuildTheDom()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("worlds.sdf", ParserSamples.Sdf("<world name='a'><include><uri>file:///no/such/model</uri></include></world>"));

            Assert.Empty(Root.WorldNamesFromFile(path, out var names));
            Assert.Equal(new[] { "a" }, names);
        }

        [Fact]
        public void WorldNamesFromFile_MissingAndMalformedFiles_AreFileReadErrors()
        {
            using var dir = new ParserTempDir();
            var missing = Path.Combine(dir.Path, "nope.sdf");
            var errors = Root.WorldNamesFromFile(missing, out var names);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FileRead, error.Code);
            Assert.StartsWith($"Unable to load file[{missing}]:", error.Message);
            Assert.Empty(names);

            var bad = dir.Write("bad.sdf", "<sdf version='1.12'>\n<world>");
            errors = Root.WorldNamesFromFile(bad, out names);
            Assert.Equal(ErrorCode.FileRead, Assert.Single(errors).Code);
            Assert.Equal(bad, errors[0].FilePath);
        }

        [Fact]
        public void ToElement_DeclaresTheLatestVersion()
        {
            var root = new Root();
            Assert.Empty(root.LoadSdfString(ParserSamples.Sdf(ParserSamples.Model, "1.5")));

            Assert.Equal("1.12", root.ToElement().GetAttribute("version")!.GetAsString());
        }
    }
}
