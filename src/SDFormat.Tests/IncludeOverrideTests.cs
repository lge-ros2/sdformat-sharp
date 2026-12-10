// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// What an <include> puts on the entity it loads: <name>, <pose> (and relative_to), <static>,
// <placement_frame>, <plugin>; for models, actors and lights, in worlds and in models.

using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class IncludeOverrideTests : IncludeTestBase
    {
        private const string ActorBody =
            "<actor name=\"walker\"><pose>1 2 3 0 0 0</pose><skin><filename>skin.dae</filename></skin></actor>";

        private const string LightBody =
            "<light name=\"lamp\" type=\"point\"><pose relative_to=\"world\">1 2 10 0 0 0</pose></light>";

        // ---- <name> -------------------------------------------------------------------------------------

        [Fact]
        public void NoOverrides_KeepTheModelAsItIs()
        {
            AddModel("box", "<model name=\"box\"><static>true</static><pose>1 2 3 0 0 0.5</pose><link name=\"base\"/>" +
                "<plugin name=\"own\" filename=\"own.so\"/></model>");

            var (world, errors) = LoadWorld(Inc("model://box"), Config());

            AssertNoErrors(errors);
            var model = Assert.Single(world.Models);
            Assert.Equal("box", model.Name);
            Assert.True(model.Static);
            AssertPose(1, 2, 3, 0, 0, 0.5, model.RawPose);
            Assert.Equal("", model.PoseRelativeTo);
            Assert.Equal("", model.PlacementFrameName);
            Assert.Equal("own", Assert.Single(model.Plugins).Name);
            Assert.Equal("model://box", model.Uri);
        }

        [Fact]
        public void Name_ReplacesTheNameOfTheModel()
        {
            AddModel("box", Box("original"));

            var (world, errors) = LoadWorld(Inc("model://box", "<name>renamed</name>"), Config());

            AssertNoErrors(errors);
            var model = Assert.Single(world.Models);
            Assert.Equal("renamed", model.Name);
            Assert.Same(model, world.Models[0]);
            Assert.Equal("renamed", world.ModelByName("renamed")?.Name);
        }

        [Fact]
        public void TheSameModelIncludedTwice_WithDifferentNames_GivesTwoIndependentModels()
        {
            AddModel("box", Box("box", "base", "0 0 1 0 0 0"));

            var (world, errors) = LoadWorld(
                Inc("model://box", "<name>left</name><pose>0 1 0 0 0 0</pose>") +
                Inc("model://box", "<name>right</name><pose>0 -1 0 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal(2, world.Models.Count);
            Assert.NotSame(world.Models[0], world.Models[1]);
            Assert.NotSame(world.Models[0].Links[0], world.Models[1].Links[0]);
            Assert.Equal("left", world.Models[0].Name);
            Assert.Equal("right", world.Models[1].Name);
            AssertPose(0, 1, 0, 0, 0, 0, world.Models[0].RawPose);
            AssertPose(0, -1, 0, 0, 0, 0, world.Models[1].RawPose);
            Assert.All(world.Includes, i => Assert.True(i.IsResolved));
        }

        [Fact]
        public void TheSameModelIncludedTwice_WithTheSameName_IsADuplicateNameError()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("model://box") + Inc("model://box"), Config());

            AssertError(errors, ErrorCode.DuplicateName, "'box'");
            Assert.Single(errors);
            Assert.Equal(2, world.Models.Count);
        }

        [Fact]
        public void IncludedModel_CollidingWithAModelOfTheWorld_IsADuplicateNameError()
        {
            AddModel("box", Box("box"));

            var (_, errors) = LoadWorld(Box("box") + Inc("model://box"), Config());

            AssertError(errors, ErrorCode.DuplicateName, "'box'");
        }

        // ---- <pose> -------------------------------------------------------------------------------------

        [Fact]
        public void Pose_ReplacesThePoseOfTheModel()
        {
            AddModel("box", Box("box", "base", "5 5 5 0 0 0"));

            var (world, errors) = LoadWorld(Inc("model://box", "<pose>1 2 3 0.1 0.2 0.3</pose>"), Config());

            AssertNoErrors(errors);
            AssertPose(1, 2, 3, 0.1, 0.2, 0.3, world.Models[0].RawPose);
            Assert.Equal("", world.Models[0].PoseRelativeTo);
        }

        [Fact]
        public void IdentityPose_StillReplacesThePoseOfTheModel()
        {
            AddModel("box", Box("box", "base", "5 5 5 0 0 0"));

            var (world, errors) = LoadWorld(Inc("model://box", "<pose>0 0 0 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal(Pose3d.Zero, world.Models[0].RawPose);
            Assert.True(world.Includes[0].HasPose);
        }

        [Fact]
        public void NoPose_KeepsThePoseOfTheModel()
        {
            AddModel("box", Box("box", "base", "5 6 7 0 0 0"));

            var (world, errors) = LoadWorld(Inc("model://box", "<name>x</name>"), Config());

            AssertNoErrors(errors);
            AssertPose(5, 6, 7, 0, 0, 0, world.Models[0].RawPose);
            Assert.False(world.Includes[0].HasPose);
        }

        [Fact]
        public void Pose_RelativeTo_IsApplied_AndReplacesTheOneOfTheModel()
        {
            AddModel("box", Box("box"));
            AddModel("anchored", "<model name=\"anchored\"><link name=\"base\"/></model>");

            var (world, errors) = LoadWorld(
                "<frame name=\"anchor\"><pose>1 1 1 0 0 0</pose></frame>" +
                Inc("model://box", "<pose relative_to=\"anchor\">0 0 2 0 0 0</pose>") +
                Inc("model://anchored", "<pose>3 0 0 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            var box = world.ModelByName("box")!;
            AssertPose(0, 0, 2, 0, 0, 0, box.RawPose);
            Assert.Equal("anchor", box.PoseRelativeTo);
            Assert.Equal("", world.ModelByName("anchored")!.PoseRelativeTo);
        }

        [Fact]
        public void Pose_WithoutRelativeTo_ClearsTheRelativeToOfTheModel()
        {
            // A top level model has no relative_to, but a model coming from a nested position can.
            AddModel("box", "<model name=\"box\"><pose relative_to=\"somewhere\">1 0 0 0 0 0</pose><link name=\"base\"/></model>");

            var (world, errors) = LoadWorld(Inc("model://box", "<pose>2 0 0 0 0 0</pose>"), Config());

            Assert.NotNull(world);
            Assert.DoesNotContain(errors, e => e.Code == ErrorCode.UriLookup);
            Assert.Equal("", world.Models[0].PoseRelativeTo);
        }

        [Fact]
        public void Pose_InDegreesAndQuaternionForm_IsConverted()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(
                Inc("model://box", "<name>deg</name><pose degrees=\"true\">1 2 3 0 0 90</pose>") +
                Inc("model://box", "<name>quat</name><pose rotation_format=\"quat_xyzw\">1 2 3 0 0 0.7071067811865476 0.7071067811865476</pose>"),
                Config());

            AssertNoErrors(errors);
            AssertPose(1, 2, 3, 0, 0, System.Math.PI / 2, world.ModelByName("deg")!.RawPose);
            AssertPose(1, 2, 3, 0, 0, System.Math.PI / 2, world.ModelByName("quat")!.RawPose);
        }

        // ---- <static> -----------------------------------------------------------------------------------

        [Theory]
        [InlineData("true", "false", true)]
        [InlineData("false", "true", false)]
        [InlineData("true", "true", true)]
        [InlineData("false", "false", false)]
        public void Static_ReplacesTheStaticFlagOfTheModel(string override_, string original, bool expected)
        {
            AddModel("box", "<model name=\"box\"><static>" + original + "</static><link name=\"base\"/></model>");

            var (world, errors) = LoadWorld(Inc("model://box", "<static>" + override_ + "</static>"), Config());

            AssertNoErrors(errors);
            Assert.Equal(expected, world.Models[0].Static);
        }

        [Fact]
        public void NoStatic_KeepsTheStaticFlagOfTheModel()
        {
            AddModel("box", "<model name=\"box\"><static>true</static><link name=\"base\"/></model>");

            var (world, errors) = LoadWorld(Inc("model://box", "<name>b</name>"), Config());

            AssertNoErrors(errors);
            Assert.True(world.Models[0].Static);
        }

        // ---- <placement_frame> ----------------------------------------------------------------------------

        [Fact]
        public void PlacementFrame_IsSetOnTheModel()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(
                Inc("model://box", "<placement_frame>base</placement_frame><pose>1 2 3 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal("base", world.Models[0].PlacementFrameName);
            AssertPose(1, 2, 3, 0, 0, 0, world.Models[0].RawPose);
        }

        [Fact]
        public void PlacementFrame_WithoutPose_IsAnError_AndTheIncludeIsNotApplied()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("model://box", "<placement_frame>base</placement_frame>"), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid, "<pose> is required when specifying the placement_frame element");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
            Assert.Contains("<placement_frame>base</placement_frame>", world.ToElement().ToString());
        }

        [Fact]
        public void PlacementFrame_WithAnIdentityPose_IsFine()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(
                Inc("model://box", "<placement_frame>base</placement_frame><pose>0 0 0 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal("base", world.Models[0].PlacementFrameName);
        }

        [Fact]
        public void PlacementFrame_NamedRoot_IsAReservedName()
        {
            AddModel("box", Box("box"));

            var (_, errors) = LoadWorld(
                Inc("model://box", "<placement_frame>__root__</placement_frame><pose>1 0 0 0 0 0</pose>"), Config());

            AssertError(errors, ErrorCode.ReservedName, "'__root__' is reserved");
        }

        // ---- <plugin> -----------------------------------------------------------------------------------

        [Fact]
        public void Plugins_AreAddedAfterThoseOfTheModel()
        {
            AddModel("box", "<model name=\"box\"><link name=\"base\"/><plugin name=\"own\" filename=\"own.so\"/></model>");

            var (world, errors) = LoadWorld(Inc("model://box",
                "<plugin name=\"first\" filename=\"a.so\"><gain>3</gain></plugin><plugin name=\"second\" filename=\"b.so\"/>"), Config());

            AssertNoErrors(errors);
            var plugins = world.Models[0].Plugins;
            Assert.Equal(new[] { "own", "first", "second" }, plugins.Select(p => p.Name));
            Assert.Equal("a.so", plugins[1].Filename);
            Assert.Equal("gain", Assert.Single(plugins[1].Contents).Name);
        }

        [Fact]
        public void Plugins_OfOneInclude_DoNotLeakIntoAnotherOfTheSameModel()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(
                Inc("model://box", "<name>a</name><plugin name=\"p\" filename=\"p.so\"/>") +
                Inc("model://box", "<name>b</name>"), Config());

            AssertNoErrors(errors);
            Assert.Single(world.ModelByName("a")!.Plugins);
            Assert.Empty(world.ModelByName("b")!.Plugins);
        }

        // ---- Everything together --------------------------------------------------------------------------

        [Fact]
        public void AllOverridesTogether()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(Inc("model://box",
                "<name>all</name><static>true</static><placement_frame>base</placement_frame>" +
                "<pose relative_to=\"anchor\">1 2 3 0 0 0</pose><plugin name=\"p\" filename=\"p.so\"/>"), Config());

            AssertNoErrors(errors);
            var model = Assert.Single(world.Models);
            Assert.Equal("all", model.Name);
            Assert.True(model.Static);
            Assert.Equal("base", model.PlacementFrameName);
            Assert.Equal("anchor", model.PoseRelativeTo);
            AssertPose(1, 2, 3, 0, 0, 0, model.RawPose);
            Assert.Equal("p", Assert.Single(model.Plugins).Name);
        }

        [Fact]
        public void IncludeProperties_AreReadFromTheElement()
        {
            var (world, _) = LoadWorld(Inc("model://nothing",
                "<name>n</name><static>true</static><placement_frame>pf</placement_frame>" +
                "<pose relative_to=\"r\">1 2 3 0 0 0</pose><plugin name=\"p\" filename=\"p.so\"/>", " merge=\"true\""), Config());

            var include = Assert.Single(world.Includes);
            Assert.Equal("model://nothing", include.Uri);
            Assert.Equal("n", include.Name);
            Assert.True(include.Merge);
            Assert.True(include.Static);
            Assert.Equal("pf", include.PlacementFrame);
            Assert.True(include.HasPose);
            Assert.Equal("r", include.PoseRelativeTo);
            AssertPose(1, 2, 3, 0, 0, 0, include.RawPose);
            Assert.Equal("p", Assert.Single(include.Plugins).Name);
        }

        // ---- Actors and lights ------------------------------------------------------------------------------

        [Fact]
        public void Actor_IsAddedToTheWorld_WithNameAndPoseOverridden()
        {
            AddModel("walker", ActorBody);

            var (world, errors) = LoadWorld(
                Inc("model://walker") +
                Inc("model://walker", "<name>other</name><pose>7 8 9 0 0 0</pose><plugin name=\"p\" filename=\"p.so\"/>"), Config());

            AssertNoErrors(errors);
            Assert.Empty(world.Models);
            Assert.Equal(new[] { "walker", "other" }, world.Actors.Select(a => a.Name));
            AssertPose(1, 2, 3, 0, 0, 0, world.Actors[0].RawPose);
            Assert.Empty(world.Actors[0].Plugins);
            AssertPose(7, 8, 9, 0, 0, 0, world.Actors[1].RawPose);
            Assert.Equal("p", Assert.Single(world.Actors[1].Plugins).Name);
            Assert.Equal("skin.dae", world.Actors[1].SkinFilename);
            Assert.All(world.Includes, i => Assert.True(i.IsResolved));
        }

        [Fact]
        public void Light_IsAddedToTheWorld_WithNameAndPoseOverridden()
        {
            AddModel("lamp", LightBody);

            var (world, errors) = LoadWorld(
                Inc("model://lamp") +
                Inc("model://lamp", "<name>other</name><pose>4 5 6 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "lamp", "other" }, world.Lights.Select(l => l.Name));
            AssertPose(1, 2, 10, 0, 0, 0, world.Lights[0].RawPose);
            Assert.Equal("world", world.Lights[0].PoseRelativeTo);
            AssertPose(4, 5, 6, 0, 0, 0, world.Lights[1].RawPose);
            Assert.Equal("", world.Lights[1].PoseRelativeTo);
            Assert.Equal(LightType.Point, world.Lights[1].Type);
        }

        [Fact]
        public void StaticAndPlugins_AreIgnoredForLights()
        {
            AddModel("lamp", LightBody);

            var (world, errors) = LoadWorld(Inc("model://lamp", "<static>true</static>"), Config());

            AssertNoErrors(errors);
            Assert.Single(world.Lights);
        }

        [Fact]
        public void Light_IncludedInAModel_IsNotAModel()
        {
            AddModel("lamp", LightBody);

            var (model, errors) = LoadModel("<link name=\"base\"/>" + Inc("model://lamp"), Config());

            AssertError(errors, ErrorCode.ElementInvalid, "did not resolve to a model for nesting");
            Assert.Empty(model.Models);
            Assert.False(model.Includes[0].IsResolved);
        }

        [Fact]
        public void Merge_OfAnActorOrLight_IsUnsupported()
        {
            AddModel("walker", ActorBody);
            AddModel("lamp", LightBody);

            var (world, errors) = LoadWorld(
                Inc("model://walker", "", " merge=\"true\"") + Inc("model://lamp", "", " merge=\"true\""), Config());

            Assert.Equal(2, errors.Count(e => e.Code == ErrorCode.MergeIncludeUnsupported &&
                e.Message == "Merge-include is only supported for included models"));
            Assert.Empty(world.Actors);
            Assert.Empty(world.Lights);
            Assert.All(world.Includes, i => Assert.False(i.IsResolved));
        }

        // ---- Includes inside a model ------------------------------------------------------------------------

        [Fact]
        public void Include_InsideAModel_IsANestedModel_WithOverrides()
        {
            AddModel("wheel", Box("wheel", "rim", "0 0 0 0 0 0", "<plugin name=\"own\" filename=\"o.so\"/>"));

            var (model, errors) = LoadModel("<link name=\"chassis\"/>" +
                Inc("model://wheel", "<name>front_left</name><pose>1 1 0 0 0 0</pose><static>true</static><plugin name=\"p\" filename=\"p.so\"/>") +
                Inc("model://wheel", "<name>front_right</name><pose>1 -1 0 0 0 0</pose>"), Config());

            AssertNoErrors(errors);
            Assert.Equal("chassis", Assert.Single(model.Links).Name);
            Assert.Equal(new[] { "front_left", "front_right" }, model.Models.Select(m => m.Name));
            var left = model.Models[0];
            AssertPose(1, 1, 0, 0, 0, 0, left.RawPose);
            Assert.True(left.Static);
            Assert.Equal(new[] { "own", "p" }, left.Plugins.Select(p => p.Name));
            Assert.Equal("rim", Assert.Single(left.Links).Name);
            Assert.False(model.Models[1].Static);
            Assert.Equal(2, model.Includes.Count);
            Assert.All(model.Includes, i => Assert.True(i.IsResolved));
        }

        [Fact]
        public void Include_InsideAModel_WithTheNameOfALink_IsADuplicateNameError()
        {
            AddModel("wheel", Box("wheel"));

            var (_, errors) = LoadModel("<link name=\"wheel\"/>" + Inc("model://wheel"), Config());

            AssertError(errors, ErrorCode.DuplicateName, "'wheel'");
        }
    }
}
