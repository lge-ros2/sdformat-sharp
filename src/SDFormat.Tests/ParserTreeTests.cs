// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The element tree the parser builds (SdfParser.Parse / ParseFile): names, attributes, text, lines, paths.

using System.IO;
using System.Linq;
using System.Text;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class ParserTreeTests
    {
        private static Element Parse(string xml)
        {
            var (root, errors) = new SdfParser().Parse(xml);
            Assert.Empty(errors);
            return root!;
        }

        [Fact]
        public void Elements_KnowTheirLine()
        {
            var root = Parse("<sdf version='1.12'>\n<world name='w'>\n\n<model name='m'\n   static='true'>\n<link name='l'/>\n</model>\n</world>\n</sdf>");

            Assert.Equal(1, root.LineNumber);
            var world = root.FindElement("world")!;
            Assert.Equal(2, world.LineNumber);
            var model = world.FindElement("model")!;
            Assert.Equal(4, model.LineNumber);
            Assert.Equal(6, model.FindElement("link")!.LineNumber);
        }

        [Fact]
        public void Elements_HaveUpstreamsXmlPath()
        {
            var root = Parse("<sdf version='1.12'><world name='w'><model name='m'><link name='l'/><link name='l2'/></model><gravity>0 0 -9.8</gravity></world></sdf>");

            Assert.Equal("/sdf", root.XmlPath);
            var world = root.FindElement("world")!;
            Assert.Equal("/sdf/world[@name=\"w\"]", world.XmlPath);
            Assert.Equal("/sdf/world[@name=\"w\"]/gravity", world.FindElement("gravity")!.XmlPath);
            var model = world.FindElement("model")!;
            Assert.Equal("/sdf/world[@name=\"w\"]/model[@name=\"m\"]", model.XmlPath);
            Assert.Equal("/sdf/world[@name=\"w\"]/model[@name=\"m\"]/link[@name=\"l2\"]", model.Children.Last().XmlPath);
        }

        [Fact]
        public void Parse_LeavesTheFilePathOfTheElementsEmpty()
        {
            var root = Parse(ParserSamples.ModelSdf);

            Assert.Equal(string.Empty, root.FilePath);
            Assert.Equal(string.Empty, root.FindElement("model")!.FilePath);
        }

        [Fact]
        public void ParseFile_AnnotatesEveryElementWithThePath()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("a.sdf", "<sdf version='1.12'>\n<world name='w'><model name='m'><link name='l'/></model></world>\n</sdf>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.Empty(errors);
            void Check(Element e)
            {
                Assert.Equal(path, e.FilePath);
                foreach (var child in e.Children)
                    Check(child);
            }
            Check(root!);
            Assert.Equal(2, root!.FindElement("world")!.LineNumber);
        }

        [Fact]
        public void Attributes_AreKeptInOrderAsStrings()
        {
            var root = Parse("<sdf version='1.12'><model name='m' static=\"true\" z='3'/></sdf>");
            var model = root.FindElement("model")!;

            Assert.Equal(new[] { "name", "static", "z" }, model.Attributes.Select(a => a.Key));
            Assert.Equal("true", model.GetAttribute("static")!.GetAsString());
            Assert.Equal("3", model.GetAttribute("z")!.GetAsString());
        }

        [Fact]
        public void DefaultNamespaceDeclaration_IsNotAnAttribute()
        {
            var root = Parse("<sdf xmlns='urn:x' version='1.12'><model name='m'/></sdf>");

            Assert.False(root.HasAttribute("xmlns"));
            Assert.True(root.HasAttribute("version"));
        }

        [Fact]
        public void PrefixedNames_KeepTheirPrefix()
        {
            var root = Parse("<sdf xmlns:ns='urn:ns' version='1.12'><model name='m'><ns:tag ns:attr='1'/></model></sdf>");

            Assert.Equal("urn:ns", root.GetAttribute("xmlns:ns")!.GetAsString());
            var tag = root.FindElement("model")!.FindElement("ns:tag")!;
            Assert.Equal("1", tag.GetAttribute("ns:attr")!.GetAsString());
            Assert.Equal("/sdf/model[@name=\"m\"]/ns:tag", tag.XmlPath);
        }

        [Fact]
        public void Text_IsTrimmedAndKeptInTheValue()
        {
            var root = Parse("<sdf version='1.12'><a>  1 2 3  </a><b>\n  multi\n  line\n</b><c>   </c><d></d><e/></sdf>");

            Assert.Equal("1 2 3", root.FindElement("a")!.Value!.GetAsString());
            Assert.Equal("multi\n  line", root.FindElement("b")!.Value!.GetAsString().Replace("\r", ""));
            Assert.Null(root.FindElement("c")!.Value);
            Assert.Null(root.FindElement("d")!.Value);
            Assert.Null(root.FindElement("e")!.Value);
            Assert.Null(root.Value);
        }

        [Fact]
        public void Text_OfCdataAndEntities()
        {
            var root = Parse("<sdf version='1.12'><a><![CDATA[ <x> & y ]]></a><b>1 &lt; 2 &amp;&amp; &quot;q&quot; &apos;a&apos; &#x41;&#66;</b></sdf>");

            Assert.Equal("<x> & y", root.FindElement("a")!.Value!.GetAsString());
            Assert.Equal("1 < 2 && \"q\" 'a' AB", root.FindElement("b")!.Value!.GetAsString());
        }

        [Fact]
        public void Text_OfAnElementWithChildren_IsOnlyItsOwn()
        {
            var root = Parse("<sdf version='1.12'><a>before<b>inner</b>after</a></sdf>");
            var a = root.FindElement("a")!;

            Assert.Equal("beforeafter", a.Value!.GetAsString());
            Assert.Equal("inner", a.FindElement("b")!.Value!.GetAsString());
        }

        [Fact]
        public void CommentsProcessingInstructionsAndDoctype_AreSkipped()
        {
            var root = Parse("<?xml version='1.0'?>\n<!DOCTYPE sdf>\n<!-- a --><?pi x?>\n<sdf version='1.12'><!-- b --><a>1<!-- c -->2</a></sdf>\n<!-- d -->");

            Assert.Single(root.Children);
            Assert.Equal("12", root.FindElement("a")!.Value!.GetAsString());
        }

        [Fact]
        public void DoctypeWithAnInternalSubset_IsIgnored()
        {
            var root = Parse("<!DOCTYPE sdf [ <!ENTITY e 'text'> ]>\n<sdf version='1.12'><a>x</a></sdf>");

            Assert.Equal("x", root.FindElement("a")!.Value!.GetAsString());
        }

        [Fact]
        public void ChildrenKeepTheirDocumentOrder_AndRepeat()
        {
            var root = Parse("<sdf version='1.12'><a/><b/><a/><c/><a/></sdf>");

            Assert.Equal(new[] { "a", "b", "a", "c", "a" }, root.Children.Select(c => c.Name));
            Assert.Same(root, root.Children[0].Parent);
        }

        [Fact]
        public void DeepNesting_IsParsed()
        {
            var sb = new StringBuilder("<sdf version='1.12'>");
            const int depth = 300;
            for (int i = 0; i < depth; i++) sb.Append("<n>");
            sb.Append("leaf");
            for (int i = 0; i < depth; i++) sb.Append("</n>");
            sb.Append("</sdf>");

            var element = Parse(sb.ToString());
            for (int i = 0; i < depth; i++)
                element = element.FindElement("n")!;

            Assert.Equal("leaf", element.Value!.GetAsString());
        }

        [Fact]
        public void ElementNamesAreCaseSensitive()
        {
            var root = Parse("<sdf version='1.12'><Model/><model/></sdf>");

            Assert.Equal(new[] { "Model", "model" }, root.Children.Select(c => c.Name));
        }

        // ---- ParseFile ------------------------------------------------------------------------------------

        [Fact]
        public void ParseFile_MissingFile_ReportsWhereItLooked()
        {
            var (root, errors) = new SdfParser().ParseFile("/no/such/dir/a.sdf");

            Assert.Null(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FileRead, error.Code);
            Assert.Equal("Error finding file [/no/such/dir/a.sdf].", error.Message);
            Assert.Equal("/no/such/dir/a.sdf", error.FilePath);
            Assert.Equal(1, error.LineNumber);
        }

        [Fact]
        public void ParseFile_MalformedFile_ReportsTheLine()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("a.sdf", "<sdf version='1.12'>\n\n<model></sdf>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.Null(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FileRead, error.Code);
            Assert.Equal(path, error.FilePath);
            Assert.Equal(3, error.LineNumber);
        }

        [Fact]
        public void ParseFile_AnyWellFormedRoot_IsReturned()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("a.xml", "<other><x/></other>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.Empty(errors);
            Assert.Equal("other", root!.Name);
        }

        [Fact]
        public void ParseFile_SdfWithoutAVersion_ReportsItWithThePath()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("a.sdf", "\n<sdf><model name='m'/></sdf>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.NotNull(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.AttributeMissing, error.Code);
            Assert.Equal(path, error.FilePath);
            Assert.Equal(2, error.LineNumber);
        }

        [Fact]
        public void ParseFile_Directory_ResolvesTheModelFile()
        {
            using var dir = new ParserTempDir();
            dir.Write("model.config", "<model><name>x</name><sdf version='1.12'>sub/m.sdf</sdf></model>");
            var modelFile = dir.Write("sub/m.sdf", ParserSamples.ModelSdf);

            var (root, errors) = new SdfParser().ParseFile(dir.Path);

            Assert.Empty(errors);
            Assert.Equal(modelFile, root!.FilePath);
        }

        [Fact]
        public void ParseFile_DirectoryWithoutAConfig_IsAFileReadError()
        {
            using var dir = new ParserTempDir();

            var (root, errors) = new SdfParser().ParseFile(dir.Path);

            Assert.Null(root);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FileRead, error.Code);
            Assert.Contains("model.config", error.Message);
        }

        [Fact]
        public void ParseFile_ErrorsOfEveryKind_HaveThePathAndALine()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("v.sdf", "<sdf version='1.1'>\n<model name='m'>\n<pose degrees='q'/></model></sdf>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.NotNull(root);
            Assert.Equal(2, errors.Count);
            Assert.Equal(new[] { ErrorCode.ConversionError, ErrorCode.ParameterError }, errors.Select(e => e.Code));
            Assert.Equal(new[] { 1, 3 }, errors.Select(e => e.LineNumber!.Value));
            Assert.All(errors, e => Assert.Equal(path, e.FilePath));
        }

        // ---- Poses (the attributes themselves are covered by PoseAttributeTests) --------------------------

        [Fact]
        public void PoseAttributes_AreAppliedWhileParsing_ForFilesToo()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("p.sdf", "<sdf version='1.12'><model name='m'><pose degrees='true'>0 0 0 180 0 0</pose></model></sdf>");

            var (root, errors) = new SdfParser().ParseFile(path);

            Assert.Empty(errors);
            var pose = root!.FindElement("model")!.FindElement("pose")!;
            Assert.False(pose.HasAttribute("degrees"));
            Assert.Equal("0 0 0 3.141592653589793 0 0", pose.Value!.GetAsString());
        }

        [Fact]
        public void PoseNormalization_IsRepeatable_WhenAParsedTreeIsLoaded()
        {
            var (root, errors) = new SdfParser().Parse(ParserSamples.Sdf("<model name='m'><pose degrees='true'>0 0 0 90 0 0</pose><link name='l'/></model>"));
            Assert.Empty(errors);

            var loaded = new Root();
            Assert.Empty(loaded.LoadFromElement(root!));
            Assert.Equal(System.Math.PI / 2, loaded.StandaloneModel!.RawPose.Euler.X, 12);
        }

        [Fact]
        public void PosesInsidePlugins_AreNotValidated()
        {
            var (_, errors) = new SdfParser().Parse(ParserSamples.Sdf(
                "<model name='m'><plugin name='p' filename='f'><pose degrees='nonsense'>1</pose></plugin></model>"));

            Assert.Empty(errors);
        }
    }
}
