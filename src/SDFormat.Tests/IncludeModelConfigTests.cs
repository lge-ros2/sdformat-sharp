// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The model.config of an included model directory (libsdformat's getModelFilePath /
// getBestSupportedModelVersion): which <sdf> entry is used, and the errors for a missing or bad file.

using SDFormat;

namespace SDFormat.Tests
{
    public class IncludeModelConfigTests : IncludeTestBase
    {
        // A model directory whose files each hold a model with one link named after the file.
        private void AddVersionedModel(string dirName, string configXml, params (string file, string version)[] files)
        {
            foreach (var (file, version) in files)
                Write(Path.Combine(dirName, file), SdfDoc(Box("m", "link_of_" + Path.GetFileNameWithoutExtension(file)), version));
            Write(Path.Combine(dirName, "model.config"), configXml);
        }

        private static string LinkOfTheOnlyModel(World world) => Assert.Single(world.Models).Links[0].Name;

        // ---- Choosing the <sdf> entry ----------------------------------------------------------------------

        [Fact]
        public void SeveralVersions_TheHighestSupportedOneIsUsed()
        {
            AddVersionedModel("multi", ModelConfig("multi",
                    ("1.4", "m14.sdf"), ("1.6", "m16.sdf"), ("1.9", "m19.sdf"), ("1.7", "m17.sdf")),
                ("m14.sdf", "1.4"), ("m16.sdf", "1.6"), ("m17.sdf", "1.7"), ("m19.sdf", "1.9"));

            var (world, errors) = LoadWorld(Inc("model://multi"), Config());

            AssertNoErrors(errors);
            Assert.Equal("link_of_m19", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void SeveralVersions_TheOrderInTheConfigDoesNotMatter()
        {
            AddVersionedModel("multi", ModelConfig("multi",
                    ("1.12", "newest.sdf"), ("1.6", "old.sdf"), ("1.10", "mid.sdf")),
                ("newest.sdf", "1.12"), ("old.sdf", "1.6"), ("mid.sdf", "1.10"));

            var (world, errors) = LoadWorld(Inc("model://multi"), Config());

            AssertNoErrors(errors);
            Assert.Equal("link_of_newest", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void SeveralVersions_VersionsAreComparedNumerically()
        {
            // 1.10 is newer than 1.9 (a string compare would say otherwise).
            AddVersionedModel("multi", ModelConfig("multi", ("1.9", "nine.sdf"), ("1.10", "ten.sdf")),
                ("nine.sdf", "1.9"), ("ten.sdf", "1.10"));

            var (world, errors) = LoadWorld(Inc("model://multi"), Config());

            AssertNoErrors(errors);
            Assert.Equal("link_of_ten", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void VersionsNewerThanTheParser_AreIgnored_WithAWarning()
        {
            AddVersionedModel("future", ModelConfig("future",
                    ("1.6", "old.sdf"), ("2.0", "future.sdf"), ("1.13", "later.sdf")),
                ("old.sdf", "1.6"), ("future.sdf", "1.12"), ("later.sdf", "1.12"));

            var (world, errors) = LoadWorld(Inc("model://future"), Config());

            Assert.All(errors, e => Assert.Equal(ErrorCode.Warning, e.Code));
            AssertError(errors, ErrorCode.Warning, "Ignoring version 2.0 for model future because is newer than this sdf parser");
            AssertError(errors, ErrorCode.Warning, "Ignoring version 1.13 for model future");
            Assert.Equal("link_of_old", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void OnlyNewerVersions_FallBackToTheFirstEntry()
        {
            AddVersionedModel("future", ModelConfig("future", ("3.0", "first.sdf"), ("2.0", "second.sdf")),
                ("first.sdf", "1.12"), ("second.sdf", "1.12"));

            var (world, errors) = LoadWorld(Inc("model://future"), Config());

            Assert.All(errors, e => Assert.Equal(ErrorCode.Warning, e.Code));
            Assert.Equal(2, errors.Count(e => e.Message.StartsWith("Ignoring version", StringComparison.Ordinal)));
            Assert.Equal("link_of_first", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void EntryWithoutAVersion_IsUsedWithAWarning()
        {
            AddVersionedModel("noversion",
                "<model><name>noversion</name><sdf>model.sdf</sdf></model>", ("model.sdf", "1.12"));

            var (world, errors) = LoadWorld(Inc("model://noversion"), Config());

            AssertError(errors, ErrorCode.Warning, "Can not find the XML attribute 'version'");
            Assert.Single(errors);
            Assert.Equal("link_of_model", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void VersionedEntry_WinsOverAnUnversionedOne()
        {
            AddVersionedModel("mixed",
                "<model><name>mixed</name><sdf>plain.sdf</sdf><sdf version=\"1.9\">versioned.sdf</sdf></model>",
                ("plain.sdf", "1.12"), ("versioned.sdf", "1.9"));

            var (world, errors) = LoadWorld(Inc("model://mixed"), Config());

            AssertNoErrors(errors);
            Assert.Equal("link_of_versioned", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void EntryFileName_IsRelativeToTheModelDirectory_AndMayHaveASubdirectory()
        {
            Write("deep/sdf/inner.sdf", SdfDoc(Box("deep", "inner_link")));
            Write("deep/model.config", ModelConfig("deep", ("1.12", "  sdf/inner.sdf \n  ")));

            var (world, errors) = LoadWorld(Inc("model://deep"), Config());

            AssertNoErrors(errors);
            Assert.Equal("inner_link", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void ConfigEntriesMayUseTheDotVersionsOfASemanticVersion()
        {
            AddVersionedModel("semver", ModelConfig("semver", ("1.6.0", "a.sdf"), ("1.7.1", "b.sdf")),
                ("a.sdf", "1.6"), ("b.sdf", "1.7"));

            var (world, errors) = LoadWorld(Inc("model://semver"), Config());

            AssertNoErrors(errors);
            Assert.Equal("link_of_b", LinkOfTheOnlyModel(world));
        }

        // ---- model.config that cannot be used ---------------------------------------------------------------

        [Fact]
        public void MissingModelConfig_IsAnError_EvenWhenAModelSdfIsThere()
        {
            Write("bare/model.sdf", SdfDoc(Box("bare")));

            var (world, errors) = LoadWorld(Inc("model://bare"), Config());

            AssertError(errors, ErrorCode.FileRead, "Could not find model.config or manifest.xml in");
            AssertError(errors, ErrorCode.UriLookup, "since it does not contain a model.config file");
            Assert.Empty(world.Models);
            Assert.False(Assert.Single(world.Includes).IsResolved);
        }

        [Fact]
        public void ManifestXml_IsUsedWhenThereIsNoModelConfig_WithADeprecationWarning()
        {
            Write("old/model.sdf", SdfDoc(Box("old")));
            Write("old/manifest.xml", ModelConfig("old", ("1.12", "model.sdf")));

            var (world, errors) = LoadWorld(Inc("model://old"), Config());

            AssertError(errors, ErrorCode.Warning, "manifest.xml for a model is deprecated");
            Assert.Single(errors);
            Assert.Equal("old", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void ModelConfig_WinsOverManifestXml()
        {
            Write("both/new.sdf", SdfDoc(Box("both", "from_config")));
            Write("both/old.sdf", SdfDoc(Box("both", "from_manifest")));
            Write("both/model.config", ModelConfig("both", ("1.12", "new.sdf")));
            Write("both/manifest.xml", ModelConfig("both", ("1.12", "old.sdf")));

            var (world, errors) = LoadWorld(Inc("model://both"), Config());

            AssertNoErrors(errors);
            Assert.Equal("from_config", LinkOfTheOnlyModel(world));
        }

        [Fact]
        public void ModelConfigWithBadXml_ReportsAParsingError()
        {
            Write("bad/model.sdf", SdfDoc(Box("bad")));
            Write("bad/model.config", "<model><name>bad</name><sdf version=\"1.12\">model.sdf</model>");

            var (world, errors) = LoadWorld(Inc("model://bad"), Config());

            AssertError(errors, ErrorCode.ParsingError, "Error parsing XML in file");
            AssertError(errors, ErrorCode.UriLookup, "Unable to resolve uri[model://bad]");
            Assert.Empty(world.Models);
        }

        [Fact]
        public void ModelConfigWithoutAModelElement_ReportsAParsingError()
        {
            Write("wrongroot/model.sdf", SdfDoc(Box("wrongroot")));
            Write("wrongroot/model.config", "<config><name>x</name></config>");

            var (world, errors) = LoadWorld(Inc("model://wrongroot"), Config());

            AssertError(errors, ErrorCode.ParsingError, "No <model> element in configFile");
            Assert.Empty(world.Models);
        }

        [Fact]
        public void ModelConfigWithoutAnSdfEntry_ReportsAParsingError()
        {
            Write("nosdf/model.sdf", SdfDoc(Box("nosdf")));
            Write("nosdf/model.config", "<model><name>nosdf</name></model>");

            var (world, errors) = LoadWorld(Inc("model://nosdf"), Config());

            AssertError(errors, ErrorCode.ParsingError, "Failure to detect an sdf tag in the model config file for model: nosdf");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        [Fact]
        public void ModelConfigWithAnEmptySdfEntry_ReportsAParsingError()
        {
            Write("emptysdf/model.config", "<model><name>emptysdf</name><sdf version=\"1.12\">  </sdf></model>");

            var (world, errors) = LoadWorld(Inc("model://emptysdf"), Config());

            AssertError(errors, ErrorCode.ParsingError, "Failure to detect an sdf tag");
            Assert.Empty(world.Models);
        }

        [Fact]
        public void ModelConfigNamingAMissingFile_ReportsAReadError()
        {
            Write("dangling/model.config", ModelConfig("dangling", ("1.12", "gone.sdf")));

            var (world, errors) = LoadWorld(Inc("model://dangling"), Config());

            AssertError(errors, ErrorCode.FileRead, "Unable to read file");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        [Fact]
        public void ModelConfigWithoutAName_StillWorks()
        {
            Write("anon/model.sdf", SdfDoc(Box("anon")));
            Write("anon/model.config", "<model><sdf version=\"1.12\">model.sdf</sdf></model>");

            var (world, errors) = LoadWorld(Inc("model://anon"), Config());

            AssertNoErrors(errors);
            Assert.Equal("anon", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void ModelConfig_NamedByTheCloisimConvention_ResolvesTheOldVersionFile()
        {
            // The usual CLOiSim layout: <sdf version="1.6">model.sdf</sdf>.
            AddModel("CLOi_AMR", Box("CLOi_AMR", "base_link"), "1.6");

            var (world, errors) = LoadWorld(Inc("model://CLOi_AMR"), Config());

            AssertNoErrors(errors);
            Assert.Equal("base_link", LinkOfTheOnlyModel(world));
        }
    }
}
