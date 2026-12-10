// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The 1.7 -> 1.8 <unflatten/> rule (sdf/1.8/1_7.convert): "A::B::link" flattened names under a
// world's models become real nested <model>s again. Ported behavior of Converter::Unflatten,
// FindNewModelElements and UpdatePose in libsdformat 16.1.0, including every error path
// (upstream SDF_ASSERTs throw; here they are recoverable SdfError(ConversionError)).

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class ConverterUnflattenTests
    {
        private static (Element Doc, Element Top, List<SdfError> Errors) Flat(string body, string topAttrs = "")
        {
            var doc = Raw($"<sdf version='1.7'><world name='w'><model name='top'{topAttrs}>{body}</model></world></sdf>");
            var errors = Converter.Convert(doc, "1.8");
            return (doc, doc.At("world/model[top]"), errors);
        }

        private static void AssertUnflattened(string flatBody, string expectedTopXml)
        {
            var (_, top, errors) = Flat(flatBody);
            Assert.Empty(errors);
            AssertTree(expectedTopXml, top);
        }

        private static int CountAll(Element e) => 1 + e.Children.Sum(CountAll);

        // ============================================================ the upstream sample

        // test/sdf/flattened_test_nested_model_with_frames.sdf (libsdformat 16.1.0), version 1.7
        private const string UpstreamFlattened = @"<sdf version='1.7'>
  <world name=""default"">
    <model name='test_nested_model_with_frames'>
      <frame name='test_model_with_frames::__model__' attached_to='test_model_with_frames::L1'>
        <pose relative_to='__model__'>0 10 0 1.5708 -0 0</pose>
      </frame>
      <frame name='test_model_with_frames::F1' attached_to='test_model_with_frames::__model__'>
        <pose>0 0 0 1.5708 -0 0</pose>
      </frame>
      <frame name='test_model_with_frames::F2' attached_to='test_model_with_frames::__model__'>
        <pose relative_to='test_model_with_frames::F1'>0 0 0 0 0.785398 0</pose>
      </frame>
      <link name='test_model_with_frames::L1'>
        <pose relative_to='test_model_with_frames::F1'>0 0 0 0 -0 0</pose>
        <visual name='V1'>
          <pose relative_to='test_model_with_frames::F2'>0 0 0 0 -0 0</pose>
          <geometry><sphere><radius>1</radius></sphere></geometry>
        </visual>
        <collision name='C1'>
          <pose relative_to='test_model_with_frames::__model__'>0 0 0 0 -0 0</pose>
          <geometry><sphere><radius>1</radius></sphere></geometry>
        </collision>
      </link>
      <link name='test_model_with_frames::L2'>
        <pose relative_to='test_model_with_frames::F1'>1 0 0 0 -0 0</pose>
      </link>
      <link name='test_model_with_frames::L3'>
        <pose relative_to='test_model_with_frames::L2'>0 1 0 0 -0 0</pose>
      </link>
      <link name='test_model_with_frames::L4'>
        <pose relative_to='test_model_with_frames::__model__'>0 0 1 0 -0 0</pose>
      </link>
      <joint name='test_model_with_frames::J1' type='universal'>
        <pose relative_to='test_model_with_frames::L1'>0 0 0 0 -0 0</pose>
        <parent>test_model_with_frames::L1</parent>
        <child>test_model_with_frames::L2</child>
        <axis>
          <xyz expressed_in='test_model_with_frames::F2'>0 0 1</xyz>
          <limit><lower>-1e+16</lower><upper>1e+16</upper></limit>
        </axis>
        <axis2>
          <xyz expressed_in='test_model_with_frames::F2'>1 0 0</xyz>
          <limit/>
        </axis2>
      </joint>
      <joint name='test_model_with_frames::J2' type='revolute'>
        <pose>0 0 1 0 -0 0</pose>
        <parent>test_model_with_frames::L2</parent>
        <child>test_model_with_frames::L3</child>
        <axis>
          <xyz expressed_in='test_model_with_frames::__model__'>0 0 1</xyz>
          <limit><lower>-1e+16</lower><upper>1e+16</upper></limit>
        </axis>
      </joint>
      <joint name='test_model_with_frames::J3' type='fixed'>
        <pose relative_to='test_model_with_frames::__model__'>1 0 1 0 -0 0</pose>
        <parent>test_model_with_frames::L3</parent>
        <child>test_model_with_frames::L4</child>
      </joint>
      <model name='test_model_with_frames::M2'>
        <pose relative_to='test_model_with_frames::F1'>1 0 0 0 -0 0</pose>
        <link name='L5'>
          <pose>1 0 0 0 -0 0</pose>
        </link>
      </model>
    </model>
  </world>
</sdf>";

        [Fact]
        public void Upstream_FlattenedNestedModelWithFrames()
        {
            var doc = Raw(UpstreamFlattened);
            var errors = Converter.Convert(doc, "1.8");
            Assert.Empty(errors);
            Assert.Equal("1.8", doc.Version());

            var outer = doc.At("world[default]/model[test_nested_model_with_frames]");
            // everything moved into the one new model
            Assert.Single(outer.Children);
            var nest = outer.At("model[test_model_with_frames]");
            Assert.Equal("L1", nest.Attr("canonical_link"));

            // the __model__ frame is gone, its pose is the new model's pose
            Assert.Equal("__model__", nest.At("pose").Attr("relative_to"));
            Assert.Equal("0 10 0 1.5708 0 0", nest.At("pose").Txt()!.Replace("-0", "0"));
            Assert.Equal(2, nest.CountChildren("frame"));
            Assert.Null(nest.TryAt("frame[__model__]"));

            var f1 = nest.At("frame#0");
            Assert.Equal("F1", f1.Attr("name"));
            Assert.Equal("__model__", f1.Attr("attached_to"));
            var f2 = nest.At("frame#1");
            Assert.Equal("F2", f2.Attr("name"));
            Assert.Equal("__model__", f2.Attr("attached_to"));
            Assert.Equal("F1", f2.At("pose").Attr("relative_to"));

            var l1 = nest.At("link#0");
            Assert.Equal("L1", l1.Attr("name"));
            Assert.Equal("F1", l1.At("pose").Attr("relative_to"));
            Assert.Equal("F2", l1.At("visual/pose").Attr("relative_to"));
            Assert.Equal("__model__", l1.At("collision/pose").Attr("relative_to"));
            Assert.Equal("L1", l1.Attr("name"));
            Assert.Equal("L2", nest.At("link#1").Attr("name"));
            Assert.Equal("F1", nest.At("link#1/pose").Attr("relative_to"));
            Assert.Equal("L3", nest.At("link#2").Attr("name"));
            Assert.Equal("L2", nest.At("link#2/pose").Attr("relative_to"));
            Assert.Equal("L4", nest.At("link#3").Attr("name"));
            Assert.Equal("__model__", nest.At("link#3/pose").Attr("relative_to"));

            var j1 = nest.At("joint#0");
            Assert.Equal("J1", j1.Attr("name"));
            Assert.Equal("L1", j1.At("pose").Attr("relative_to"));
            Assert.Equal("L1", j1.At("parent").Txt());
            Assert.Equal("L2", j1.At("child").Txt());
            Assert.Equal("F2", j1.At("axis/xyz").Attr("expressed_in"));
            Assert.Equal("F2", j1.At("axis2/xyz").Attr("expressed_in"));

            var j2 = nest.At("joint#1");
            Assert.Equal("J2", j2.Attr("name"));
            Assert.Equal("L2", j2.At("parent").Txt());
            Assert.Equal("L3", j2.At("child").Txt());
            Assert.Equal("__model__", j2.At("axis/xyz").Attr("expressed_in"));

            var j3 = nest.At("joint#2");
            Assert.Equal("J3", j3.Attr("name"));
            Assert.Equal("__model__", j3.At("pose").Attr("relative_to"));
            Assert.Equal("L3", j3.At("parent").Txt());
            Assert.Equal("L4", j3.At("child").Txt());

            var m2 = nest.At("model[M2]");
            Assert.Equal("F1", m2.At("pose").Attr("relative_to"));
            Assert.Equal("L5", m2.At("link").Attr("name"));

            // nothing flattened remains anywhere
            Assert.DoesNotContain(doc.Descendants(), e => (e.Attr("name") ?? "").Contains("::"));
        }

        [Fact]
        public void Upstream_FlattenedSample_ThroughTheFullChain_AndLoadedAsSdf()
        {
            var (root, errors) = new SdfParser().Parse(UpstreamFlattened);
            Assert.Empty(errors);
            Assert.NotNull(root);
            Assert.Equal(SdfDocument.DefaultVersion, root!.Version());
            Assert.DoesNotContain(root.Descendants(), e => (e.Attr("name") ?? "").Contains("::"));
            Assert.Equal("L1", root.At("world/model/model[test_model_with_frames]").Attr("canonical_link"));
        }

        // ============================================================ links

        [Fact]
        public void Link_IsMovedAndStripped_OthersStayInPlace()
        {
            AssertUnflattened(
                "<link name='A::l'><pose relative_to='A::__model__'>1 0 0 0 0 0</pose></link><link name='plain'/><static>true</static>",
                "<model name='top'><link name='plain'/><static>true</static>" +
                "<model name='A'><link name='l'><pose relative_to='__model__'>1 0 0 0 0 0</pose></link></model></model>");
        }

        [Fact]
        public void Link_PoseRelativeToOutsideTheModel_IsLeftAsIs_WithoutError()
        {
            // the link's own pose is stripped only when it carries the prefix; otherwise silently kept
            AssertUnflattened(
                "<link name='A::l'><pose relative_to='plain_frame'>1 0 0 0 0 0</pose></link>",
                "<model name='top'><model name='A'><link name='l'><pose relative_to='plain_frame'>1 0 0 0 0 0</pose></link></model></model>");
        }

        [Fact]
        public void Link_PoseWithoutRelativeTo_Untouched()
        {
            AssertUnflattened(
                "<link name='A::l'><pose>1 0 0 0 0 0</pose></link>",
                "<model name='top'><model name='A'><link name='l'><pose>1 0 0 0 0 0</pose></link></model></model>");
        }

        [Fact]
        public void Link_ChildrenPoses_AreStripped()
        {
            AssertUnflattened(
                @"<link name='A::l'>
                    <inertial><pose relative_to='A::f'>0 0 0 0 0 0</pose><mass>1</mass></inertial>
                    <visual name='v'><pose relative_to='A::f'>0 0 0 0 0 0</pose></visual>
                    <collision name='c'><pose relative_to='A::g'>0 0 0 0 0 0</pose></collision>
                    <sensor name='s' type='imu'><pose relative_to='A::__model__'>0 0 0 0 0 0</pose></sensor>
                    <light name='li' type='point'><pose relative_to='A::f'>0 0 0 0 0 0</pose></light>
                    <projector name='pr'><pose>0 0 0 0 0 0</pose></projector>
                    <audio_sink/>
                  </link>",
                @"<model name='top'><model name='A'><link name='l'>
                    <inertial><pose relative_to='f'>0 0 0 0 0 0</pose><mass>1</mass></inertial>
                    <visual name='v'><pose relative_to='f'>0 0 0 0 0 0</pose></visual>
                    <collision name='c'><pose relative_to='g'>0 0 0 0 0 0</pose></collision>
                    <sensor name='s' type='imu'><pose relative_to='__model__'>0 0 0 0 0 0</pose></sensor>
                    <light name='li' type='point'><pose relative_to='f'>0 0 0 0 0 0</pose></light>
                    <projector name='pr'><pose>0 0 0 0 0 0</pose></projector>
                    <audio_sink/>
                  </link></model></model>");
        }

        [Fact]
        public void Link_SensorCameraPose_IsStrippedToo()
        {
            AssertUnflattened(
                "<link name='A::l'><sensor name='cam' type='camera'><pose relative_to='A::f'>0 0 0 0 0 0</pose><camera><pose relative_to='A::g'>0 0 0 0 0 0</pose></camera></sensor></link>",
                "<model name='top'><model name='A'><link name='l'><sensor name='cam' type='camera'><pose relative_to='f'>0 0 0 0 0 0</pose><camera><pose relative_to='g'>0 0 0 0 0 0</pose></camera></sensor></link></model></model>");
        }

        [Fact]
        public void Link_ChildPoseOutsideTheModel_IsAnError_ButTheTreeStaysIntact()
        {
            var (doc, top, errors) = Flat(
                "<link name='A::l'><visual name='v'><pose relative_to='elsewhere'>0 0 0 0 0 0</pose></visual><collision name='c'><pose relative_to='A::ok'>0 0 0 0 0 0</pose></collision></link>");

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Pose attribute 'relative_to' does not start with A", error.Message);

            // the offending value stays, the rest of the link was converted and moved
            Assert.Equal("elsewhere", top.At("model[A]/link[l]/visual/pose").Attr("relative_to"));
            Assert.Equal("ok", top.At("model[A]/link[l]/collision/pose").Attr("relative_to"));
            Assert.Equal("1.8", doc.Version());
        }

        [Fact]
        public void Link_ChildPoseWithEmptyRelativeTo_IsReportedByUnflatten()
        {
            // The lgrs backup worlds carry <pose relative_to=''/> on children of flattened links.
            // Upstream UpdatePose reports exactly this error (the empty value does not start with
            // the model name), then leaves the value alone; the later <remove_empty/> of the
            // inertial rule clears the inertial one. The sharp port matches this.
            var (_, top, errors) = Flat(
                "<link name='A::l'><inertial><pose relative_to=''>0 0 0 0 0 0</pose><mass>1</mass></inertial>" +
                "<visual name='v'><pose relative_to=''>0 0 0 0 0 0</pose></visual></link>");

            Assert.Equal(2, errors.Count);
            Assert.All(errors, e => Assert.Equal("Pose attribute 'relative_to' does not start with A", e.Message));

            var link = top.At("model[A]/link[l]");
            Assert.Null(link.At("inertial/pose").GetAttribute("relative_to"));   // removed afterwards by remove_empty
            Assert.Equal("", link.At("visual/pose").Attr("relative_to"));        // left, as upstream
        }

        [Fact]
        public void Link_WithoutChildren_AndWithEmptyName_AreHandled()
        {
            AssertUnflattened(
                "<link name='A::'/>",
                "<model name='top'><model name='A'><link name=''/></model></model>");
        }

        // ============================================================ joints

        [Fact]
        public void Joint_EverythingIsStripped()
        {
            AssertUnflattened(
                @"<joint name='A::j' type='universal'>
                    <pose relative_to='A::l1'>0 0 0 0 0 0</pose>
                    <parent>A::l1</parent><child>A::l2</child>
                    <axis><xyz expressed_in='A::f1'>0 0 1</xyz></axis>
                    <axis2><xyz expressed_in='A::__model__'>1 0 0</xyz></axis2>
                    <sensor name='js' type='force_torque'><pose relative_to='A::l2'>0 0 0 0 0 0</pose></sensor>
                    <sensor name='js2' type='force_torque'><pose relative_to='A::l1'>0 0 0 0 0 0</pose></sensor>
                  </joint>",
                @"<model name='top'><model name='A'>
                  <joint name='j' type='universal'>
                    <pose relative_to='l1'>0 0 0 0 0 0</pose>
                    <parent>l1</parent><child>l2</child>
                    <axis><xyz expressed_in='f1'>0 0 1</xyz></axis>
                    <axis2><xyz expressed_in='__model__'>1 0 0</xyz></axis2>
                    <sensor name='js' type='force_torque'><pose relative_to='l2'>0 0 0 0 0 0</pose></sensor>
                    <sensor name='js2' type='force_torque'><pose relative_to='l1'>0 0 0 0 0 0</pose></sensor>
                  </joint></model></model>");
        }

        [Fact]
        public void Joint_WithoutParentChildAxisSensor_IsJustMoved()
        {
            AssertUnflattened(
                "<joint name='A::j' type='fixed'/>",
                "<model name='top'><model name='A'><joint name='j' type='fixed'/></model></model>");
        }

        [Fact]
        public void Joint_AxisWithoutXyzOrWithoutExpressedIn_Untouched()
        {
            AssertUnflattened(
                "<joint name='A::j' type='revolute'><axis><limit><lower>0</lower></limit></axis><axis2><xyz>1 0 0</xyz></axis2></joint>",
                "<model name='top'><model name='A'><joint name='j' type='revolute'><axis><limit><lower>0</lower></limit></axis><axis2><xyz>1 0 0</xyz></axis2></joint></model></model>");
        }

        [Fact]
        public void Joint_EmptyParentAndChild_AreSkipped()
        {
            AssertUnflattened(
                "<joint name='A::j' type='fixed'><parent/><child></child></joint>",
                "<model name='top'><model name='A'><joint name='j' type='fixed'><parent/><child/></joint></model></model>");
        }

        [Theory]
        [InlineData("parent", "world", "Joint's <parent> value does not start with A")]
        [InlineData("child", "elsewhere::l", "Joint's <child> value does not start with A")]
        public void Joint_ParentOrChildOutsideTheModel_IsAnError_ValueKept(string tag, string value, string message)
        {
            string other = tag == "parent" ? "child" : "parent";
            var (_, top, errors) = Flat(
                $"<joint name='A::j' type='fixed'><{tag}>{value}</{tag}><{other}>A::l</{other}></joint>");

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal(message, error.Message);

            var joint = top.At("model[A]/joint[j]");
            Assert.Equal(value, joint.At(tag).Txt());
            Assert.Equal("l", joint.At(other).Txt());
        }

        [Theory]
        [InlineData("axis")]
        [InlineData("axis2")]
        public void Joint_ExpressedInOutsideTheModel_IsAnError_ValueKept(string axis)
        {
            var (_, top, errors) = Flat(
                $"<joint name='A::j' type='universal'><{axis}><xyz expressed_in='B::f'>0 0 1</xyz></{axis}></joint>");

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("<xyz>'s attribute 'expressed_in' does not start with A", error.Message);
            Assert.Equal("B::f", top.At($"model[A]/joint[j]/{axis}/xyz").Attr("expressed_in"));
        }

        [Fact]
        public void Joint_SensorPoseOutsideTheModel_IsAnError()
        {
            var (_, top, errors) = Flat(
                "<joint name='A::j' type='fixed'><sensor name='s' type='imu'><pose relative_to='out'>0 0 0 0 0 0</pose></sensor></joint>");
            var error = Assert.Single(errors);
            Assert.Equal("Pose attribute 'relative_to' does not start with A", error.Message);
            Assert.Equal("out", top.At("model[A]/joint/sensor/pose").Attr("relative_to"));
        }

        [Fact]
        public void Joint_SeveralErrorsInOneJoint_AreAllReported_InOrder()
        {
            var (_, top, errors) = Flat(
                "<joint name='A::j' type='universal'><parent>world</parent><child>x</child>" +
                "<axis><xyz expressed_in='q'>0 0 1</xyz></axis><axis2><xyz expressed_in='r'>1 0 0</xyz></axis2>" +
                "<sensor name='s' type='imu'><pose relative_to='z'>0 0 0 0 0 0</pose></sensor></joint>");

            Assert.Equal(
                new[]
                {
                    "Joint's <parent> value does not start with A",
                    "Joint's <child> value does not start with A",
                    "<xyz>'s attribute 'expressed_in' does not start with A",
                    "<xyz>'s attribute 'expressed_in' does not start with A",
                    "Pose attribute 'relative_to' does not start with A",
                },
                errors.Select(e => e.Message).ToArray());
            // the joint was still moved, complete
            Assert.NotNull(top.TryAt("model[A]/joint[j]/sensor/pose"));
        }

        // ============================================================ frames

        [Fact]
        public void Frame_AttachedToAndPose_AreStripped()
        {
            AssertUnflattened(
                "<frame name='A::f' attached_to='A::l'><pose relative_to='A::g'>0 0 1 0 0 0</pose></frame>",
                "<model name='top'><model name='A'><frame name='f' attached_to='l'><pose relative_to='g'>0 0 1 0 0 0</pose></frame></model></model>");
        }

        [Fact]
        public void Frame_WithoutAttachedTo_IsJustMoved()
        {
            AssertUnflattened(
                "<frame name='A::f'/>",
                "<model name='top'><model name='A'><frame name='f'/></model></model>");
        }

        [Fact]
        public void Frame_AttachedToOutsideTheModel_IsAnError_ButStillMoved()
        {
            var (_, top, errors) = Flat("<frame name='A::f' attached_to='world'/>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Frame attribute 'attached_to' does not start with A", error.Message);
            Assert.Equal("world", top.At("model[A]/frame[f]").Attr("attached_to"));
        }

        [Fact]
        public void ModelFrame_BecomesCanonicalLinkAndPose()
        {
            AssertUnflattened(
                "<link name='A::l'/><frame name='A::__model__' attached_to='A::l'><pose relative_to='__model__'>1 2 3 0 0 0</pose></frame>",
                "<model name='top'><model name='A' canonical_link='l'><link name='l'/><pose relative_to='__model__'>1 2 3 0 0 0</pose></model></model>");
        }

        [Fact]
        public void ModelFrame_WithoutPose_OnlySetsCanonicalLink()
        {
            AssertUnflattened(
                "<frame name='A::__model__' attached_to='A::l'/><link name='A::l'/>",
                "<model name='top'><model name='A' canonical_link='l'><link name='l'/></model></model>");
        }

        [Fact]
        public void ModelFrame_WithoutAttachedTo_IsKeptAsAnOrdinaryFrame()
        {
            AssertUnflattened(
                "<frame name='A::__model__'/>",
                "<model name='top'><model name='A'><frame name='__model__'/></model></model>");
        }

        [Fact]
        public void ModelFrame_AttachedToOutsideTheModel_IsAnError_AndKeptAsFrame()
        {
            var (_, top, errors) = Flat("<frame name='A::__model__' attached_to='world'><pose>0 0 1 0 0 0</pose></frame>");
            var error = Assert.Single(errors);
            Assert.Equal("Frame attribute 'attached_to' does not start with A", error.Message);
            var model = top.At("model[A]");
            Assert.Null(model.GetAttribute("canonical_link"));
            Assert.NotNull(model.At("frame[__model__]/pose"));
        }

        // ============================================================ grippers

        private const string GripperBody =
            "<link name='A::p'/><link name='A::f1'/><link name='A::f2'/>";

        [Fact]
        public void Gripper_WithPrefixedLinks_IsMoved_AndStripped()
        {
            AssertUnflattened(
                GripperBody + "<gripper name='A::g'><gripper_link>A::f1</gripper_link><gripper_link>A::f2</gripper_link><palm_link>A::p</palm_link></gripper>",
                "<model name='top'><model name='A'><link name='p'/><link name='f1'/><link name='f2'/>" +
                "<gripper name='g'><gripper_link>f1</gripper_link><gripper_link>f2</gripper_link><palm_link>p</palm_link></gripper></model></model>");
        }

        [Fact]
        public void Gripper_WithUnprefixedName_ButPrefixedLinks_IsMovedWithItsName()
        {
            AssertUnflattened(
                GripperBody + "<gripper name='grip'><gripper_link>A::f1</gripper_link><palm_link>A::p</palm_link></gripper>",
                "<model name='top'><model name='A'><link name='p'/><link name='f1'/><link name='f2'/>" +
                "<gripper name='grip'><gripper_link>f1</gripper_link><palm_link>p</palm_link></gripper></model></model>");
        }

        [Fact]
        public void Gripper_WithoutNameAndLinks_IsMovedIntoTheModel()
        {
            AssertUnflattened(
                "<link name='A::p'/><gripper/>",
                "<model name='top'><model name='A'><link name='p'/><gripper/></model></model>");
        }

        [Fact]
        public void Gripper_WithAnUnprefixedGripperLink_StaysWhereItWas()
        {
            AssertUnflattened(
                GripperBody + "<gripper name='A::g'><gripper_link>A::f1</gripper_link><gripper_link>other</gripper_link></gripper>",
                // the first link's text was already stripped before the second one failed (as upstream)
                "<model name='top'><gripper name='g'><gripper_link>f1</gripper_link><gripper_link>other</gripper_link></gripper>" +
                "<model name='A'><link name='p'/><link name='f1'/><link name='f2'/></model></model>");
        }

        [Fact]
        public void Gripper_PalmLinkOutsideTheModel_IsAnError_ButGripperIsMoved()
        {
            var (_, top, errors) = Flat(
                GripperBody + "<gripper name='A::g'><gripper_link>A::f1</gripper_link><palm_link>elsewhere</palm_link></gripper>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Equal("Gripper's <palm_link> value does not start with A", error.Message);
            Assert.Equal("elsewhere", top.At("model[A]/gripper[g]/palm_link").Txt());
            Assert.Equal("f1", top.At("model[A]/gripper[g]/gripper_link").Txt());
        }

        [Fact]
        public void Gripper_EmptyGripperLinkAndPalmLink_AreSkipped()
        {
            AssertUnflattened(
                "<link name='A::p'/><gripper name='A::g'><gripper_link/><palm_link/></gripper>",
                "<model name='top'><model name='A'><link name='p'/><gripper name='g'><gripper_link/><palm_link/></gripper></model></model>");
        }

        // ============================================================ nested models

        [Fact]
        public void FlattenedModelElement_IsMovedWithItsPose()
        {
            AssertUnflattened(
                "<model name='A::inner'><pose relative_to='A::f'>1 0 0 0 0 0</pose><link name='l'/></model>",
                "<model name='top'><model name='A'><model name='inner'><pose relative_to='f'>1 0 0 0 0 0</pose><link name='l'/></model></model></model>");
        }

        [Fact]
        public void TwoLevels_AreRebuiltRecursively()
        {
            AssertUnflattened(
                "<link name='A::B::l'><pose relative_to='A::B::f'>0 0 0 0 0 0</pose></link>",
                "<model name='top'><model name='A'><model name='B'><link name='l'><pose relative_to='f'>0 0 0 0 0 0</pose></link></model></model></model>");
        }

        [Fact]
        public void ThreeLevels_WithSiblingsAtEveryLevel()
        {
            AssertUnflattened(
                "<link name='A::a'/><link name='A::B::b'/><link name='A::B::C::c'/><link name='A::B::C::d'/><link name='A::B::e'/>",
                "<model name='top'><model name='A'><link name='a'/><model name='B'><link name='b'/><link name='e'/><model name='C'><link name='c'/><link name='d'/></model></model></model></model>");
        }

        [Fact]
        public void JointsAcrossLevels_AreStrippedOnePrefixAtATime()
        {
            AssertUnflattened(
                "<link name='A::B::l1'/><link name='A::B::l2'/><joint name='A::B::j' type='fixed'><parent>A::B::l1</parent><child>A::B::l2</child></joint>",
                "<model name='top'><model name='A'><model name='B'><link name='l1'/><link name='l2'/><joint name='j' type='fixed'><parent>l1</parent><child>l2</child></joint></model></model></model>");
        }

        [Fact]
        public void ModelFramesAtTwoLevels()
        {
            AssertUnflattened(
                "<frame name='A::__model__' attached_to='A::B::l'/><frame name='A::B::__model__' attached_to='A::B::l'/><link name='A::B::l'/>",
                // the outer frame is attached to a link that lives in B: its canonical link is B::l
                "<model name='top'><model name='A' canonical_link='B::l'><model name='B' canonical_link='l'><link name='l'/></model></model></model>");
        }

        [Fact]
        public void TwoSiblingSubmodels_AreCreatedInOrderOfFirstAppearance_AfterPlainChildren()
        {
            AssertUnflattened(
                "<link name='A::l1'/><link name='plain1'/><link name='B::l1'/><link name='A::l2'/><link name='plain2'/><link name='B::l2'/>",
                "<model name='top'><link name='plain1'/><link name='plain2'/>" +
                "<model name='A'><link name='l1'/><link name='l2'/></model>" +
                "<model name='B'><link name='l1'/><link name='l2'/></model></model>");
        }

        [Fact]
        public void ElementsOfAllFlattenableKinds_MovedTogether_KeepingTheirRelativeOrder()
        {
            AssertUnflattened(
                "<frame name='A::f'/><link name='A::l'/><joint name='A::j' type='fixed'/><model name='A::m'/><link name='A::l2'/>",
                "<model name='top'><model name='A'><frame name='f'/><link name='l'/><joint name='j' type='fixed'/><model name='m'/><link name='l2'/></model></model>");
        }

        // ============================================================ what is not touched

        [Fact]
        public void NoFlattenedNames_NothingChanges()
        {
            const string body = "<link name='l'><pose>0 0 0 0 0 0</pose></link><joint name='j' type='fixed'><parent>l</parent><child>world</child></joint><frame name='f'/><static>false</static>";
            AssertUnflattened(body, $"<model name='top'>{body}</model>");
        }

        [Fact]
        public void NonFlattenableElements_WithColonsInTheirName_AreLeftAlone()
        {
            const string body =
                "<plugin name='A::p' filename='f'/><light name='A::sun' type='point'/><sensor name='A::s' type='imu'/>" +
                "<visual name='A::v'/><collision name='A::c'/><actor name='A::a'/>";
            AssertUnflattened(body, $"<model name='top'>{body}</model>");
        }

        [Fact]
        public void FlattenableElementsWithoutNameAttribute_AreSkipped()
        {
            const string body = "<link/><joint type='fixed'/><frame/><model/><link name='plain'/>";
            AssertUnflattened(body, $"<model name='top'>{body}</model>");
        }

        [Fact]
        public void NameLookingLikeAPrefix_IsNotAPrefixMatch()
        {
            // Upstream compares the bare model name as a prefix and mis-nests 'wheel_left'
            // (and throws for names shorter than the prefix, such as 'w'). The port matches
            // "<model>::" only.
            AssertUnflattened(
                "<link name='wheel_left'/><link name='w'/><link name='wheel'/><link name='wheel::link'/><link name='wheel::sub::link'/>",
                "<model name='top'><link name='wheel_left'/><link name='w'/><link name='wheel'/>" +
                "<model name='wheel'><link name='link'/><model name='sub'><link name='link'/></model></model></model>");
        }

        [Fact]
        public void RelativeToLookingLikeAPrefix_IsNotStripped()
        {
            AssertUnflattened(
                "<link name='A::l'><pose relative_to='Ab::x'>0 0 0 0 0 0</pose></link><joint name='A::j' type='fixed'><parent>A::l</parent><child>A::l</child></joint>",
                "<model name='top'><model name='A'><link name='l'><pose relative_to='Ab::x'>0 0 0 0 0 0</pose></link><joint name='j' type='fixed'><parent>l</parent><child>l</child></joint></model></model>");
        }

        [Fact]
        public void ModelPrefixIsCaseSensitive()
        {
            var (_, top, errors) = Flat("<link name='A::l'/><joint name='A::j' type='fixed'><parent>a::l</parent></joint>");
            Assert.Equal("Joint's <parent> value does not start with A", Assert.Single(errors).Message);
            Assert.Equal("a::l", top.At("model[A]/joint/parent").Txt());
        }

        [Fact]
        public void EmptyModelNamePrefix_OnlyCollectsNamesStartingWithTheSeparator()
        {
            AssertUnflattened(
                "<link name='::x'/><link name='y'/>",
                "<model name='top'><link name='y'/><model name=''><link name='x'/></model></model>");
        }

        // ============================================================ where the rule applies

        [Fact]
        public void RuleOnlyAppliesToModelsDirectlyUnderTheWorld()
        {
            const string flat = "<link name='A::l'/>";
            var doc = Raw($"<sdf version='1.7'><model name='alone'>{flat}</model><world name='w'><light name='sun' type='point'/></world></sdf>");
            Assert.Empty(Converter.Convert(doc, "1.8"));
            AssertTree($"<sdf version='1.8'><model name='alone'>{flat}</model><world name='w'><light name='sun' type='point'/></world></sdf>", doc);
        }

        [Fact]
        public void EveryWorldAndEveryModelIsUnflattened()
        {
            var doc = Raw(
                "<sdf version='1.7'>" +
                "<world name='w1'><model name='m1'><link name='A::l'/></model><model name='m2'><link name='B::l'/></model></world>" +
                "<world name='w2'><model name='m3'><link name='C::l'/></model></world></sdf>");
            Assert.Empty(Converter.Convert(doc, "1.8"));
            AssertTree(
                "<sdf version='1.8'>" +
                "<world name='w1'><model name='m1'><model name='A'><link name='l'/></model></model><model name='m2'><model name='B'><link name='l'/></model></model></world>" +
                "<world name='w2'><model name='m3'><model name='C'><link name='l'/></model></model></world></sdf>", doc);
        }

        [Fact]
        public void ModelsNestedInsideAWorldModel_AreReachedThroughTheRecursion()
        {
            AssertUnflattened(
                "<model name='inner'><link name='A::l'/></model>",
                "<model name='top'><model name='inner'><model name='A'><link name='l'/></model></model></model>");
        }

        [Fact]
        public void RecursionStopsAfterTheFirstPlainNestedModel_AsUpstream()
        {
            // upstream: `Unflatten(elem); break;` for the first model without "::" in its name,
            // so a flattened sibling after it is left as is
            AssertUnflattened(
                "<model name='inner'><link name='A::l'/></model><link name='B::l'/>",
                "<model name='top'><model name='inner'><model name='A'><link name='l'/></model></model><link name='B::l'/></model>");
        }

        [Fact]
        public void FlattenedSiblingsBeforeAPlainModel_AreUnflattened_AndThePlainModelIsStillRecursedInto()
        {
            AssertUnflattened(
                "<link name='B::l'/><model name='inner'><link name='A::l'/></model>",
                "<model name='top'><model name='inner'><model name='A'><link name='l'/></model></model><model name='B'><link name='l'/></model></model>");
        }

        [Fact]
        public void PlainLinksBeforeAPlainModel_DoNotStopTheScan()
        {
            AssertUnflattened(
                "<link name='plain'/><joint name='j' type='fixed'/><frame name='f'/><model name='inner'><link name='A::l'/></model>",
                "<model name='top'><link name='plain'/><joint name='j' type='fixed'/><frame name='f'/><model name='inner'><model name='A'><link name='l'/></model></model></model>");
        }

        [Fact]
        public void FlattenedModelWithFlattenedContent_IsUnflattenedInsideTheNewModel()
        {
            AssertUnflattened(
                "<model name='A::inner'><link name='B::l'/></model>",
                "<model name='top'><model name='A'><model name='inner'><model name='B'><link name='l'/></model></model></model></model>");
        }

        // ============================================================ robustness

        [Fact]
        public void ElementsAreMovedNotCopied_CountsAreStable()
        {
            var raw = Raw(UpstreamFlattened);
            int before = CountAll(raw);
            Assert.Empty(Converter.Convert(raw, "1.8"));
            // the only structural difference: the new <model> wrapper replaces the __model__ frame
            // (the frame element goes away, its pose lives on in the new model)
            Assert.Equal(before + 1 - 1, CountAll(raw));
        }

        [Fact]
        public void ErroneousInputs_NeverLoseElements()
        {
            const string body =
                "<link name='A::l'><visual name='v'><pose relative_to='x'/></visual></link>" +
                "<joint name='A::j' type='fixed'><parent>w</parent><child>w</child><axis><xyz expressed_in='x'/></axis></joint>" +
                "<frame name='A::f' attached_to='w'/><gripper name='A::g'><gripper_link>A::l</gripper_link><palm_link>w</palm_link></gripper>";
            var raw = Raw($"<sdf version='1.7'><world name='w'><model name='top'>{body}</model></world></sdf>");
            int before = CountAll(raw);
            var errors = Converter.Convert(raw, "1.8");

            Assert.Equal(6, errors.Count);
            // one extra element: the new model
            Assert.Equal(before + 1, CountAll(raw));
            Assert.Equal("1.8", raw.Version());
        }

        [Fact]
        public void UnflattenIsIdempotent_ConvertingTheResultAgainChangesNothing()
        {
            var (doc, _, errors) = Flat("<link name='A::B::l'/><link name='C::l'/><joint name='C::j' type='fixed'><parent>C::l</parent></joint>");
            Assert.Empty(errors);
            string once = Dump(doc);

            var again = Converter.ConvertToLatest(doc);
            Assert.Empty(again);
            Assert.Equal(once.Replace("version='1.8'", "version='1.12'"), Dump(doc));
        }

        [Fact]
        public void ManyFlattenedLinks_ScaleAndKeepTheirOrder()
        {
            const int n = 300;
            string body = string.Concat(Enumerable.Range(0, n).Select(i => $"<link name='A::l{i}'><pose relative_to='A::f{i}'>0 0 0 0 0 0</pose></link>"));
            var (_, top, errors) = Flat(body);
            Assert.Empty(errors);
            var model = top.At("model[A]");
            Assert.Equal(n, model.CountChildren("link"));
            for (int i = 0; i < n; i++)
            {
                var link = model.At($"link#{i}");
                Assert.Equal($"l{i}", link.Attr("name"));
                Assert.Equal($"f{i}", link.At("pose").Attr("relative_to"));
            }
        }

        [Fact]
        public void ModelWithOtherAttributes_KeepsThem()
        {
            var (_, top, errors) = Flat("<link name='A::l'/>", " static='true' extra='x'");
            Assert.Empty(errors);
            Assert.Equal("true", top.Attr("static"));
            Assert.Equal("x", top.Attr("extra"));
            Assert.NotNull(top.TryAt("model[A]/link[l]"));
        }

        [Fact]
        public void NewModelHasOnlyANameAttribute_UnlessAModelFrameAddsCanonicalLink()
        {
            var (_, top, _) = Flat("<link name='A::l'/>");
            var model = top.At("model[A]");
            Assert.Single(model.Attributes);
            Assert.Equal("A", model.Attr("name"));
        }
    }
}
