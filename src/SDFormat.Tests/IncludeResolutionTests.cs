// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// <include> URI resolution (libsdformat's sdf::findFile + model.config lookup): path map keys and order,
// plain / file:// / relative paths, a file versus a model directory, the find callback, and what is
// reported (and kept) when a URI does not resolve.

using SDFormat;

namespace SDFormat.Tests
{
    public class IncludeResolutionTests : IncludeTestBase
    {
        // ---- URI path map --------------------------------------------------------------------------------

        [Fact]
        public void ModelScheme_ResolvesThroughTheUriPathMap()
        {
            AddModel("box", Box("box", "base_link"));

            var (world, errors) = LoadWorld(Inc("model://box"), Config());

            AssertNoErrors(errors);
            var model = Assert.Single(world.Models);
            Assert.Equal("box", model.Name);
            Assert.Equal("base_link", Assert.Single(model.Links).Name);
            Assert.True(Assert.Single(world.Includes).IsResolved);
        }

        [Theory]
        [InlineData("model://")]
        [InlineData("model")]
        [InlineData("")]
        public void PathMapKey_PrefixBareSchemeOrEmpty_AllServeAModelUri(string key)
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("model://box"), Config(key));

            AssertNoErrors(errors);
            Assert.Equal("box", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void PathMapKey_OfAnotherScheme_DoesNotServeTheUri()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("model://box"), Config("file://"));

