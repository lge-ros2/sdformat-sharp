// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// SdfDocument: the document holder (SDF.hh in upstream).

using System;
using System.Collections.Generic;
using System.IO;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class SdfDocumentTests
    {
        [Fact]
        public void NewDocument_IsEmpty()
        {
            var doc = new SdfDocument();

            Assert.Null(doc.RootElement);
            Assert.Equal(string.Empty, doc.FilePath);
            Assert.Equal(SdfDocument.DefaultVersion, doc.OriginalVersion);
            Assert.Equal(string.Empty, doc.ToXmlString());
            Assert.Equal(string.Empty, doc.ToString());
        }

        [Fact]
        public void DefaultVersion_IsTheLatestSpecVersion()
        {
            Assert.Equal("1.12", SdfDocument.DefaultVersion);
            Assert.Equal(SdfDocument.DefaultVersion, SdfDocument.Version);
        }

        [Fact]
        public void Version_CanBeSetAndRestored()
        {
            var before = SdfDocument.Version;
            try
            {
                SdfDocument.Version = "0.2.3";
                Assert.Equal("0.2.3", SdfDocument.Version);
                Assert.Equal("0.2.3", SdfDocument.WrapInRoot(new Element { Name = "model" }).GetAttribute("version")!.GetAsString());
            }
            finally
            {
                SdfDocument.Version = before;
            }
            Assert.Equal(before, SdfDocument.Version);
            Assert.Throws<ArgumentNullException>(() => SdfDocument.Version = null!);
        }

        [Fact]
        public void SetFromString_ParsesAndKeepsTheOriginalVersion()
        {
            var doc = new SdfDocument();

            doc.SetFromString(ParserSamples.Sdf(ParserSamples.Model, "1.6"));

            Assert.Equal("sdf", doc.RootElement!.Name);
            Assert.Equal("1.6", doc.OriginalVersion);
            // The tree itself is at the latest version.
            Assert.Equal("1.12", doc.RootElement.GetAttribute("version")!.GetAsString());
            Assert.Equal(string.Empty, doc.FilePath);
        }

        [Fact]
        public void SetFromString_OfTheLatestVersion()
        {
            var doc = new SdfDocument();

            doc.SetFromString(ParserSamples.ModelSdf);

            Assert.Equal("1.12", doc.OriginalVersion);
        }

        [Fact]
        public void SetFromString_Malformed_LeavesNoRoot_AndWithoutErrorsListDiscardsThem()
        {
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.ModelSdf);

            doc.SetFromString("<sdf");

            Assert.Null(doc.RootElement);
            Assert.Equal(SdfDocument.DefaultVersion, doc.OriginalVersion);
        }

        [Fact]
        public void SetFromString_WithErrors_ReportsTheParserErrorAndTheFailure()
        {
            var doc = new SdfDocument();
            var errors = new List<SdfError>();

            doc.SetFromString("<sdf version='1.12'>\n<a>", errors);

            Assert.Null(doc.RootElement);
            Assert.Equal(2, errors.Count);
            Assert.Equal(ErrorCode.StringRead, errors[0].Code);
            Assert.Equal(ErrorCode.ParsingError, errors[1].Code);
            Assert.Equal("Unable to parse sdf string[<sdf version='1.12'>\n<a>]", errors[1].Message);
            Assert.Equal(errors[0].LineNumber, errors[1].LineNumber);
        }

        [Fact]
        public void SetFromString_WithErrors_ReportsConversionProblems()
        {
            var doc = new SdfDocument();
            var errors = new List<SdfError>();

            doc.SetFromString(ParserSamples.Sdf(ParserSamples.Model, "1.0"), errors);

            Assert.NotNull(doc.RootElement);
            Assert.Equal("1.0", doc.OriginalVersion);
            Assert.Contains(errors, e => e.Code == ErrorCode.ConversionError);
        }

        [Fact]
        public void SetFromString_NullErrorList_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SdfDocument().SetFromString("<a/>", null!));
            Assert.Throws<ArgumentNullException>(() => new SdfDocument().SetFromFile("a", null!));
            Assert.Throws<ArgumentNullException>(() => new SdfDocument().Write("a", null!));
        }

        [Fact]
        public void SetFromFile_SetsThePathAndTheOriginalVersion()
        {
            using var dir = new ParserTempDir();
            var path = dir.Write("a.sdf", ParserSamples.Sdf(ParserSamples.Model, "1.7"));
            var doc = new SdfDocument();
            var errors = new List<SdfError>();

            doc.SetFromFile(path, errors);

            Assert.Empty(errors);
            Assert.Equal(path, doc.FilePath);
            Assert.Equal("1.7", doc.OriginalVersion);
            Assert.Equal("sdf", doc.RootElement!.Name);
        }

        [Fact]
        public void SetFromFile_Missing_ReportsAndClears()
        {
            using var dir = new ParserTempDir();
            var doc = new SdfDocument();
            doc.SetFromFile(dir.Write("a.sdf", ParserSamples.ModelSdf), new List<SdfError>());
            var errors = new List<SdfError>();

            doc.SetFromFile(Path.Combine(dir.Path, "missing.sdf"), errors);

            Assert.Equal(ErrorCode.FileRead, Assert.Single(errors).Code);
            Assert.Null(doc.RootElement);
            Assert.Equal(string.Empty, doc.FilePath);
            Assert.Equal(SdfDocument.DefaultVersion, doc.OriginalVersion);
        }

        [Fact]
        public void Clear_ResetsTheDocument()
        {
            using var dir = new ParserTempDir();
            var doc = new SdfDocument();
            doc.SetFromFile(dir.Write("a.sdf", ParserSamples.Sdf(ParserSamples.Model, "1.5")), new List<SdfError>());

            doc.Clear();

            Assert.Null(doc.RootElement);
            Assert.Equal(string.Empty, doc.FilePath);
            Assert.Equal(SdfDocument.DefaultVersion, doc.OriginalVersion);
        }

        [Fact]
        public void Properties_AreSettable()
        {
            var doc = new SdfDocument { FilePath = "x.sdf", OriginalVersion = "1.4", RootElement = new Element { Name = "sdf" } };

            Assert.Equal("x.sdf", doc.FilePath);
            Assert.Equal("1.4", doc.OriginalVersion);
            Assert.Equal("sdf", doc.RootElement.Name);
        }

        [Fact]
        public void ToXmlString_WritesTheDeclarationAndTheTree()
        {
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.ModelSdf);

            var xml = doc.ToXmlString();

            Assert.StartsWith("<?xml version='1.0' ?>", xml);
            Assert.Contains("<sdf version='1.12'>", xml);
            Assert.Contains("<model name='m'>", xml);
            Assert.Equal(xml, doc.ToString());
        }

        [Fact]
        public void ToXmlString_ParsesBackToTheSameTree()
        {
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.Sdf("<world name='w'><gravity>0 0 -1</gravity><model name='m'><link name='l'/></model></world>"));

            var again = new SdfDocument();
            again.SetFromString(doc.ToXmlString());

            Assert.Equal(doc.ToXmlString(), again.ToXmlString());
        }

        [Fact]
        public void ToXmlString_WrapsARootThatIsNotSdf()
        {
            var doc = new SdfDocument();
            doc.SetFromString("<model name='m'><link name='l'/></model>");

            var xml = doc.ToXmlString();

            Assert.Contains($"<sdf version='{SdfDocument.Version}'>", xml);
            Assert.EndsWith("</sdf>", xml);

            var again = new SdfDocument();
            again.SetFromString(xml);
            Assert.Equal("sdf", again.RootElement!.Name);
            Assert.Equal("m", again.RootElement.FindElement("model")!.GetAttribute("name")!.GetAsString());
        }

        [Fact]
        public void Write_WritesTheDocumentToAFile()
        {
            using var dir = new ParserTempDir();
            var path = Path.Combine(dir.Path, "out.sdf");
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.Sdf("<world name='w'><model name='m'><link name='l'/></model></world>"));

            doc.Write(path);

            Assert.Equal(doc.ToXmlString(), File.ReadAllText(path));
            var root = new Root();
            Assert.Empty(root.Load(path));
            Assert.Equal("w", root.WorldByIndex(0)!.Name);
        }

        [Fact]
        public void Write_WithoutARoot_WritesNothing()
        {
            using var dir = new ParserTempDir();
            var path = Path.Combine(dir.Path, "none.sdf");

            new SdfDocument().Write(path);

            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Write_ToAnUnwritablePath_ThrowsOrReports()
        {
            using var dir = new ParserTempDir();
            var path = Path.Combine(dir.Path, "no", "such", "dir", "out.sdf");
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.ModelSdf);

            Assert.ThrowsAny<IOException>(() => doc.Write(path));

            var errors = new List<SdfError>();
            doc.Write(path, errors);
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FileRead, error.Code);
            Assert.Equal($"Unable to open file[{path}] for writing.", error.Message);
            Assert.Equal(path, error.FilePath);
        }

        [Fact]
        public void Write_WithErrors_WritesWhenItCan()
        {
            using var dir = new ParserTempDir();
            var path = Path.Combine(dir.Path, "ok.sdf");
            var doc = new SdfDocument();
            doc.SetFromString(ParserSamples.ModelSdf);
            var errors = new List<SdfError>();

            doc.Write(path, errors);

            Assert.Empty(errors);
            Assert.True(File.Exists(path));
        }

        [Fact]
        public void WrapInRoot_WrapsACopyInAnSdfElementOfTheGlobalVersion()
        {
            var model = new Element { Name = "model" };
            model.AddAttribute("name", "string", "m", true);

            var root = SdfDocument.WrapInRoot(model);

            Assert.Equal("sdf", root.Name);
            Assert.Equal(SdfDocument.Version, root.GetAttribute("version")!.GetAsString());
            var wrapped = root.FindElement("model")!;
            Assert.NotSame(model, wrapped);
            Assert.Equal("m", wrapped.GetAttribute("name")!.GetAsString());
            Assert.Same(root, wrapped.Parent);
            Assert.Null(model.Parent);
        }

        [Fact]
        public void WrapInRoot_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => SdfDocument.WrapInRoot(null!));
        }

        [Fact]
        public void WrapInRoot_CanBeLoadedAsARoot()
        {
            var model = new Element { Name = "model" };
            model.AddAttribute("name", "string", "m", true);
            model.AddElement("link").AddAttribute("name", "string", "l", true);

            var root = new Root();
            var errors = root.LoadFromElement(SdfDocument.WrapInRoot(model));

            Assert.Empty(errors);
            Assert.Equal("m", root.StandaloneModel!.Name);
        }
    }
}
