// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// <include merge="true"> (libsdformat's insertIncludedElement): the children of the included model are
// moved into the parent, the proxy frame "_merged__<name>__model__" stands for the merged model's frame,
// and what referred to __model__ refers to the proxy now.

using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class IncludeMergeTests : IncludeTestBase
    {
        private const string Merge = " merge=\"true\"";

        // A small robot: a chassis (canonical link), a wheel on a joint, a frame, a plugin and flags that must
        // not be merged.
        private const string RobotBody =
            "<model name=\"robot\" canonical_link=\"chassis\">" +
            "  <static>true</static><self_collide>true</self_collide>" +
            "  <pose>0 0 0.5 0 0 0</pose>" +
            "  <link name=\"chassis\"><pose>1 0 0 0 0 0</pose></link>" +
            "  <link name=\"wheel\"><pose relative_to=\"chassis\">0 1 0 0 0 0</pose></link>" +
            "  <link name=\"pinned\"><pose relative_to=\"__model__\">0 0 2 0 0 0</pose></link>" +
            "  <joint name=\"wheel_joint\" type=\"revolute\">" +
            "    <parent>chassis</parent><child>wheel</child>" +
            "    <pose relative_to=\"__model__\">0 1 0 0 0 0</pose>" +
            "    <axis><xyz expressed_in=\"__model__\">0 0 1</xyz></axis>" +
            "  </joint>" +
            "  <joint name=\"anchor_joint\" type=\"fixed\"><parent>__model__</parent><child>chassis</child></joint>" +
            "  <joint name=\"plain_joint\" type=\"fixed\"><parent>chassis</parent><child>pinned</child></joint>" +
            "  <frame name=\"sensor_frame\"><pose>0 0 0.3 0 0 0</pose></frame>" +
            "  <frame name=\"fixed_frame\" attached_to=\"wheel\"><pose relative_to=\"__model__\">1 1 1 0 0 0</pose></frame>" +
            "  <model name=\"payload\"><link name=\"cargo\"/></model>" +
            "  <plugin name=\"drive\" filename=\"drive.so\"/>" +
            "</model>";

        private static string ProxyOf(string modelName) => "_merged__" + modelName + "__model__";

        // ---- Into a model --------------------------------------------------------------------------------

        [Fact]
        public void IntoAModel_TheChildrenOfTheIncludedModelAreMovedIntoTheParent()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "<name>r</name>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "own", "chassis", "wheel", "pinned" }, model.Links.Select(l => l.Name));
            Assert.Equal(new[] { "wheel_joint", "anchor_joint", "plain_joint" }, model.Joints.Select(j => j.Name));
            Assert.Equal(new[] { ProxyOf("r"), "sensor_frame", "fixed_frame" }, model.Frames.Select(f => f.Name));
            Assert.Equal("payload", Assert.Single(model.Models).Name);
            Assert.Equal("drive", Assert.Single(model.Plugins).Name);
            Assert.True(Assert.Single(model.Includes).IsResolved);
        }

        [Fact]
        public void IntoAModel_TheMergedModelIsNotANestedModel()
        {
            AddModel("robot", RobotBody);

            var (model, _) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "", Merge), Config());

            Assert.DoesNotContain(model.Models, m => m.Name == "robot");
        }

        [Fact]
        public void IntoAModel_ThePropertiesOfTheMergedModelAreNotMerged()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "<static>true</static>", Merge), Config());

            AssertNoErrors(errors);
            Assert.False(model.Static);
            Assert.False(model.SelfCollide);
            Assert.Equal("", model.CanonicalLinkName);
            Assert.Equal(Pose3d.Zero, model.RawPose);
        }

        [Fact]
        public void IntoAModel_ProxyFrameIsAttachedToTheCanonicalLink_AtThePoseOfTheInclude()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<name>r</name><pose>100 0 0 0 0 0.5</pose>", Merge), Config());

            AssertNoErrors(errors);
            var proxy = model.FrameByName(ProxyOf("r"))!;
            Assert.Equal("chassis", proxy.AttachedTo);
            AssertPose(100, 0, 0, 0, 0, 0.5, proxy.RawPose);
            Assert.Equal("__model__", proxy.PoseRelativeTo);
        }

        [Fact]
        public void IntoAModel_WithoutPose_ProxyFrameTakesThePoseOfTheIncludedModel()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "", Merge), Config());

            AssertNoErrors(errors);
            AssertPose(0, 0, 0.5, 0, 0, 0, model.FrameByName(ProxyOf("robot"))!.RawPose);
        }

        [Fact]
        public void IntoAModel_PoseRelativeTo_IsTheFrameOfTheProxyFrame()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<pose relative_to=\"own\">1 0 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("own", model.FrameByName(ProxyOf("robot"))!.PoseRelativeTo);
        }

        [Fact]
        public void IntoAModel_NameOverride_NamesTheProxyFrame()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "<name>renamed</name>", Merge), Config());

            AssertNoErrors(errors);
            Assert.NotNull(model.FrameByName("_merged__renamed__model__"));
            Assert.Null(model.FrameByName(ProxyOf("robot")));
        }

        [Fact]
        public void IntoAModel_WhatWasRelativeToTheModelFrame_IsRelativeToTheProxyFrame()
        {
            AddModel("robot", RobotBody);
            var proxy = ProxyOf("robot");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "", Merge), Config());

            AssertNoErrors(errors);

            // A link without relative_to is relative to the model frame; with an explicit frame it keeps it.
            Assert.Equal(proxy, model.LinkByName("chassis")!.PoseRelativeTo);
            Assert.Equal(proxy, model.LinkByName("pinned")!.PoseRelativeTo);
            Assert.Equal("chassis", model.LinkByName("wheel")!.PoseRelativeTo);
            Assert.Equal("", model.LinkByName("own")!.PoseRelativeTo);

            // The same for nested models.
            Assert.Equal(proxy, model.ModelByName("payload")!.PoseRelativeTo);

            // Frames: attached_to (empty or __model__) and pose relative_to (__model__).
            Assert.Equal(proxy, model.FrameByName("sensor_frame")!.AttachedTo);
            Assert.Equal("", model.FrameByName("sensor_frame")!.PoseRelativeTo);
            Assert.Equal("wheel", model.FrameByName("fixed_frame")!.AttachedTo);
            Assert.Equal(proxy, model.FrameByName("fixed_frame")!.PoseRelativeTo);

            // Joints: pose relative_to, parent and child, axis expressed_in.
            var wheelJoint = model.JointByName("wheel_joint")!;
            Assert.Equal(proxy, wheelJoint.PoseRelativeTo);
            Assert.Equal("chassis", wheelJoint.ParentName);
            Assert.Equal("wheel", wheelJoint.ChildName);
            Assert.Equal(proxy, wheelJoint.Axis!.XyzExpressedIn);
            Assert.Equal(proxy, model.JointByName("anchor_joint")!.ParentName);
            Assert.Equal("chassis", model.JointByName("anchor_joint")!.ChildName);
            Assert.Equal("", model.JointByName("plain_joint")!.PoseRelativeTo);
        }

        [Fact]
        public void IntoAModel_PosesOfTheMergedChildren_AreKept()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "", Merge), Config());

            AssertNoErrors(errors);
            AssertPose(1, 0, 0, 0, 0, 0, model.LinkByName("chassis")!.RawPose);
            AssertPose(0, 1, 0, 0, 0, 0, model.LinkByName("wheel")!.RawPose);
            AssertPose(0, 0, 0.3, 0, 0, 0, model.FrameByName("sensor_frame")!.RawPose);
        }

        [Fact]
        public void IntoAModel_ProxyFrameAttachesToTheFirstLink_WhenThereIsNoCanonicalLink()
        {
            AddModel("plain", "<model name=\"plain\"><link name=\"first\"/><link name=\"second\"/></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://plain", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("first", model.FrameByName(ProxyOf("plain"))!.AttachedTo);
        }

        [Fact]
        public void IntoAModel_ProxyFrameAttachesToTheLinkOfANestedModel_WhenThereAreNoLinks()
        {
            AddModel("shell", "<model name=\"shell\"><model name=\"inner\"><link name=\"core\"/></model></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://shell", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("inner::core", model.FrameByName(ProxyOf("shell"))!.AttachedTo);
            Assert.Equal("inner", Assert.Single(model.Models).Name);
        }

        [Fact]
        public void IntoAModel_ACanonicalLinkOfANestedModel_IsKeptAsWritten()
        {
            AddModel("shell", "<model name=\"shell\" canonical_link=\"inner::core\"><model name=\"inner\"><link name=\"core\"/></model></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://shell", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("inner::core", model.FrameByName(ProxyOf("shell"))!.AttachedTo);
        }

        [Fact]
        public void IntoAModel_PluginsOfTheInclude_AreMergedToo()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<plugin name=\"extra\" filename=\"extra.so\"/>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "drive", "extra" }, model.Plugins.Select(p => p.Name));
        }

        [Fact]
        public void IntoAModel_TwoModelsWithDistinctNames_MergeSideBySide()
        {
            AddModel("left", "<model name=\"left\"><link name=\"left_base\"/></model>");
            AddModel("right", "<model name=\"right\"><link name=\"right_base\"/></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://left", "<pose>0 1 0 0 0 0</pose>", Merge) +
                Inc("model://right", "<pose>0 -1 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "own", "left_base", "right_base" }, model.Links.Select(l => l.Name));
            Assert.Equal(new[] { ProxyOf("left"), ProxyOf("right") }, model.Frames.Select(f => f.Name));
            Assert.Equal("left_base", model.FrameByName(ProxyOf("left"))!.AttachedTo);
            Assert.Equal(ProxyOf("right"), model.LinkByName("right_base")!.PoseRelativeTo);
        }

        // ---- Placement frame -----------------------------------------------------------------------------

        [Fact]
        public void PlacementFrame_ThePoseOfTheIncludePlacesThePlacementFrame()
        {
            // The placement frame is the link "top", 2 m above the model origin: placing it at z = 5 puts the
            // model frame at z = 3.
            AddModel("tower", "<model name=\"tower\"><link name=\"base\"/><link name=\"top\"><pose>0 0 2 0 0 0</pose></link></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://tower",
                "<placement_frame>top</placement_frame><pose>1 0 5 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            AssertPose(1, 0, 3, 0, 0, 0, model.FrameByName(ProxyOf("tower"))!.RawPose);
        }

        [Fact]
        public void PlacementFrame_WithARotatedFrame_InvertsTheRotationToo()
        {
            AddModel("tilted", "<model name=\"tilted\"><link name=\"base\"/>" +
                "<link name=\"top\"><pose>1 0 0 0 0 1.5707963267948966</pose></link></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://tilted",
                "<placement_frame>top</placement_frame><pose>0 0 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            // X_RM = X_RP * X_MP^-1 with X_MP = (1 0 0, yaw 90 deg): the model frame sits at (0, 1, 0), yaw -90 deg.
            AssertPose(0, 1, 0, 0, 0, -System.Math.PI / 2, model.FrameByName(ProxyOf("tilted"))!.RawPose);
        }

        [Fact]
        public void PlacementFrame_CanBeAFrameAJointOrANestedLink()
        {
            AddModel("rig", "<model name=\"rig\"><link name=\"base\"/><link name=\"arm\"><pose>0 0 1 0 0 0</pose></link>" +
                "<joint name=\"j\" type=\"fixed\"><parent>base</parent><child>arm</child><pose>0 0 0.5 0 0 0</pose></joint>" +
                "<frame name=\"tool\" attached_to=\"arm\"><pose>0.5 0 0 0 0 0</pose></frame>" +
                "<model name=\"sub\"><pose>2 0 0 0 0 0</pose><link name=\"sublink\"><pose>0 3 0 0 0 0</pose></link></model></model>");

            (Model model, List<SdfError> errors) Place(string frame) => LoadModel("<link name=\"own\"/>" +
                Inc("model://rig", "<placement_frame>" + frame + "</placement_frame><pose>0 0 0 0 0 0</pose>", Merge), Config());

            var (model, errors) = Place("tool");
            AssertNoErrors(errors);
            AssertPose(-0.5, 0, -1, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);

            // A joint is relative to its child by default.
            (model, errors) = Place("j");
            AssertNoErrors(errors);
            AssertPose(0, 0, -1.5, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);

            (model, errors) = Place("sub::sublink");
            AssertNoErrors(errors);
            AssertPose(-2, -3, 0, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);

            (model, errors) = Place("sub");
            AssertNoErrors(errors);
            AssertPose(-2, 0, 0, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);

            (model, errors) = Place("__model__");
            AssertNoErrors(errors);
            AssertPose(0, 0, 0, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);
        }

        [Theory]
        [InlineData("nowhere")]
        [InlineData("sub::nowhere")]
        [InlineData("nomodel::link")]
        public void PlacementFrame_ThatDoesNotExist_IsAnError(string frame)
        {
            AddModel("rig", "<model name=\"rig\"><link name=\"base\"/><model name=\"sub\"><link name=\"x\"/></model></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://rig",
                "<placement_frame>" + frame + "</placement_frame><pose>1 0 0 0 0 0</pose>", Merge), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid, $"placement_frame [{frame}] does not exist in model [rig]");
            AssertPose(1, 0, 0, 0, 0, 0, model.FrameByName(ProxyOf("rig"))!.RawPose);
        }

        [Fact]
        public void PlacementFrame_WithACycleOfFrames_IsAnError_AndDoesNotHang()
        {
            AddModel("loop", "<model name=\"loop\"><link name=\"base\"/>" +
                "<frame name=\"a\"><pose relative_to=\"b\">1 0 0 0 0 0</pose></frame>" +
                "<frame name=\"b\"><pose relative_to=\"a\">1 0 0 0 0 0</pose></frame></model>");

            var (_, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://loop",
                "<placement_frame>a</placement_frame><pose>1 0 0 0 0 0</pose>", Merge), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid);
        }

        // ---- Into a world --------------------------------------------------------------------------------

        private const string WorldMergeBody =
            "<model name=\"scenery\">" +
            "  <model name=\"tree\"><link name=\"trunk\"/></model>" +
            "  <model name=\"rock\"><link name=\"stone\"/></model>" +
            "  <frame name=\"F1\"/>" +
            "  <joint name=\"J1\" type=\"fixed\"><parent>tree</parent><child>rock</child></joint>" +
            "  <plugin name=\"wind\" filename=\"wind.so\"/>" +
            "</model>";

        [Fact]
        public void IntoAWorld_ModelsFramesJointsAndPluginsAreMerged()
        {
            AddModel("scenery", WorldMergeBody);

            var (world, errors) = LoadWorld(Inc("model://scenery", "<pose>100 0 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal(new[] { "tree", "rock" }, world.Models.Select(m => m.Name));
            Assert.Equal(new[] { ProxyOf("scenery"), "F1" }, world.Frames.Select(f => f.Name));
            Assert.Equal("J1", Assert.Single(world.Joints).Name);
            Assert.Equal("wind", Assert.Single(world.Plugins).Name);
            Assert.True(Assert.Single(world.Includes).IsResolved);
        }

        [Fact]
        public void IntoAWorld_ProxyFrameIsRelativeToTheWorld_AndTheChildrenToTheProxyFrame()
        {
            AddModel("scenery", WorldMergeBody);
            var proxy = ProxyOf("scenery");

            var (world, errors) = LoadWorld(Inc("model://scenery", "<pose>100 0 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            var frame = world.Frames.Single(f => f.Name == proxy);
            AssertPose(100, 0, 0, 0, 0, 0, frame.RawPose);
            Assert.Equal("world", frame.PoseRelativeTo);
            Assert.Equal("tree::trunk", frame.AttachedTo);
            Assert.Equal(proxy, world.ModelByName("tree")!.PoseRelativeTo);
            Assert.Equal(proxy, world.ModelByName("rock")!.PoseRelativeTo);
            Assert.Equal(proxy, world.Frames.Single(f => f.Name == "F1").AttachedTo);
        }

        [Fact]
        public void IntoAWorld_PoseRelativeTo_IsTheFrameOfTheProxyFrame()
        {
            AddModel("scenery", WorldMergeBody);

            var (world, errors) = LoadWorld("<frame name=\"site\"><pose>5 5 0 0 0 0</pose></frame>" +
                Inc("model://scenery", "<pose relative_to=\"site\">1 0 0 0 0 0</pose>", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("site", world.Frames.Single(f => f.Name == ProxyOf("scenery")).PoseRelativeTo);
        }

        [Fact]
        public void IntoAWorld_LinksAndGrippers_AreNotSupported()
        {
            AddModel("robot", RobotBody);

            var (world, errors) = LoadWorld(Inc("model://robot", "", Merge), Config());

            var unsupported = errors.Where(e => e.Code == ErrorCode.MergeIncludeUnsupported).ToList();
            Assert.Equal(3, unsupported.Count);
            Assert.All(unsupported, e =>
                Assert.Equal("Merge-include for <world> does not support element of type link in included model", e.Message));
            Assert.Empty(world.Models.Where(m => m.Links.Count > 0 && m.Name == "robot"));

            // What can be merged still is.
            Assert.Equal("payload", Assert.Single(world.Models).Name);
            Assert.Equal(3, world.Joints.Count);
        }

        [Fact]
        public void IntoAWorld_ModelWithGrippers_ReportsThemAsUnsupported()
        {
            AddModel("hand", "<model name=\"hand\"><link name=\"palm\"/><link name=\"finger\"/>" +
                "<gripper name=\"g\"><gripper_link>finger</gripper_link><palm_link>palm</palm_link></gripper></model>");

            var (_, errors) = LoadWorld(Inc("model://hand", "", Merge), Config());

            AssertError(errors, ErrorCode.MergeIncludeUnsupported, "does not support element of type gripper");
        }

        [Fact]
        public void IntoAModel_Grippers_AreMerged()
        {
            AddModel("hand", "<model name=\"hand\"><link name=\"palm\"/><link name=\"finger\"/>" +
                "<gripper name=\"g\"><gripper_link>finger</gripper_link><palm_link>palm</palm_link></gripper></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://hand", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("g", Assert.Single(model.Grippers).Name);
        }

        // ---- Errors --------------------------------------------------------------------------------------

        [Fact]
        public void Merge_OfAFileWithoutAModel_IsNotSupported()
        {
            Write("justworld/model.sdf", SdfDoc("<world name=\"other\"><model name=\"inner\"><link name=\"l\"/></model></world>"));
            Write("justworld/model.config", ModelConfig("justworld", ("1.12", "model.sdf")));

            var (world, errors) = LoadWorld(Inc("model://justworld", "", Merge), Config());

            AssertError(errors, ErrorCode.ElementMissing, "Failed to find top level");
            Assert.Empty(world.Models);
            Assert.False(world.Includes[0].IsResolved);
        }

        [Fact]
        public void Merge_WithAnUnresolvableUri_IsKept()
        {
            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://nothing", "", Merge), Config());

            AssertError(errors, ErrorCode.UriLookup);
            Assert.False(model.Includes[0].IsResolved);
            Assert.Contains("merge='true'", model.ToElement().ToString());
        }

        [Fact]
        public void Merge_WithPlacementFrameButNoPose_IsAnError()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<placement_frame>wheel</placement_frame>", Merge), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid, "<pose> is required");
            Assert.Single(model.Links);
            Assert.False(model.Includes[0].IsResolved);
        }

        [Fact]
        public void Merge_OfAnActorIntoAModel_IsNotSupported()
        {
            AddModel("walker", "<actor name=\"walker\"><skin><filename>s.dae</filename></skin></actor>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://walker", "", Merge), Config());

            AssertError(errors, ErrorCode.MergeIncludeUnsupported, "Merge-include is only supported for included models");
            Assert.Empty(model.Models);
            Assert.False(model.Includes[0].IsResolved);
        }

        [Fact]
        public void Merge_WithPlacementFrameButNoPose_IntoAWorld_IsAnError()
        {
            AddModel("scenery", WorldMergeBody);

            var (world, errors) = LoadWorld(Inc("model://scenery", "<placement_frame>tree</placement_frame>", Merge), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid, "<pose> is required");
            Assert.Empty(world.Models);
            Assert.Empty(world.Frames);
        }

        [Fact]
        public void NestedInclude_WithPlacementFrameButNoPose_IsAnError()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<placement_frame>wheel</placement_frame>"), Config());

            AssertError(errors, ErrorCode.ModelPlacementFrameInvalid, "<pose> is required");
            Assert.Empty(model.Models);
            Assert.False(model.Includes[0].IsResolved);
        }

        [Fact]
        public void IntoAModel_ChildOfAJointAtTheModelFrame_AndTheSecondAxis_AreRetargeted()
        {
            AddModel("rig", "<model name=\"rig\"><link name=\"arm\"/>" +
                "<joint name=\"hinge\" type=\"universal\"><parent>arm</parent><child>__model__</child>" +
                "<axis><xyz expressed_in=\"arm\">0 0 1</xyz></axis>" +
                "<axis2><xyz expressed_in=\"__model__\">1 0 0</xyz></axis2></joint></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://rig", "", Merge), Config());

            AssertNoErrors(errors);
            var joint = model.JointByName("hinge")!;
            Assert.Equal("arm", joint.ParentName);
            Assert.Equal(ProxyOf("rig"), joint.ChildName);
            Assert.Equal("arm", joint.Axis!.XyzExpressedIn);
            Assert.Equal(ProxyOf("rig"), joint.Axis2!.XyzExpressedIn);
        }

        [Fact]
        public void IntoAModel_ModelWithoutLinks_GetsAProxyFrameWithoutAttachment()
        {
            AddModel("empty", "<model name=\"empty\"><frame name=\"f\"/></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://empty", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal("", model.FrameByName(ProxyOf("empty"))!.AttachedTo);
            Assert.Equal(ProxyOf("empty"), model.FrameByName("f")!.AttachedTo);
        }

        // ---- Name collisions -----------------------------------------------------------------------------

        [Fact]
        public void NameCollision_OfAMergedLinkAndALinkOfTheParent_IsADuplicateNameError()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"chassis\"/>" + Inc("model://robot", "", Merge), Config());

            var error = AssertError(errors, ErrorCode.DuplicateName, "'chassis'");
            Assert.Single(errors);
            Assert.NotNull(error);
            Assert.Equal(2, model.Links.Count(l => l.Name == "chassis"));
        }

        [Theory]
        [InlineData("<joint name=\"wheel_joint\" type=\"fixed\"><parent>own</parent><child>own</child></joint>")]
        [InlineData("<frame name=\"sensor_frame\"/>")]
        [InlineData("<model name=\"payload\"><link name=\"x\"/></model>")]
        [InlineData("<link name=\"wheel_joint\"/>")]
        public void NameCollision_AcrossKindsOfElements_IsADuplicateNameError(string parentChild)
        {
            AddModel("robot", RobotBody);

            var (_, errors) = LoadModel("<link name=\"own\"/>" + parentChild + Inc("model://robot", "", Merge), Config());

            AssertError(errors, ErrorCode.DuplicateName);
        }

        [Fact]
        public void NameCollision_MergingTheSameModelTwice_CollidesOnTheProxyFrameAndTheLinks()
        {
            AddModel("robot", RobotBody);

            var (_, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "", Merge) + Inc("model://robot", "", Merge), Config());

            AssertError(errors, ErrorCode.DuplicateName, "'" + ProxyOf("robot") + "'");
            AssertError(errors, ErrorCode.DuplicateName, "'chassis'");
        }

        [Fact]
        public void NameCollision_MergingTheSameModelTwiceWithNewNames_StillCollidesOnTheChildren()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<name>a</name>", Merge) + Inc("model://robot", "<name>b</name>", Merge), Config());

            Assert.DoesNotContain(errors, e => e.Message.Contains("_merged__"));
            AssertError(errors, ErrorCode.DuplicateName, "'chassis'");
            Assert.NotNull(model.FrameByName(ProxyOf("a")));
            Assert.NotNull(model.FrameByName(ProxyOf("b")));
        }

        [Fact]
        public void NameCollision_MergedModelIntoAWorldWithTheSameModelName_IsADuplicateNameError()
        {
            AddModel("scenery", WorldMergeBody);

            var (_, errors) = LoadWorld(Box("tree") + Inc("model://scenery", "", Merge), Config());

            AssertError(errors, ErrorCode.DuplicateName, "'tree'");
        }

        [Fact]
        public void NoCollision_WhenTheNamesDiffer()
        {
            AddModel("scenery", WorldMergeBody);

            var (world, errors) = LoadWorld(Box("tree2") + Inc("model://scenery", "", Merge), Config());

            AssertNoErrors(errors);
            Assert.Equal(3, world.Models.Count);
        }

        // ---- Merge versus nesting --------------------------------------------------------------------------

        [Fact]
        public void MergeVersusNested_TheSameModelEndsUpInDifferentPlaces()
        {
            AddModel("robot", RobotBody);

            var (merged, mergedErrors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot", "", Merge), Config());
            var (nested, nestedErrors) = LoadModel("<link name=\"own\"/>" + Inc("model://robot"), Config());

            AssertNoErrors(mergedErrors);
            AssertNoErrors(nestedErrors);

            Assert.Equal(4, merged.Links.Count);
            Assert.Single(nested.Links);
            Assert.DoesNotContain(merged.Models, m => m.Name == "robot");
            var robot = Assert.Single(nested.Models);
            Assert.Equal("robot", robot.Name);
            Assert.Equal(3, robot.Links.Count);
            Assert.Empty(nested.Frames);
            AssertPose(0, 0, 0.5, 0, 0, 0, robot.RawPose);
        }

        [Fact]
        public void MergedAndNestedIncludes_OfTheSameFile_AreIndependentObjects()
        {
            AddModel("robot", RobotBody);

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "", Merge) + Inc("model://robot", "<name>second</name>"), Config());

            AssertNoErrors(errors);
            var nested = model.ModelByName("second")!;
            Assert.NotSame(model.LinkByName("chassis"), nested.LinkByName("chassis"));
            Assert.Equal("", nested.LinkByName("chassis")!.PoseRelativeTo);
            Assert.Equal(ProxyOf("robot"), model.LinkByName("chassis")!.PoseRelativeTo);
        }
    }
}
