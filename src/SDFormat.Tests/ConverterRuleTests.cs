// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Every rule of the four upstream conversion files (sdf/1.5/1_4.convert, sdf/1.6/1_5.convert,
// sdf/1.7/1_6.convert, sdf/1.8/1_7.convert), applied one version step at a time with
// Converter.Convert(root, "<next version>") on a tree that has NOT been auto-converted.
// The 1.7 -> 1.8 <unflatten/> rule has its own file (ConverterUnflattenTests).

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class ConverterRuleTests
    {
        private static (Element Doc, List<SdfError> Errors) Run(string xml, string to)
        {
            var doc = Raw(xml);
            var errors = Converter.Convert(doc, to);
            return (doc, errors);
        }

        private static void AssertConverts(string from, string to, string xml, string expectedXml)
        {
            Assert.Equal(from, Raw(xml).Version());
            var (doc, errors) = Run(xml, to);
            Assert.Empty(errors);
            Assert.Equal(to, doc.Version());
            AssertTree(expectedXml, doc);
        }

        // ================================================================== 1.4 -> 1.5

        // <convert name='world'><convert name='model'><convert name='joint'><convert name='axis'/'axis2'> add use_parent_model_frame
        // <convert name='model'><convert name='joint'><convert name='axis'/'axis2'> add use_parent_model_frame

        [Theory]
        [InlineData(true, "axis")]
        [InlineData(true, "axis2")]
        [InlineData(false, "axis")]
        [InlineData(false, "axis2")]
        public void V14_JointAxis_GetsUseParentModelFrameTrue(bool inWorld, string axis)
        {
            string joint = $"<joint name='j' type='universal'><{axis}><xyz>0 0 1</xyz></{axis}></joint>";
            string expectedJoint =
                $"<joint name='j' type='universal'><{axis}><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></{axis}></joint>";

            string Wrap(string j, string version) => inWorld
                ? $"<sdf version='{version}'><world name='w'><model name='m'>{j}</model></world></sdf>"
                : $"<sdf version='{version}'><model name='m'>{j}</model></sdf>";

            AssertConverts("1.4", "1.5", Wrap(joint, "1.4"), Wrap(expectedJoint, "1.5"));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void V14_JointWithBothAxes_AndSeveralJoints(bool inWorld)
        {
            const string axes = "<axis><xyz>0 0 1</xyz><limit><lower>-1</lower></limit></axis><axis2><xyz>1 0 0</xyz></axis2>";
            const string axesOut =
                "<axis><xyz>0 0 1</xyz><limit><lower>-1</lower></limit><use_parent_model_frame>true</use_parent_model_frame></axis>" +
                "<axis2><xyz>1 0 0</xyz><use_parent_model_frame>true</use_parent_model_frame></axis2>";

            string Wrap(string body, string version) => inWorld
                ? $"<sdf version='{version}'><world name='w'><model name='a'>{body}</model><model name='b'>{body}</model></world></sdf>"
                : $"<sdf version='{version}'><model name='a'>{body}</model></sdf>";

            string Body(string axisXml) =>
                $"<joint name='j1' type='universal'>{axisXml}</joint><joint name='j2' type='revolute'><axis><xyz>0 1 0</xyz></axis></joint>";
            string BodyOut(string axisXml) =>
                $"<joint name='j1' type='universal'>{axisXml}</joint><joint name='j2' type='revolute'><axis><xyz>0 1 0</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></joint>";

            AssertConverts("1.4", "1.5", Wrap(Body(axes), "1.4"), Wrap(BodyOut(axesOut), "1.5"));
        }

        [Fact]
        public void V14_JointWithoutAxis_IsUntouched()
        {
            const string body = "<joint name='fixed' type='fixed'><parent>a</parent><child>b</child></joint>";
            AssertConverts("1.4", "1.5",
                $"<sdf version='1.4'><world name='w'><model name='m'>{body}</model></world></sdf>",
                $"<sdf version='1.5'><world name='w'><model name='m'>{body}</model></world></sdf>");
        }

        [Fact]
        public void V14_RuleOnlyReachesJointsOfDirectModels()
        {
            // The rules are world/model/joint and model/joint: a joint of a nested model or of a
            // link is not converted.
            const string body =
                "<model name='inner'><joint name='nested' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint></model>" +
                "<link name='l'><joint name='inlink' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint></link>";
            AssertConverts("1.4", "1.5",
                $"<sdf version='1.4'><world name='w'><model name='outer'>{body}</model></world></sdf>",
                $"<sdf version='1.5'><world name='w'><model name='outer'>{body}</model></world></sdf>");
        }

        [Fact]
        public void V14_RuleDoesNotReachJointsDirectlyUnderTheWorld()
        {
            const string body = "<joint name='j' type='revolute'><axis><xyz>0 0 1</xyz></axis></joint>";
            AssertConverts("1.4", "1.5",
                $"<sdf version='1.4'><world name='w'>{body}</world></sdf>",
                $"<sdf version='1.5'><world name='w'>{body}</world></sdf>");
        }

        // <convert name='world'/'model'><convert name='actor'><rename><from attribute='static'/><to element='static'/>

        [Theory]
        [InlineData("true")]
        [InlineData("false")]
        [InlineData("1")]
        [InlineData("0")]
        public void V14_ActorInWorld_StaticAttributeBecomesElement(string value)
        {
            AssertConverts("1.4", "1.5",
                $"<sdf version='1.4'><world name='w'><actor name='a' static='{value}'><link name='l'/><skin><filename>x.dae</filename></skin></actor></world></sdf>",
                $"<sdf version='1.5'><world name='w'><actor name='a'><link name='l'/><skin><filename>x.dae</filename></skin><static>{value}</static></actor></world></sdf>");
        }

        [Fact]
        public void V14_ActorInModel_StaticAttributeBecomesElement()
        {
            AssertConverts("1.4", "1.5",
                "<sdf version='1.4'><model name='m'><actor name='a' static='true'><link name='l'/></actor></model></sdf>",
                "<sdf version='1.5'><model name='m'><actor name='a'><link name='l'/><static>true</static></actor></model></sdf>");
        }

        [Fact]
        public void V14_EveryActorIsConverted_AndOtherAttributesAreKept()
        {
            AssertConverts("1.4", "1.5",
                "<sdf version='1.4'><world name='w'><actor name='a' static='true' extra='x'/><actor static='false' name='b'/><actor name='c'/></world></sdf>",
                "<sdf version='1.5'><world name='w'><actor name='a' extra='x'><static>true</static></actor><actor name='b'><static>false</static></actor><actor name='c'/></world></sdf>");
        }

        [Fact]
        public void V14_ActorWithoutStatic_IsUntouched()
        {
            AssertConverts("1.4", "1.5",
                "<sdf version='1.4'><world name='w'><actor name='a'><link name='l'/></actor></world></sdf>",
                "<sdf version='1.5'><world name='w'><actor name='a'><link name='l'/></actor></world></sdf>");
        }

        [Fact]
        public void V14_ActorWithStaticAttributeAndElement_GetsBoth()
        {
            // The attribute is turned into an element appended after the existing one.
            AssertConverts("1.4", "1.5",
                "<sdf version='1.4'><world name='w'><actor name='a' static='true'><static>false</static></actor></world></sdf>",
                "<sdf version='1.5'><world name='w'><actor name='a'><static>false</static><static>true</static></actor></world></sdf>");
        }

        [Fact]
        public void V14_ActorStaticRule_DoesNotReachNestedActors()
        {
            AssertConverts("1.4", "1.5",
                "<sdf version='1.4'><world name='w'><model name='m'><link name='l'><actor name='a' static='true'/></link></model></world></sdf>",
                "<sdf version='1.5'><world name='w'><model name='m'><link name='l'><actor name='a' static='true'/></link></model></world></sdf>");
        }

        // ================================================================== 1.5 -> 1.6: physics

        // <convert name='world'><move physics::gravity -> gravity/><move physics::magnetic_field -> magnetic_field/>

        [Fact]
        public void V15_GravityAndMagneticField_MoveFromPhysicsToWorld()
        {
            AssertConverts("1.5", "1.6",
                @"<sdf version='1.5'><world name='w'>
                    <physics type='ode'><gravity>1 0 -9.8</gravity><magnetic_field>1 2 3</magnetic_field><max_step_size>0.001</max_step_size></physics>
                    <light name='sun' type='directional'/>
                  </world></sdf>",
                @"<sdf version='1.6'><world name='w'>
                    <physics type='ode'><max_step_size>0.001</max_step_size></physics>
                    <light name='sun' type='directional'/>
                    <gravity>1 0 -9.8</gravity><magnetic_field>1 2 3</magnetic_field>
                  </world></sdf>");
        }

        [Fact]
        public void V15_OnlyGravity()
        {
            AssertConverts("1.5", "1.6",
                "<sdf version='1.5'><world name='w'><physics type='ode'><gravity>0 0 -1</gravity></physics></world></sdf>",
                "<sdf version='1.6'><world name='w'><physics type='ode'/><gravity>0 0 -1</gravity></world></sdf>");
        }

        [Fact]
        public void V15_OnlyMagneticField()
        {
            AssertConverts("1.5", "1.6",
                "<sdf version='1.5'><world name='w'><physics type='ode'><magnetic_field>4 5 6</magnetic_field></physics></world></sdf>",
                "<sdf version='1.6'><world name='w'><physics type='ode'/><magnetic_field>4 5 6</magnetic_field></world></sdf>");
        }

        [Fact]
        public void V15_PhysicsWithoutThem_OrWithoutPhysics_NothingIsCreated()
        {
            const string withPhysics = "<world name='w'><physics type='ode'><max_step_size>0.01</max_step_size></physics></world>";
            AssertConverts("1.5", "1.6", $"<sdf version='1.5'>{withPhysics}</sdf>", $"<sdf version='1.6'>{withPhysics}</sdf>");
            AssertConverts("1.5", "1.6", "<sdf version='1.5'><world name='w'/></sdf>", "<sdf version='1.6'><world name='w'/></sdf>");
        }

        [Fact]
        public void V15_OnlyTheFirstPhysicsIsConsulted()
        {
            AssertConverts("1.5", "1.6",
                @"<sdf version='1.5'><world name='w'>
                    <physics name='a' type='ode'><gravity>0 0 -1</gravity></physics>
                    <physics name='b' type='bullet'><gravity>0 0 -2</gravity></physics></world></sdf>",
                @"<sdf version='1.6'><world name='w'>
                    <physics name='a' type='ode'/>
                    <physics name='b' type='bullet'><gravity>0 0 -2</gravity></physics>
                    <gravity>0 0 -1</gravity></world></sdf>");
        }

        [Fact]
        public void V15_EachWorldIsConvertedOnItsOwn()
        {
            AssertConverts("1.5", "1.6",
                @"<sdf version='1.5'>
                    <world name='a'><physics><gravity>0 0 -1</gravity></physics></world>
                    <world name='b'><physics><gravity>0 0 -2</gravity></physics></world></sdf>",
                @"<sdf version='1.6'>
                    <world name='a'><physics/><gravity>0 0 -1</gravity></world>
                    <world name='b'><physics/><gravity>0 0 -2</gravity></world></sdf>");
        }

        [Fact]
        public void V15_GravityAlreadyInTheWorld_IsKept_AndTheOldOneAppended()
        {
            AssertConverts("1.5", "1.6",
                "<sdf version='1.5'><world name='w'><gravity>0 0 -3</gravity><physics><gravity>0 0 -4</gravity></physics></world></sdf>",
                "<sdf version='1.6'><world name='w'><gravity>0 0 -3</gravity><physics/><gravity>0 0 -4</gravity></world></sdf>");
        }

        [Fact]
        public void V15_EmptyGravityElement_IsMovedAsIs()
        {
            AssertConverts("1.5", "1.6",
                "<sdf version='1.5'><world name='w'><physics><gravity/></physics></world></sdf>",
                "<sdf version='1.6'><world name='w'><physics/><gravity/></world></sdf>");
        }

        [Fact]
        public void V15_GravityMove_IsLimitedToWorld()
        {
            // a physics element anywhere else is not a target of the rule
            const string body = "<model name='m'><physics><gravity>0 0 -1</gravity></physics></model>";
            AssertConverts("1.5", "1.6",
                $"<sdf version='1.5'><world name='w'>{body}</world></sdf>",
                $"<sdf version='1.6'><world name='w'>{body}</world></sdf>");
        }

        // ================================================================== 1.5 -> 1.6: IMU noise

        private const string ImuNoise15 =
            "<noise><type>gaussian</type>" +
            "<rate><mean>1</mean><stddev>2</stddev><bias_mean>3</bias_mean><bias_stddev>4</bias_stddev></rate>" +
            "<accel><mean>5</mean><stddev>6</stddev><bias_mean>7</bias_mean><bias_stddev>8</bias_stddev></accel></noise>";

        private static string AxisNoise(string type, string? mean, string? stddev, string? biasMean, string? biasStddev)
        {
            string inner = (mean == null ? "" : $"<mean>{mean}</mean>") +
                           (stddev == null ? "" : $"<stddev>{stddev}</stddev>") +
                           (biasMean == null ? "" : $"<bias_mean>{biasMean}</bias_mean>") +
                           (biasStddev == null ? "" : $"<bias_stddev>{biasStddev}</bias_stddev>");
            string typeAttr = type.Length == 0 ? "" : $" type='{type}'";
            return inner.Length == 0 ? $"<noise{typeAttr}/>" : $"<noise{typeAttr}>{inner}</noise>";
        }

        private static string Axes(string noise) => $"<x>{noise}</x><y>{noise}</y><z>{noise}</z>";

        private static string ImuTree(string version, string imuBody, bool inWorld, string sensorType = "imu", string imuTag = "imu")
        {
            string link = $"<link name='l'><sensor name='s' type='{sensorType}'><{imuTag}>{imuBody}</{imuTag}></sensor></link>";
            return inWorld
                ? $"<sdf version='{version}'><world name='w'><model name='m'>{link}</model></world></sdf>"
                : $"<sdf version='{version}'><model name='m'>{link}</model></sdf>";
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void V15_ImuNoise_FullySpecified(bool inWorld)
        {
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise("gaussian", "1", "2", "3", "4")) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("gaussian", "5", "6", "7", "8")) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6", ImuTree("1.5", ImuNoise15, inWorld), ImuTree("1.6", expectedImu, inWorld));
        }

        [Theory]
        [InlineData("none")]
        [InlineData("gaussian")]
        [InlineData("gaussian_quantized")]
        [InlineData("custom")]
        public void V15_ImuNoise_TypeIsCopiedToAllSixAxes(string type)
        {
            string noise = $"<noise><type>{type}</type></noise>";
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise(type, null, null, null, null)) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise(type, null, null, null, null)) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6", ImuTree("1.5", noise, true), ImuTree("1.6", expectedImu, true));
        }

        [Theory]
        [InlineData("mean")]
        [InlineData("stddev")]
        [InlineData("bias_mean")]
        [InlineData("bias_stddev")]
        public void V15_ImuNoise_EachFieldGoesToItsOwnAxisElement(string field)
        {
            // rate/<field> feeds angular_velocity, accel/<field> feeds linear_acceleration, nothing crosses over
            string noise = $"<noise><type>gaussian</type><rate><{field}>11</{field}></rate><accel><{field}>22</{field}></accel></noise>";

            string Fields(string value) =>
                $"<noise type='gaussian'><{field}>{value}</{field}></noise>";
            string expectedImu =
                "<angular_velocity>" + Axes(Fields("11")) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(Fields("22")) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6", ImuTree("1.5", noise, true), ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuNoise_RateOnly()
        {
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise("gaussian", "1", "2", "3", "4")) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("gaussian", null, null, null, null)) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6",
                ImuTree("1.5", "<noise><type>gaussian</type><rate><mean>1</mean><stddev>2</stddev><bias_mean>3</bias_mean><bias_stddev>4</bias_stddev></rate></noise>", true),
                ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuNoise_AccelOnly()
        {
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise("gaussian", null, null, null, null)) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("gaussian", "5", "6", "7", "8")) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6",
                ImuTree("1.5", "<noise><type>gaussian</type><accel><mean>5</mean><stddev>6</stddev><bias_mean>7</bias_mean><bias_stddev>8</bias_stddev></accel></noise>", true),
                ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuNoise_WithoutType_StillCreatesTheAxisNoiseElements()
        {
            // Upstream creates the destination elements before it looks for the source value,
            // so the (type-less) noise elements exist and take the other values.
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise("", "1", null, null, null)) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("", "5", null, null, null)) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6",
                ImuTree("1.5", "<noise><rate><mean>1</mean></rate><accel><mean>5</mean></accel></noise>", true),
                ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuNoise_EmptyNoiseElement_LeavesEmptyAxisNoise()
        {
            string expectedImu =
                "<angular_velocity>" + Axes("<noise/>") + "</angular_velocity>" +
                "<linear_acceleration>" + Axes("<noise/>") + "</linear_acceleration>";
            AssertConverts("1.5", "1.6", ImuTree("1.5", "<noise/>", true), ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuWithoutNoise_GetsEmptyAngularVelocityAndLinearAcceleration()
        {
            AssertConverts("1.5", "1.6",
                ImuTree("1.5", "", true),
                ImuTree("1.6", "<angular_velocity/><linear_acceleration/>", true));
        }

        [Fact]
        public void V15_Imu_OtherChildrenAreKept_NewElementsAreAppended_NoiseDisappears()
        {
            string expectedImu =
                "<topic>/imu</topic>" +
                "<angular_velocity>" + Axes(AxisNoise("gaussian", "1", null, null, null)) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("gaussian", null, null, null, null)) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6",
                ImuTree("1.5", "<topic>/imu</topic><noise><type>gaussian</type><rate><mean>1</mean><junk>9</junk></rate><unknown>1</unknown></noise>", true),
                ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_ImuNoise_ValuesAreCopiedVerbatim()
        {
            string expectedImu =
                "<angular_velocity>" + Axes(AxisNoise("gaussian", "-0.5", "7.5e-06", "1E+3", "0.000")) + "</angular_velocity>" +
                "<linear_acceleration>" + Axes(AxisNoise("gaussian", "+1", ".5", "5.", "0x10")) + "</linear_acceleration>";
            AssertConverts("1.5", "1.6",
                ImuTree("1.5",
                    "<noise><type>gaussian</type><rate><mean>-0.5</mean><stddev>7.5e-06</stddev><bias_mean>1E+3</bias_mean><bias_stddev>0.000</bias_stddev></rate>" +
                    "<accel><mean>+1</mean><stddev>.5</stddev><bias_mean>5.</bias_mean><bias_stddev>0x10</bias_stddev></accel></noise>", true),
                ImuTree("1.6", expectedImu, true));
        }

        [Fact]
        public void V15_SeveralImus_AreConvertedIndependently()
        {
            string Sensor(string name, string type, string rateMean) =>
                $"<sensor name='{name}' type='imu'><imu><noise><type>{type}</type><rate><mean>{rateMean}</mean></rate></noise></imu></sensor>";
            string SensorOut(string name, string type, string rateMean) =>
                $"<sensor name='{name}' type='imu'><imu><angular_velocity>{Axes(AxisNoise(type, rateMean, null, null, null))}</angular_velocity>" +
                $"<linear_acceleration>{Axes(AxisNoise(type, null, null, null, null))}</linear_acceleration></imu></sensor>";

            AssertConverts("1.5", "1.6",
                $"<sdf version='1.5'><world name='w'><model name='a'><link name='l1'>{Sensor("s1", "gaussian", "1")}{Sensor("s2", "none", "2")}</link><link name='l2'>{Sensor("s3", "custom", "3")}</link></model><model name='b'><link name='l'>{Sensor("s4", "gaussian", "4")}</link></model></world></sdf>",
                $"<sdf version='1.6'><world name='w'><model name='a'><link name='l1'>{SensorOut("s1", "gaussian", "1")}{SensorOut("s2", "none", "2")}</link><link name='l2'>{SensorOut("s3", "custom", "3")}</link></model><model name='b'><link name='l'>{SensorOut("s4", "gaussian", "4")}</link></model></world></sdf>");
        }

        [Fact]
        public void V15_NoiseOfOtherSensors_AndImusOutsideLinkSensors_AreUntouched()
        {
            const string camera = "<sensor name='c' type='camera'><camera><noise><type>gaussian</type><mean>0</mean></noise></camera></sensor>";
            const string jointImu = "<joint name='j' type='fixed'><sensor name='ji' type='imu'><imu><noise><type>gaussian</type></noise></imu></sensor></joint>";
            string body = $"<link name='l'>{camera}</link>{jointImu}";
            AssertConverts("1.5", "1.6",
                $"<sdf version='1.5'><world name='w'><model name='m'>{body}</model></world></sdf>",
                $"<sdf version='1.6'><world name='w'><model name='m'>{body}</model></world></sdf>");
        }

        [Fact]
        public void V15_ImuRule_DoesNotReachNestedModels()
        {
            const string nested = "<model name='inner'><link name='l'><sensor name='s' type='imu'><imu><noise><type>gaussian</type></noise></imu></sensor></link></model>";
            AssertConverts("1.5", "1.6",
                $"<sdf version='1.5'><world name='w'><model name='outer'>{nested}</model></world></sdf>",
                $"<sdf version='1.6'><world name='w'><model name='outer'>{nested}</model></world></sdf>");
        }

        // ================================================================== 1.6 -> 1.7: pose/@frame

        // <convert descendant_name='pose'><move><from attribute='frame'/><to attribute='relative_to'/>

        private const string PoseDoc16 = @"<sdf version='1.6'>
  <world name='w'>
    <frame name='wf'><pose frame='world_frame'>1 2 3 0 0 0</pose></frame>
    <light name='sun' type='directional'><pose frame='wf'>0 0 10 0 0 0</pose></light>
    <model name='m'>
      <pose frame='wf'>1 0 0 0 0 0</pose>
      <link name='base'>
        <pose frame='m_frame'>0 0 0 0 0 0</pose>
        <inertial><pose frame='com'>0 0 0.1 0 0 0</pose><mass>1</mass></inertial>
        <visual name='v'><pose frame='base'>0 0 1 0 0 0</pose><geometry><box><size>1 1 1</size></box></geometry></visual>
        <collision name='c'><pose frame='base'>0 0 2 0 0 0</pose><geometry><box><size>1 1 1</size></box></geometry></collision>
        <sensor name='s' type='camera'><pose frame='base'>0 0 3 0 0 0</pose><camera><pose frame='cam_frame'>0 0 4 0 0 0</pose></camera></sensor>
        <light name='l' type='point'><pose frame='base'>0 0 5 0 0 0</pose></light>
      </link>
      <link name='arm'/>
      <joint name='j' type='revolute'>
        <pose frame='arm'>0 0 6 0 0 0</pose><parent>base</parent><child>arm</child>
        <sensor name='js' type='force_torque'><pose frame='j'>0 0 7 0 0 0</pose></sensor>
      </joint>
      <frame name='mf'><pose frame='base'>0 0 8 0 0 0</pose></frame>
      <model name='nested'>
        <pose frame='mf'>0 0 9 0 0 0</pose>
        <link name='nl'><pose frame='nested_frame'>0 0 10 0 0 0</pose></link>
      </model>
    </model>
    <actor name='a'><pose frame='wf'>0 0 11 0 0 0</pose><link name='al'><pose frame='x'>0 0 12 0 0 0</pose></link></actor>
    <include><uri>model://x</uri><pose frame='wf'>0 0 13 0 0 0</pose></include>
  </world>
</sdf>";

        [Fact]
        public void V16_PoseFrame_BecomesRelativeTo_OnEveryKindOfElement()
        {
            var (doc, errors) = Run(PoseDoc16, "1.7");
            Assert.Empty(errors);

            string expected = PoseDoc16.Replace("version='1.6'", "version='1.7'").Replace("<pose frame=", "<pose relative_to=");
            AssertTree(expected, doc);

            var poses = doc.Descendants().Where(e => e.Name == "pose").ToList();
            Assert.Equal(18, poses.Count);
            Assert.All(poses, p => Assert.Null(p.GetAttribute("frame")));
            Assert.All(poses, p => Assert.NotNull(p.GetAttribute("relative_to")));
        }

        [Fact]
        public void V16_PoseFrame_ValuesAreCarriedOverPerElement()
        {
            var (doc, _) = Run(PoseDoc16, "1.7");
            Assert.Equal("world_frame", doc.At("world/frame[wf]/pose").Attr("relative_to"));
            Assert.Equal("wf", doc.At("world/light[sun]/pose").Attr("relative_to"));
            Assert.Equal("wf", doc.At("world/model[m]/pose").Attr("relative_to"));
            Assert.Equal("m_frame", doc.At("world/model[m]/link[base]/pose").Attr("relative_to"));
            Assert.Equal("com", doc.At("world/model[m]/link[base]/inertial/pose").Attr("relative_to"));
            Assert.Equal("cam_frame", doc.At("world/model[m]/link[base]/sensor/camera/pose").Attr("relative_to"));
            Assert.Equal("arm", doc.At("world/model[m]/joint/pose").Attr("relative_to"));
            Assert.Equal("j", doc.At("world/model[m]/joint/sensor/pose").Attr("relative_to"));
            Assert.Equal("mf", doc.At("world/model[m]/model/pose").Attr("relative_to"));
            Assert.Equal("nested_frame", doc.At("world/model[m]/model/link/pose").Attr("relative_to"));
            Assert.Equal("x", doc.At("world/actor/link/pose").Attr("relative_to"));
            Assert.Equal("wf", doc.At("world/include/pose").Attr("relative_to"));
            // the pose text is not touched
            Assert.Equal("0 0 13 0 0 0", doc.At("world/include/pose").Txt());
        }

        [Fact]
        public void V16_PoseWithoutFrame_IsUntouched_AndNoRelativeToIsInvented()
        {
            const string body = "<model name='m'><pose>1 2 3 0 0 0</pose><link name='l'><pose degrees='true'>0 0 0 90 0 0</pose></link><pose relative_to='already'>0 0 0 0 0 0</pose></model>";
            AssertConverts("1.6", "1.7",
                $"<sdf version='1.6'><world name='w'>{body}</world></sdf>",
                $"<sdf version='1.7'><world name='w'>{body}</world></sdf>");
        }

        [Fact]
        public void V16_PoseFrame_MovedAttributeGoesLast()
        {
            var (a, _) = Run("<sdf version='1.6'><model name='m'><pose frame='f' extra='x'>0 0 0 0 0 0</pose></model></sdf>", "1.7");
            Assert.Equal("pose extra='x' relative_to='f' : 0 0 0 0 0 0", Dump(a.At("model/pose")).TrimEnd());
            var (b, _) = Run("<sdf version='1.6'><model name='m'><pose extra='x' frame='f'>0 0 0 0 0 0</pose></model></sdf>", "1.7");
            Assert.Equal("pose extra='x' relative_to='f' : 0 0 0 0 0 0", Dump(b.At("model/pose")).TrimEnd());
        }

        [Fact]
        public void V16_PoseFrame_EmptyValueStaysEmptyRelativeTo()
        {
            // Gazebo wrote <pose frame=''> a lot; the empty value is moved like any other.
            var (doc, errors) = Run("<sdf version='1.6'><model name='m'><pose frame=''>0 0 0 0 0 0</pose></model></sdf>", "1.7");
            Assert.Empty(errors);
            var pose = doc.At("model/pose");
            Assert.Null(pose.GetAttribute("frame"));
            Assert.Equal("", pose.Attr("relative_to"));
        }

        [Fact]
        public void V16_PoseFrame_ValueIsNotTrimmedOrInterpreted()
        {
            var (doc, _) = Run("<sdf version='1.6'><model name='m'><pose frame='  spaced name::x  '>0 0 0 0 0 0</pose></model></sdf>", "1.7");
            Assert.Equal("  spaced name::x  ", doc.At("model/pose").Attr("relative_to"));
        }

        [Fact]
        public void V16_PoseWithFrameAndRelativeTo_FrameWinsAndIsRemoved()
        {
            var (doc, _) = Run("<sdf version='1.6'><model name='m'><pose relative_to='old' frame='new'>0 0 0 0 0 0</pose></model></sdf>", "1.7");
            var pose = doc.At("model/pose");
            Assert.Equal(1, pose.Attributes.Count(a => a.Key == "relative_to"));
            Assert.Equal("new", pose.Attr("relative_to"));
            Assert.Null(pose.GetAttribute("frame"));
        }

        [Fact]
        public void V16_PoseInsidePlugin_IsNotConverted()
        {
            const string plugin = "<plugin name='p' filename='f'><pose frame='keep'>0 0 0 0 0 0</pose><nested><pose frame='keep'>0 0 0 0 0 0</pose></nested></plugin>";
            var (doc, errors) = Run($"<sdf version='1.6'><world name='w'><model name='m'><pose frame='a'>0 0 0 0 0 0</pose>{plugin}</model>{plugin}</world></sdf>", "1.7");
            Assert.Empty(errors);
            Assert.Equal("a", doc.At("world/model/pose").Attr("relative_to"));
            foreach (var pose in doc.Descendants().Where(e => e.Name == "pose" && e.Parent!.Name != "model"))
                Assert.Equal("keep", pose.Attr("frame"));
        }

        [Fact]
        public void V16_PoseInsideNamespacedElement_IsNotConverted()
        {
            var doc = Raw("<sdf version='1.6'><world name='w'><custom><pose frame='keep'>0 0 0 0 0 0</pose></custom><model name='m'><pose frame='a'>0 0 0 0 0 0</pose></model></world></sdf>");
            doc.At("world/custom").Name = "gz:custom";
            var errors = Converter.Convert(doc, "1.7");
            Assert.Empty(errors);
            Assert.Equal("keep", doc.At("world/gz:custom/pose").Attr("frame"));
            Assert.Equal("a", doc.At("world/model/pose").Attr("relative_to"));
        }

        [Fact]
        public void V16_PoseFrame_VeryDeeplyNestedModels()
        {
            const int depth = 150;
            string xml = "<sdf version='1.6'><world name='w'>" +
                         string.Concat(Enumerable.Range(0, depth).Select(i => $"<model name='m{i}'><pose frame='f{i}'>0 0 0 0 0 0</pose>")) +
                         string.Concat(Enumerable.Repeat("</model>", depth)) + "</world></sdf>";
            var (doc, errors) = Run(xml, "1.7");
            Assert.Empty(errors);

            var poses = doc.Descendants().Where(e => e.Name == "pose").ToList();
            Assert.Equal(depth, poses.Count);
            for (int i = 0; i < depth; i++)
                Assert.Equal($"f{i}", poses[i].Attr("relative_to"));
        }

        // ================================================================== 1.6 -> 1.7: use_parent_model_frame

        private static string JointDoc(string version, string jointBody) =>
            $"<sdf version='{version}'><world name='w'><model name='m'><joint name='j' type='universal'>{jointBody}</joint></model></world></sdf>";

        [Theory]
        [InlineData("true")]
        [InlineData("True")]
        [InlineData("TRUE")]
        [InlineData("1")]
        [InlineData("  true  ")]
        public void V16_UseParentModelFrame_True_BecomesExpressedInModel(string flag)
        {
            foreach (string axis in new[] { "axis", "axis2" })
            {
                AssertConverts("1.6", "1.7",
                    JointDoc("1.6", $"<{axis}><xyz>0 0 1</xyz><use_parent_model_frame>{flag}</use_parent_model_frame></{axis}>"),
                    JointDoc("1.7", $"<{axis}><xyz expressed_in='__model__'>0 0 1</xyz></{axis}>"));
            }
        }

        [Theory]
        [InlineData("false")]
        [InlineData("False")]
        [InlineData("FALSE")]
        [InlineData("0")]
        [InlineData("tRUE")]
        [InlineData("yes")]
        [InlineData("on")]
        [InlineData("2")]
        [InlineData("")]
        public void V16_UseParentModelFrame_OtherValues_JustDisappear(string flag)
        {
            foreach (string axis in new[] { "axis", "axis2" })
            {
                AssertConverts("1.6", "1.7",
                    JointDoc("1.6", $"<{axis}><xyz>0 0 1</xyz><use_parent_model_frame>{flag}</use_parent_model_frame></{axis}>"),
                    JointDoc("1.7", $"<{axis}><xyz>0 0 1</xyz></{axis}>"));
            }
        }

        [Fact]
        public void V16_UseParentModelFrame_AxisAndAxis2AreIndependent()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6",
                    "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis>" +
                    "<axis2><xyz>1 0 0</xyz><use_parent_model_frame>false</use_parent_model_frame></axis2>"),
                JointDoc("1.7",
                    "<axis><xyz expressed_in='__model__'>0 0 1</xyz></axis><axis2><xyz>1 0 0</xyz></axis2>"));
            AssertConverts("1.6", "1.7",
                JointDoc("1.6",
                    "<axis><xyz>0 0 1</xyz><use_parent_model_frame>0</use_parent_model_frame></axis>" +
                    "<axis2><xyz>1 0 0</xyz><use_parent_model_frame>1</use_parent_model_frame></axis2>"),
                JointDoc("1.7",
                    "<axis><xyz>0 0 1</xyz></axis><axis2><xyz expressed_in='__model__'>1 0 0</xyz></axis2>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_KeepsTheRestOfTheAxis()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6",
                    "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame><limit><lower>-1</lower><upper>1</upper></limit><dynamics><damping>0.1</damping></dynamics></axis>"),
                JointDoc("1.7",
                    "<axis><xyz expressed_in='__model__'>0 0 1</xyz><limit><lower>-1</lower><upper>1</upper></limit><dynamics><damping>0.1</damping></dynamics></axis>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_WithoutXyz_CreatesAnEmptyXyz()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><use_parent_model_frame>true</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis><xyz expressed_in='__model__'/></axis>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_FalseWithoutXyz_CreatesNothing()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><use_parent_model_frame>false</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis/>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_ExistingExpressedIn()
        {
            // true overwrites it, anything else leaves it alone
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><xyz expressed_in='frame_a'>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>"));
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><xyz expressed_in='frame_a'>0 0 1</xyz><use_parent_model_frame>false</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis><xyz expressed_in='frame_a'>0 0 1</xyz></axis>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_FlagWithoutAxisChange_AxisWithoutFlag()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><xyz>0 0 1</xyz></axis><axis2><xyz>1 0 0</xyz></axis2>"),
                JointDoc("1.7", "<axis><xyz>0 0 1</xyz></axis><axis2><xyz>1 0 0</xyz></axis2>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_DuplicateFlags_FirstOneDecides_AllAreRemoved()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame><use_parent_model_frame>false</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>"));
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<axis><xyz>0 0 1</xyz><use_parent_model_frame>false</use_parent_model_frame><use_parent_model_frame>true</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<axis><xyz>0 0 1</xyz></axis>"));
        }

        [Fact]
        public void V16_UseParentModelFrame_FoundOnJointsAtAnyDepth()
        {
            const string axis = "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis>";
            const string axisOut = "<axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>";
            string Tree(string version, string a) =>
                $"<sdf version='{version}'><world name='w'><joint name='wj' type='revolute'>{a}</joint>" +
                $"<model name='m'><model name='n'><model name='o'><joint name='deep' type='revolute'>{a}</joint></model><joint name='mid' type='revolute'>{a}</joint></model></model></world></sdf>";
            AssertConverts("1.6", "1.7", Tree("1.6", axis), Tree("1.7", axisOut));
        }

        [Fact]
        public void V16_UseParentModelFrame_JointAsStandaloneDocumentRootChild()
        {
            // a <joint> directly under <sdf> (and one under a link) is a descendant too
            const string axis = "<axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis>";
            const string axisOut = "<axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>";
            AssertConverts("1.6", "1.7",
                $"<sdf version='1.6'><joint name='j' type='revolute'>{axis}</joint><model name='m'><link name='l'><joint name='k' type='revolute'>{axis}</joint></link></model></sdf>",
                $"<sdf version='1.7'><joint name='j' type='revolute'>{axisOut}</joint><model name='m'><link name='l'><joint name='k' type='revolute'>{axisOut}</joint></link></model></sdf>");
        }

        [Fact]
        public void V16_UseParentModelFrame_OutsideAJointAxis_IsUntouched()
        {
            // not directly under joint/axis or joint/axis2
            const string body =
                "<joint name='j' type='revolute'><use_parent_model_frame>true</use_parent_model_frame>" +
                "<wrap><axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></wrap></joint>" +
                "<link name='l'><axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></link>";
            AssertConverts("1.6", "1.7",
                $"<sdf version='1.6'><world name='w'><model name='m'>{body}</model></world></sdf>",
                $"<sdf version='1.7'><world name='w'><model name='m'>{body}</model></world></sdf>");
        }

        [Fact]
        public void V16_UseParentModelFrame_InsideAPlugin_IsUntouched()
        {
            const string plugin = "<plugin name='p' filename='f'><joint name='j'><axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis></joint></plugin>";
            AssertConverts("1.6", "1.7",
                $"<sdf version='1.6'><world name='w'><model name='m'>{plugin}</model></world></sdf>",
                $"<sdf version='1.7'><world name='w'><model name='m'>{plugin}</model></world></sdf>");
        }

        [Fact]
        public void V16_JointWithPoseAndAxis_BothRulesApply()
        {
            AssertConverts("1.6", "1.7",
                JointDoc("1.6", "<pose frame='parent_link'>0 0 1 0 0 0</pose><parent>a</parent><child>b</child><axis><xyz>0 0 1</xyz><use_parent_model_frame>true</use_parent_model_frame></axis>"),
                JointDoc("1.7", "<pose relative_to='parent_link'>0 0 1 0 0 0</pose><parent>a</parent><child>b</child><axis><xyz expressed_in='__model__'>0 0 1</xyz></axis>"));
        }

        // ================================================================== 1.7 -> 1.8: inertial pose

        // <convert descendant_name='inertial'><convert name='pose'><remove_empty attribute='relative_to'/>

        private static string InertialDoc(string version, string poseXml) =>
            $"<sdf version='{version}'><world name='w'><model name='m'><link name='l'><inertial>{poseXml}<mass>1</mass></inertial></link></model></world></sdf>";

        [Fact]
        public void V17_InertialPose_EmptyRelativeTo_IsRemoved()
        {
            AssertConverts("1.7", "1.8",
                InertialDoc("1.7", "<pose relative_to=''>0 0 0.1 0 0 0</pose>"),
                InertialDoc("1.8", "<pose>0 0 0.1 0 0 0</pose>"));
        }

        [Theory]
        [InlineData("<pose relative_to='some_frame'>0 0 0 0 0 0</pose>")]
        [InlineData("<pose relative_to=' '>0 0 0 0 0 0</pose>")]
        [InlineData("<pose relative_to='__model__'>0 0 0 0 0 0</pose>")]
        [InlineData("<pose>0 0 0 0 0 0</pose>")]
        [InlineData("<pose degrees='true'>0 0 0 0 0 0</pose>")]
        [InlineData("")]
        public void V17_InertialPose_OtherwiseUntouched(string pose)
        {
            AssertConverts("1.7", "1.8", InertialDoc("1.7", pose), InertialDoc("1.8", pose));
        }

        [Fact]
        public void V17_InertialPose_OtherAttributesSurvive()
        {
            AssertConverts("1.7", "1.8",
                InertialDoc("1.7", "<pose degrees='true' relative_to='' rotation_format='euler_rpy'>0 0 0 90 0 0</pose>"),
                InertialDoc("1.8", "<pose degrees='true' rotation_format='euler_rpy'>0 0 0 90 0 0</pose>"));
        }

        [Fact]
        public void V17_InertialPose_OnlyInertialsArePatched()
        {
            // an empty relative_to on other poses is not this rule's business
            const string body =
                "<pose relative_to=''>0 0 0 0 0 0</pose>" +
                "<visual name='v'><pose relative_to=''>0 0 0 0 0 0</pose></visual>";
            AssertConverts("1.7", "1.8",
                $"<sdf version='1.7'><world name='w'><model name='m'><link name='l'><inertial><pose relative_to=''>0 0 0 0 0 0</pose></inertial>{body}</link></model></world></sdf>",
                $"<sdf version='1.8'><world name='w'><model name='m'><link name='l'><inertial><pose>0 0 0 0 0 0</pose></inertial>{body}</link></model></world></sdf>");
        }

        [Fact]
        public void V17_InertialPose_FoundAtAnyDepthAndInEveryLink()
        {
            string Link(string name, string pose) => $"<link name='{name}'><inertial>{pose}</inertial></link>";
            string Tree(string version, string pose) =>
                $"<sdf version='{version}'><world name='w'><model name='a'>{Link("l1", pose)}{Link("l2", pose)}" +
                $"<model name='b'>{Link("l3", pose)}<model name='c'>{Link("l4", pose)}</model></model></model>" +
                $"<model name='d'>{Link("l5", pose)}</model></world></sdf>";
            AssertConverts("1.7", "1.8",
                Tree("1.7", "<pose relative_to=''>1 2 3 0 0 0</pose>"),
                Tree("1.8", "<pose>1 2 3 0 0 0</pose>"));
        }

        [Fact]
        public void V17_InertialPose_StandaloneModelAndActorLinks()
        {
            AssertConverts("1.7", "1.8",
                "<sdf version='1.7'><model name='m'><link name='l'><inertial><pose relative_to=''>0 0 0 0 0 0</pose></inertial></link></model></sdf>",
                "<sdf version='1.8'><model name='m'><link name='l'><inertial><pose>0 0 0 0 0 0</pose></inertial></link></model></sdf>");
        }

        [Fact]
        public void V17_InertialPose_InsideAPlugin_IsUntouched()
        {
            const string plugin = "<plugin name='p' filename='f'><inertial><pose relative_to=''>0 0 0 0 0 0</pose></inertial></plugin>";
            AssertConverts("1.7", "1.8",
                $"<sdf version='1.7'><world name='w'><model name='m'>{plugin}</model></world></sdf>",
                $"<sdf version='1.8'><world name='w'><model name='m'>{plugin}</model></world></sdf>");
        }

        [Fact]
        public void V17_InertialWithSeveralPoses_OnlyDirectPoseChildrenCount()
        {
            AssertConverts("1.7", "1.8",
                InertialDoc("1.7", "<pose relative_to=''>0 0 0 0 0 0</pose><pose relative_to=''>1 1 1 0 0 0</pose><inertia><pose relative_to=''>0 0 0 0 0 0</pose></inertia>"),
                InertialDoc("1.8", "<pose>0 0 0 0 0 0</pose><pose>1 1 1 0 0 0</pose><inertia><pose relative_to=''>0 0 0 0 0 0</pose></inertia>"));
        }

        // ================================================================== 1.8 -> 1.12: no rules

        [Theory]
        [InlineData("1.8", "1.9")]
        [InlineData("1.9", "1.10")]
        [InlineData("1.10", "1.11")]
        [InlineData("1.11", "1.12")]
        public void V18Plus_SingleStepsOnlyRestampTheVersion(string from, string to)
        {
            string Tree(string version) =>
                $"<sdf version='{version}'><world name='w'><gravity>0 0 -1</gravity><model name='m'><pose relative_to='x' degrees='true'>1 2 3 0 0 0</pose>" +
                "<link name='l'><inertial><pose relative_to=''>0 0 0 0 0 0</pose></inertial></link><model name='a::b'/></model></world></sdf>";
            AssertConverts(from, to, Tree(from), Tree(to));
        }
    }
}