            AssertError(errors, ErrorCode.UriLookup, "Unable to find uri[model://box]");
            Assert.Empty(world.Models);
        }

        [Fact]
        public void PathMap_SearchesPathsInTheOrderTheyWereAdded()
        {
            Write("first/box/model.sdf", SdfDoc(Box("box", "from_first")));
            Write("first/box/model.config", ModelConfig("box", ("1.12", "model.sdf")));
            Write("second/box/model.sdf", SdfDoc(Box("box", "from_second")));
            Write("second/box/model.config", ModelConfig("box", ("1.12", "model.sdf")));
            Write("second/only_second/model.sdf", SdfDoc(Box("only_second", "from_second")));
            Write("second/only_second/model.config", ModelConfig("only_second", ("1.12", "model.sdf")));

            var config = new ParserConfig();
            config.AddUriPath("model://", Path.Combine(Dir, "first"));
            config.AddUriPath("model://", Path.Combine(Dir, "second"));
            var (world, errors) = LoadWorld(Inc("model://box") + Inc("model://only_second"), config);

            AssertNoErrors(errors);
            Assert.Equal("from_first", world.Models[0].Links[0].Name);
            Assert.Equal("from_second", world.Models[1].Links[0].Name);

            // The other way around, the other directory wins.
            var reversed = new ParserConfig();
            reversed.AddUriPath("model://", Path.Combine(Dir, "second"));
            reversed.AddUriPath("model://", Path.Combine(Dir, "first"));
            (world, errors) = LoadWorld(Inc("model://box"), reversed);
            AssertNoErrors(errors);
            Assert.Equal("from_second", world.Models[0].Links[0].Name);
        }

        [Fact]
        public void PathMap_SeveralKeys_EachServesItsOwnPrefix()
        {
            Write("models/box/model.sdf", SdfDoc(Box("box")));
            Write("models/box/model.config", ModelConfig("box", ("1.12", "model.sdf")));
            Write("files/ball/model.sdf", SdfDoc(Box("ball")));
            Write("files/ball/model.config", ModelConfig("ball", ("1.12", "model.sdf")));

            var config = new ParserConfig();
            config.AddUriPath("model://", Path.Combine(Dir, "models"));
            config.AddUriPath("file://", Path.Combine(Dir, "files"));
            var (world, errors) = LoadWorld(Inc("model://box") + Inc("file://ball"), config);

            AssertNoErrors(errors);
            Assert.Equal(new[] { "box", "ball" }, world.Models.Select(m => m.Name));

            // A prefix does not serve the other's models.
            (world, errors) = LoadWorld(Inc("model://ball") + Inc("file://box"), config);
            Assert.Equal(2, errors.Count(e => e.Code == ErrorCode.UriLookup));
            Assert.Empty(world.Models);
        }

        [Theory]
        [InlineData("/")]
        [InlineData("//")]
        public void PathMap_PathWithTrailingSeparators_Resolves(string trailing)
        {
            AddModel("box", Box("box"));
            var config = new ParserConfig();
            config.AddUriPath("model://", Dir + trailing);

            var (world, errors) = LoadWorld(Inc("model://box") + Inc("model://box/", "<name>again</name>"), config);

            AssertNoErrors(errors);
            Assert.Equal(new[] { "box", "again" }, world.Models.Select(m => m.Name));
        }

        [Fact]
        public void PathMap_UriWithSubdirectory_Resolves()
        {
            Write("collection/chairs/chair/model.sdf", SdfDoc(Box("chair")));
            Write("collection/chairs/chair/model.config", ModelConfig("chair", ("1.12", "model.sdf")));

            var (world, errors) = LoadWorld(Inc("model://collection/chairs/chair"), Config());

            AssertNoErrors(errors);
            Assert.Equal("chair", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void PathMap_FileUriWithLeadingSlash_IsAppendedToThePath()
        {
            // file:///box under the path Dir is Dir/box (libsdformat appends, it does not treat it as absolute).
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("file:///box"), Config("file://"));

            AssertNoErrors(errors);
            Assert.Equal("box", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void PathMap_UriNamingTheDirectoryOfTheMapItself_Resolves()
        {
            // "model://" + "" is the path itself: the model.config sitting in it.
            AddModel(".", Box("here"));

            var (world, errors) = LoadWorld(Inc("model://"), Config());

            AssertNoErrors(errors);
            Assert.Equal("here", Assert.Single(world.Models).Name);
        }

        // ---- Paths ---------------------------------------------------------------------------------------

        [Fact]
        public void AbsoluteFileUri_ResolvesWithoutAnyPathMap()
        {
            var dir = AddModel("box", Box("box"));
            Assert.StartsWith("/", dir.Replace('\\', '/'));

            var (world, errors) = LoadWorld(Inc("file://" + dir.Replace('\\', '/')), new ParserConfig());

            AssertNoErrors(errors);
            Assert.Equal("box", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void AbsolutePath_WithoutScheme_Resolves()
        {
            var dir = AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc(dir), new ParserConfig());

            AssertNoErrors(errors);
            Assert.Equal("box", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void RelativePath_IsRelativeToTheCurrentDirectory()
        {
            var dir = AddModel("box", Box("box"));
            var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), dir);

            var (world, errors) = LoadWorld(Inc(relative) + Inc("file://" + relative, "<name>b2</name>"), new ParserConfig());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "box", "b2" }, world.Models.Select(m => m.Name));
        }

        [Fact]
        public void UriPointingAtASdfFile_UsesThatFile()
        {
            AddModel("box", Box("box", "from_model_sdf"));
            Write("box/other.sdf", SdfDoc(Box("box", "from_other_sdf")));

            var config = Config();
            var (world, errors) = LoadWorld(
                Inc("model://box/other.sdf", "<name>a</name>") +
                Inc("model://box/model.sdf", "<name>b</name>") +
                Inc(Path.Combine(Dir, "box", "other.sdf"), "<name>c</name>"), config);

            AssertNoErrors(errors);
            Assert.Equal(new[] { "a", "b", "c" }, world.Models.Select(m => m.Name));
            Assert.Equal("from_other_sdf", world.Models[0].Links[0].Name);
            Assert.Equal("from_model_sdf", world.Models[1].Links[0].Name);
            Assert.Equal("from_other_sdf", world.Models[2].Links[0].Name);
        }

        [Fact]
        public void UriPointingAtAFile_DoesNotNeedAModelConfig()
        {
            Write("loose/thing.sdf", SdfDoc(Box("thing")));

            var (world, errors) = LoadWorld(Inc("model://loose/thing.sdf"), Config());

            AssertNoErrors(errors);
            Assert.Equal("thing", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void UriWhitespace_IsTrimmed()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld("<include><uri>\n    model://box\n  </uri><name>  spaced  </name></include>", Config());

            AssertNoErrors(errors);
            Assert.Equal("spaced", Assert.Single(world.Models).Name);
            Assert.Equal("model://box", world.Includes[0].Uri);
        }

        [Fact]
        public void SdfPathEnvironmentVariable_IsSearched()
        {
            var modelName = "sdfpath_" + Guid.NewGuid().ToString("N");
            AddModel(modelName, Box(modelName));
            var other = Path.Combine(Dir, "nothing_here");
            Directory.CreateDirectory(other);

            var old = Environment.GetEnvironmentVariable("SDF_PATH");
            try
            {
                Environment.SetEnvironmentVariable("SDF_PATH", other + Path.PathSeparator + Dir);
                var (world, errors) = LoadWorld(Inc("model://" + modelName), new ParserConfig());

                AssertNoErrors(errors);
                Assert.Equal(modelName, Assert.Single(world.Models).Name);
            }
            finally
            {
                Environment.SetEnvironmentVariable("SDF_PATH", old);
            }
        }

        // ---- Find callback -------------------------------------------------------------------------------

        [Fact]
        public void FindFileCallback_ReturningADirectory_ResolvesTheModel()
        {
            var dir = AddModel("box", Box("box", "cb_link"));
            var config = new ParserConfig { FindFileCallback = uri => uri == "box" ? dir : "" };

            var (world, errors) = LoadWorld(Inc("box"), config);

            AssertNoErrors(errors);
            Assert.Equal("cb_link", Assert.Single(world.Models).Links[0].Name);
        }

        [Fact]
        public void FindFileCallback_ReturningAFile_ResolvesTheFile()
        {
            var file = Write("anywhere/x.sdf", SdfDoc(Box("x")));
            var config = new ParserConfig { FindFileCallback = _ => file };

            var (world, errors) = LoadWorld(Inc("whatever://thing"), config);

            AssertNoErrors(errors);
            Assert.Equal("x", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void FindFileCallback_GetsTheUriAsWritten()
        {
            var seen = new List<string>();
            var config = new ParserConfig { FindFileCallback = uri => { seen.Add(uri); return ""; } };

            var (_, errors) = LoadWorld(Inc("model://missing_model"), config);

            Assert.Equal(new[] { "model://missing_model" }, seen);
            AssertError(errors, ErrorCode.UriLookup);
        }

        [Fact]
        public void FindFileCallback_IsTheLastResort()
        {
            AddModel("box", Box("box", "from_map"));
            var other = AddModel("other_box", Box("box", "from_callback"));
            var calls = 0;
            var config = Config();
            config.FindFileCallback = _ => { calls++; return other; };

            var (world, errors) = LoadWorld(Inc("model://box"), config);

            AssertNoErrors(errors);
            Assert.Equal("from_map", world.Models[0].Links[0].Name);
            Assert.Equal(0, calls);
        }

        [Fact]
        public void FindFileCallback_ReturningNull_IsNotFound()
        {
            var config = new ParserConfig { FindFileCallback = _ => null! };

            var (world, errors) = LoadWorld(Inc("model://nothing"), config);

            AssertError(errors, ErrorCode.UriLookup, "Unable to find uri[model://nothing]");
            Assert.Empty(world.Models);
        }

        [Fact]
        public void FindFileCallback_ReturningAMissingFile_ReportsAReadError()
        {
            var config = new ParserConfig { FindFileCallback = _ => Path.Combine(Dir, "ghost.sdf") };

            var (world, errors) = LoadWorld(Inc("model://ghost"), config);

            AssertError(errors, ErrorCode.FileRead, "Unable to read file");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        // ---- What is reported, and kept, when a URI does not resolve --------------------------------------

        [Fact]
        public void UnresolvableUri_ReportsUriLookup_AndKeepsTheInclude()
        {
            var (world, errors) = LoadWorld(Inc("model://nothing", "<name>kept</name>"), Config());

            var error = AssertError(errors, ErrorCode.UriLookup, "Unable to find uri[model://nothing]");
            Assert.Single(errors, e => e.Code == error.Code);
            Assert.Empty(world.Models);
            var include = Assert.Single(world.Includes);
            Assert.False(include.IsResolved);
            Assert.Equal("kept", include.Name);

            var written = world.ToElement().ToString();
            Assert.Contains("<include>", written);
            Assert.Contains("model://nothing", written);
        }

        [Fact]
        public void NoParserConfigurationAtAll_LeavesTheIncludeUnresolved_WithoutErrors()
        {
            var root = new Root();
            var sdf = new SdfParser().Parse(SdfDoc("<world name=\"w\">" + Inc("model://box") + "</world>")).Root!;

            var errors = root.LoadFromElement(sdf);

            AssertNoErrors(errors);
            Assert.False(root.Worlds[0].Includes[0].IsResolved);
            Assert.Empty(root.Worlds[0].Models);
        }

        [Fact]
        public void IncludeWithoutUri_IsReportedOnce_AndStaysUnresolved()
        {
            var (world, errors) = LoadWorld("<include><name>nouri</name></include>", Config());

            AssertError(errors, ErrorCode.ElementMissing, "<uri>");
            Assert.Single(errors);
            Assert.False(Assert.Single(world.Includes).IsResolved);
        }

        [Fact]
        public void ProgrammaticIncludeWithoutUri_ReportsAnError()
        {
            var include = new Include();
            var world = new World { Name = "w" };

            var errors = include.ResolveAndApply(world, Config());

            AssertError(errors, ErrorCode.UriLookup);
            Assert.False(include.IsResolved);
        }

        [Fact]
        public void IncludedFileWithXmlSyntaxError_ReportsAReadError_AndKeepsTheInclude()
        {
            Write("broken/model.sdf", "<?xml version=\"1.0\"?><sdf version=\"1.12\"><model name=\"b\"><link name=\"l\"></model></sdf>");
            Write("broken/model.config", ModelConfig("broken", ("1.12", "model.sdf")));

            var (world, errors) = LoadWorld(Inc("model://broken"), Config());

            Assert.NotEmpty(errors);
            AssertError(errors, ErrorCode.FileRead, "Unable to read file");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        [Fact]
        public void IncludedFileWithoutModelActorOrLight_ReportsElementMissing()
        {
            Write("justworld/model.sdf", SdfDoc("<world name=\"other\"/>"));
            Write("justworld/model.config", ModelConfig("justworld", ("1.12", "model.sdf")));

            var (world, errors) = LoadWorld(Inc("model://justworld"), Config());

            AssertError(errors, ErrorCode.ElementMissing, "Failed to find top level <model> / <actor> / <light>");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        [Fact]
        public void IncludedFileWithTwoModels_ReportsIt_AndUsesTheFirst()
        {
            AddModel("twins", Box("first") + Box("second"));

            var (world, errors) = LoadWorld(Inc("model://twins"), Config());

            AssertError(errors, ErrorCode.ElementIncorrectType, "Found more than one model for <include>");
            Assert.Equal("first", Assert.Single(world.Models).Name);
        }

        [Fact]
        public void IncludedFileWithModelAndLight_ReportsTheOtherTopLevelElement()
        {
            AddModel("mixed", Box("m") + "<light name=\"l\" type=\"point\"/>");

            var (world, errors) = LoadWorld(Inc("model://mixed"), Config());

            AssertError(errors, ErrorCode.ElementIncorrectType,
                "Found other top level element <light> in addition to <model> in include file.");
            Assert.Equal("m", Assert.Single(world.Models).Name);
            Assert.Empty(world.Lights);
        }

        // ---- The public resolution API -------------------------------------------------------------------

        [Fact]
        public void ResolveUri_ReturnsTheSdfFile_OrNull()
        {
            AddModel("box", Box("box"));
            var config = Config();

            Assert.Equal(Path.Combine(Dir, "box", "model.sdf"), Include.ResolveUri("model://box", config));
            Assert.Equal(Path.Combine(Dir, "box", "model.sdf"), Include.ResolveUri("model://box/model.sdf", config));
            Assert.Null(Include.ResolveUri("model://nothing", config));
            Assert.Null(Include.ResolveUri("", config));
        }

        [Fact]
        public void ResolveUri_WithErrorList_SaysWhyItFailed()
        {
            Directory.CreateDirectory(Path.Combine(Dir, "empty_dir"));
            var errors = new List<SdfError>();

            Assert.Null(Include.ResolveUri("model://empty_dir", Config(), errors));

            AssertError(errors, ErrorCode.FileRead, "Could not find model.config or manifest.xml in");
            AssertError(errors, ErrorCode.UriLookup,
                "Unable to resolve uri[model://empty_dir] to model path");
            AssertError(errors, ErrorCode.UriLookup, "since it does not contain a model.config file");
        }

        [Fact]
        public void Resolve_LoadsTheIncludedFile()
        {
            AddModel("box", Box("box", "base_link"));
            var include = new Include { Uri = "model://box" };

            var (root, errors) = include.Resolve(Config());

            AssertNoErrors(errors);
            Assert.NotNull(root);
            Assert.Equal("base_link", Assert.Single(root!.StandaloneModel!.Links).Name);
            Assert.False(include.IsResolved);
        }

        [Fact]
        public void Resolve_OfAnUnknownUri_ReturnsNoRoot()
        {
            var (root, errors) = new Include { Uri = "model://nothing" }.Resolve(Config());

            Assert.Null(root);
            AssertError(errors, ErrorCode.UriLookup);
        }

        // ---- ParserConfig.AddUriPath ---------------------------------------------------------------------

        [Fact]
        public void AddUriPath_OnlyAddsExistingDirectories()
        {
            var config = new ParserConfig();

            config.AddUriPath("model://", Path.Combine(Dir, "does_not_exist"));
            config.AddUriPath("model://", "");
            config.AddUriPath("model://", Write("a_file.txt", "x"));

            Assert.Empty(config.UriPathMap);

            config.AddUriPath("model://", Dir);
            Assert.Equal(new[] { Dir }, config.UriPathMap["model://"]);
        }

        [Fact]
        public void AddUriPath_SplitsOnThePathSeparator()
        {
            var a = Path.Combine(Dir, "a");
            var b = Path.Combine(Dir, "b");
            Directory.CreateDirectory(a);
            Directory.CreateDirectory(b);
            var config = new ParserConfig();

            config.AddUriPath("model://", string.Join(Path.PathSeparator, new[] { a, "", Path.Combine(Dir, "missing"), b }));
            config.AddUriPath("file://", a);
            config.AddUriPath("model://", a);

            Assert.Equal(new[] { a, b, a }, config.UriPathMap["model://"]);
            Assert.Equal(new[] { a }, config.UriPathMap["file://"]);
        }

        [Fact]
        public void ParserConfigs_DoNotShareTheirPaths()
        {
            var one = new ParserConfig();
            var two = new ParserConfig();

            one.AddUriPath("model://", Dir);

            Assert.Empty(two.UriPathMap);
        }
    }
}
