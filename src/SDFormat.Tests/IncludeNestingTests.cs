// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Includes inside included files, include cycles, and included files of older SDF versions.

using SDFormat;

namespace SDFormat.Tests
{
    public class IncludeNestingTests : IncludeTestBase
    {
        // ---- Includes inside included files ------------------------------------------------------------------

        [Fact]
        public void ModelThatIncludesAModel_ResolvesBothLevels()
        {
            AddModel("wheel", Box("wheel", "rim"));
            AddModel("cart", "<model name=\"cart\"><link name=\"body\"/>" +
                Inc("model://wheel", "<name>front</name><pose>1 0 0 0 0 0</pose>") +
                Inc("model://wheel", "<name>back</name><pose>-1 0 0 0 0 0</pose>") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://cart", "<pose>0 0 5 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            var cart = Assert.Single(world.Models);
            Assert.Equal("cart", cart.Name);
            AssertPose(0, 0, 5, 0, 0, 0, cart.RawPose);
            Assert.Equal(new[] { "front", "back" }, cart.Models.Select(m => m.Name));
            Assert.Equal("rim", cart.Models[0].Links[0].Name);
            AssertPose(-1, 0, 0, 0, 0, 0, cart.Models[1].RawPose);
            Assert.All(cart.Includes, i => Assert.True(i.IsResolved));
        }

        [Fact]
        public void ModelThatMergeIncludesAModel_PassesTheMergedChildrenUp()
        {
            AddModel("base_plate", "<model name=\"base_plate\"><link name=\"plate\"/></model>");
            AddModel("robot", "<model name=\"robot\"><link name=\"body\"/>" +
                Inc("model://base_plate", "<pose>0 0 0.1 0 0 0</pose>", " merge=\"true\"") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://robot"), Config());

            AssertNoErrors(errors);
            var robot = Assert.Single(world.Models);
            Assert.Equal(new[] { "body", "plate" }, robot.Links.Select(l => l.Name));
            var proxy = Assert.Single(robot.Frames);
            Assert.Equal("_merged__base_plate__model__", proxy.Name);
            Assert.Equal("plate", proxy.AttachedTo);
            Assert.Equal(proxy.Name, robot.LinkByName("plate")!.PoseRelativeTo);
        }

        [Fact]
        public void ModelThatIsMergedIntoAModelThatIsMerged_IsFlattenedLevelByLevel()
        {
            AddModel("sensor_mount", "<model name=\"sensor_mount\"><link name=\"mount\"/></model>");
            AddModel("arm", "<model name=\"arm\"><link name=\"upper\"/>" +
                Inc("model://sensor_mount", "<pose>0 0 1 0 0 0</pose>", " merge=\"true\"") + "</model>");

            var (model, errors) = LoadModel("<link name=\"base\"/>" +
                Inc("model://arm", "<pose>1 0 0 0 0 0</pose>", " merge=\"true\""), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "base", "upper", "mount" }, model.Links.Select(l => l.Name));
            // The proxy of the model is added before the children of that model, the proxy of its own include one of them.
            Assert.Equal(new[] { "_merged__arm__model__", "_merged__sensor_mount__model__" }, model.Frames.Select(f => f.Name));
            Assert.Equal("_merged__sensor_mount__model__", model.LinkByName("mount")!.PoseRelativeTo);
            Assert.Equal("_merged__arm__model__", model.LinkByName("upper")!.PoseRelativeTo);
            Assert.Equal("upper", model.FrameByName("_merged__arm__model__")!.AttachedTo);
        }

        [Fact]
        public void ThreeLevelsDeep_AllResolve()
        {
            AddModel("c", Box("c", "link_c"));
            AddModel("b", "<model name=\"b\"><link name=\"link_b\"/>" + Inc("model://c") + "</model>");
            AddModel("a", "<model name=\"a\"><link name=\"link_a\"/>" + Inc("model://b") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://a"), Config());

            AssertNoErrors(errors);
            var c = world.Models[0].Models[0].Models[0];
            Assert.Equal("c", c.Name);
            Assert.Equal("link_c", c.Links[0].Name);
        }

        [Fact]
        public void SharedDependency_IsNotACycle()
        {
            AddModel("d", Box("d", "link_d"));
            AddModel("b", "<model name=\"b\"><link name=\"lb\"/>" + Inc("model://d") + "</model>");
            AddModel("c", "<model name=\"c\"><link name=\"lc\"/>" + Inc("model://d") + "</model>");
            AddModel("a", "<model name=\"a\"><link name=\"la\"/>" + Inc("model://b") + Inc("model://c") + Inc("model://d", "<name>d2</name>") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://a"), Config());

            AssertNoErrors(errors);
            var a = world.Models[0];
            Assert.Equal(new[] { "b", "c", "d2" }, a.Models.Select(m => m.Name));
            Assert.Equal("d", a.Models[0].Models[0].Name);
            Assert.Equal("d", a.Models[1].Models[0].Name);
            Assert.NotSame(a.Models[0].Models[0], a.Models[1].Models[0]);
        }

        [Fact]
        public void NestedIncludes_UseTheSameParserConfig()
        {
            // "inner" is only in the second path, the one of the world's config.
            Write("first/outer/model.sdf", SdfDoc("<model name=\"outer\"><link name=\"l\"/>" + Inc("model://inner") + "</model>"));
            Write("first/outer/model.config", ModelConfig("outer", ("1.12", "model.sdf")));
            Write("second/inner/model.sdf", SdfDoc(Box("inner")));
            Write("second/inner/model.config", ModelConfig("inner", ("1.12", "model.sdf")));
            var config = new ParserConfig();
            config.AddUriPath("model://", Path.Combine(Dir, "first"));
            config.AddUriPath("model://", Path.Combine(Dir, "second"));

            var (world, errors) = LoadWorld(Inc("model://outer"), config);

            AssertNoErrors(errors);
            Assert.Equal("inner", world.Models[0].Models[0].Name);
        }

        [Fact]
        public void NestedIncludeThatDoesNotResolve_IsKeptInsideTheIncludedModel()
        {
            AddModel("outer", "<model name=\"outer\"><link name=\"l\"/>" + Inc("model://nowhere", "<name>lost</name>") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://outer"), Config());

            AssertError(errors, ErrorCode.UriLookup, "model://nowhere");
            var outer = Assert.Single(world.Models);
            Assert.True(world.Includes[0].IsResolved);
            Assert.False(Assert.Single(outer.Includes).IsResolved);
            Assert.Contains("<name>lost</name>", world.ToElement().ToString());
        }

        [Fact]
        public void IncludeInsideAModelOfTheWorld_ResolvesToo()
        {
            AddModel("wheel", Box("wheel"));

            var (world, errors) = LoadWorld(
                "<model name=\"cart\"><link name=\"body\"/>" + Inc("model://wheel") + "</model>", Config());

            AssertNoErrors(errors);
            Assert.Equal("wheel", world.Models[0].Models[0].Name);
        }

        [Fact]
        public void IncludeInsideANestedModel_Resolves()
        {
            AddModel("wheel", Box("wheel"));

            var (model, errors) = LoadModel(
                "<link name=\"body\"/><model name=\"axle\"><link name=\"rod\"/>" + Inc("model://wheel") + "</model>", Config());

            AssertNoErrors(errors);
            Assert.Equal("wheel", model.Models[0].Models[0].Name);
        }

        [Fact]
        public void WorldMixingIncludesAndInlineEntities_KeepsEverything()
        {
            AddModel("box", Box("box"));
            AddModel("walker", "<actor name=\"walker\"><skin><filename>s.dae</filename></skin></actor>");
            AddModel("lamp", "<light name=\"lamp\" type=\"point\"/>");

            var (world, errors) = LoadWorld(Box("inline") + Inc("model://box") + Inc("model://walker") + Inc("model://lamp"), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "inline", "box" }, world.Models.Select(m => m.Name));
            Assert.Equal("walker", Assert.Single(world.Actors).Name);
            Assert.Equal("lamp", Assert.Single(world.Lights).Name);
        }

        [Fact]
        public void ManyIncludesOfTheSameModel_AreAllResolved()
        {
            AddModel("box", Box("box"));

            var body = string.Concat(Enumerable.Range(0, 40).Select(i =>
                Inc("model://box", "<name>box_" + i + "</name><pose>" + i + " 0 0 0 0 0</pose>")));
            var (world, errors) = LoadWorld(body, Config());

            AssertNoErrors(errors);
            Assert.Equal(40, world.Models.Count);
            AssertPose(39, 0, 0, 0, 0, 0, world.ModelByName("box_39")!.RawPose);
            Assert.All(world.Includes, i => Assert.True(i.IsResolved));
        }

        // ---- Cycles --------------------------------------------------------------------------------------

        [Fact]
        public void ModelThatIncludesItself_IsReported_AndLoadingEnds()
        {
            AddModel("self", "<model name=\"self\"><link name=\"l\"/>" + Inc("model://self", "<name>again</name>") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://self"), Config());

            AssertError(errors, ErrorCode.ElementInvalid, "is recursive");
            var self = Assert.Single(world.Models);
            Assert.Empty(self.Models);
            Assert.False(Assert.Single(self.Includes).IsResolved);
        }

        [Fact]
        public void ModelsThatIncludeEachOther_AreReported_AndLoadingEnds()
        {
            AddModel("ping", "<model name=\"ping\"><link name=\"l\"/>" + Inc("model://pong") + "</model>");
            AddModel("pong", "<model name=\"pong\"><link name=\"l\"/>" + Inc("model://ping") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://ping"), Config());

            var error = AssertError(errors, ErrorCode.ElementInvalid, "is recursive");
            Assert.Contains("ping", error.Message);
            Assert.Contains("pong", error.Message);
            Assert.Equal("pong", world.Models[0].Models[0].Name);
            Assert.Empty(world.Models[0].Models[0].Models);
        }

        [Fact]
        public void LoadingACyclicFileDirectly_EndsToo()
        {
            var file = Write("cycle/model.sdf", SdfDoc("<model name=\"cycle\"><link name=\"l\"/>" + Inc("model://cycle", "<name>c</name>") + "</model>"));
            Write("cycle/model.config", ModelConfig("cycle", ("1.12", "model.sdf")));

            var root = new Root();
            var errors = root.Load(file, Config());

            AssertError(errors, ErrorCode.ElementInvalid, "is recursive");
            Assert.NotNull(root.StandaloneModel);
        }

        [Fact]
        public void MergeIncludeOfItself_IsReported()
        {
            AddModel("selfmerge", "<model name=\"selfmerge\"><link name=\"l\"/>" + Inc("model://selfmerge", "", " merge=\"true\"") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://selfmerge"), Config());

            AssertError(errors, ErrorCode.ElementInvalid, "is recursive");
            Assert.Single(world.Models[0].Links);
        }

        [Fact]
        public void CycleDetection_DoesNotLeaveStateBehind()
        {
            AddModel("self", "<model name=\"self\"><link name=\"l\"/>" + Inc("model://self", "<name>again</name>") + "</model>");
            AddModel("fine", Box("fine"));

            for (int i = 0; i < 3; i++)
            {
                var (_, errors) = LoadWorld(Inc("model://self"), Config());
                AssertError(errors, ErrorCode.ElementInvalid, "is recursive");
            }

            // The same file can be included again afterwards, and as often as wanted side by side.
            var (world, errors2) = LoadWorld(Inc("model://fine") + Inc("model://fine", "<name>fine2</name>"), Config());
            AssertNoErrors(errors2);
            Assert.Equal(2, world.Models.Count);
        }

        [Fact]
        public void ChainOfIncludesBeyondTheDepthLimit_IsReported()
        {
            const int chain = 80;
            for (int i = 0; i < chain; i++)
            {
                var next = i + 1 < chain ? Inc("model://m" + (i + 1)) : "";
                AddModel("m" + i, "<model name=\"m" + i + "\"><link name=\"l\"/>" + next + "</model>");
            }

            var (_, errors) = LoadWorld(Inc("model://m0"), Config());

            AssertError(errors, ErrorCode.ElementInvalid, "levels deep");
        }

        [Fact]
        public void ChainOfIncludes_WithinTheDepthLimit_Resolves()
        {
            const int chain = 20;
            for (int i = 0; i < chain; i++)
            {
                var next = i + 1 < chain ? Inc("model://m" + (i + 1)) : "";
                AddModel("m" + i, "<model name=\"m" + i + "\"><link name=\"l\"/>" + next + "</model>");
            }

            var (world, errors) = LoadWorld(Inc("model://m0"), Config());

            AssertNoErrors(errors);
            var depth = 0;
            for (var m = world.Models[0]; m.Models.Count > 0; m = m.Models[0])
                depth++;
            Assert.Equal(chain - 1, depth);
        }

        [Fact]
        public void LoadsOnSeveralThreads_DoNotDisturbEachOther()
        {
            AddModel("self", "<model name=\"self\"><link name=\"l\"/>" + Inc("model://self", "<name>again</name>") + "</model>");
            AddModel("fine", Box("fine"));
            var config = Config();

            var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            {
                var cyclic = i % 2 == 0;
                var (world, errors) = LoadWorld(Inc(cyclic ? "model://self" : "model://fine"), config);
                return (cyclic, world, errors);
            })).ToArray();
            Task.WaitAll(tasks);

            foreach (var task in tasks)
            {
                var (cyclic, world, errors) = task.Result;
                Assert.Equal(cyclic, errors.Any(e => e.Message.Contains("is recursive")));
                Assert.Single(world.Models);
            }
        }

        // ---- Older SDF versions ------------------------------------------------------------------------------

        private const string OldModel16 =
            "<model name=\"arm\">" +
            "<link name=\"l1\"><pose>0 0 1 0 0 0</pose></link>" +
            "<link name=\"l2\"><pose frame=\"l1\">0 1 0 0 0 0</pose></link>" +
            "<joint name=\"j\" type=\"revolute\"><parent>l1</parent><child>l2</child>" +
            "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></joint>" +
            "</model>";

        private const string SameModelNative =
            "<model name=\"arm\">" +
            "<link name=\"l1\"><pose>0 0 1 0 0 0</pose></link>" +
            "<link name=\"l2\"><pose relative_to=\"l1\">0 1 0 0 0 0</pose></link>" +
            "<joint name=\"j\" type=\"revolute\"><parent>l1</parent><child>l2</child>" +
            "<axis><xyz expressed_in=\"__model__\">0 0 1</xyz></axis></joint>" +
            "</model>";

        [Fact]
        public void IncludedModelOfSdf16_IsConvertedBeforeUse()
        {
            AddModel("arm", OldModel16, "1.6");

            var (included, errors) = LoadWorld(Inc("model://arm"), Config());
            var (native, nativeErrors) = LoadWorld(SameModelNative, new ParserConfig());

            AssertNoErrors(errors);
            AssertNoErrors(nativeErrors);
            var arm = Assert.Single(included.Models);
            Assert.Equal("l1", arm.LinkByName("l2")!.PoseRelativeTo);
            Assert.Equal("__model__", arm.Joints[0].Axis!.XyzExpressedIn);
            Assert.Equal(native.Models[0].ToElement().ToString(), arm.ToElement().ToString());
        }

        [Fact]
        public void IncludedModelOfSdf16_MergedIntoAModel_MatchesTheNativeMerge()
        {
            AddModel("arm", OldModel16, "1.6");
            AddModel("armnative", SameModelNative);

            var (viaOld, errorsOld) = LoadModel("<link name=\"own\"/>" + Inc("model://arm", "<pose>1 0 0 0 0 0</pose>", " merge=\"true\""), Config());
            var (viaNew, errorsNew) = LoadModel("<link name=\"own\"/>" + Inc("model://armnative", "<pose>1 0 0 0 0 0</pose>", " merge=\"true\""), Config());

            AssertNoErrors(errorsOld);
            AssertNoErrors(errorsNew);
            Assert.Equal(viaNew.ToElement().ToString(), viaOld.ToElement().ToString());
            Assert.Equal("_merged__arm__model__", viaOld.Joints[0].Axis!.XyzExpressedIn);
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
        public void IncludedModel_OfAnyVersion_Loads(string version)
        {
            AddModel("old", "<model name=\"old\"><link name=\"base\"><pose>1 2 3 0 0 0</pose></link></model>", version);

            var (world, errors) = LoadWorld(Inc("model://old"), Config());

            AssertNoErrors(errors);
            var model = Assert.Single(world.Models);
            AssertPose(1, 2, 3, 0, 0, 0, model.Links[0].RawPose);
        }

        [Fact]
        public void OldWorld_IncludingANewModel_AndANewWorldIncludingOldOnes_Both_Work()
        {
            AddModel("old", Box("old", "old_link"), "1.5");
            AddModel("new", Box("new", "new_link"), "1.12");

            var (oldWorld, oldErrors) = LoadWorld(Inc("model://new"), Config(), "1.6");
            var (newWorld, newErrors) = LoadWorld(Inc("model://old"), Config(), "1.12");

            AssertNoErrors(oldErrors);
            AssertNoErrors(newErrors);
            Assert.Equal("new_link", oldWorld.Models[0].Links[0].Name);
            Assert.Equal("old_link", newWorld.Models[0].Links[0].Name);
        }

        [Fact]
        public void ModelConfigWithSeveralVersions_ConvertsTheChosenFile()
        {
            Write("multi/old.sdf", SdfDoc(OldModel16, "1.6"));
            Write("multi/new.sdf", SdfDoc(SameModelNative, "1.12"));
            Write("multi/model.config", ModelConfig("multi", ("1.6", "old.sdf"), ("1.12", "new.sdf")));

            var (world, errors) = LoadWorld(Inc("model://multi"), Config());

            AssertNoErrors(errors);
            Assert.Equal("__model__", world.Models[0].Joints[0].Axis!.XyzExpressedIn);
        }
    }
}
