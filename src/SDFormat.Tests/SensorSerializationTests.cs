// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Focused tests for Sensor / Noise ToElement(). The full Load -> ToElement -> Load comparison of every
// sensor type is in RoundTripTests with examples/data/roundtrip/sensors.sdf.

using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class SensorSerializationTests
    {
        private static Sensor LoadSensor(string sensorXml)
        {
            var root = new Root();
            var errors = root.LoadSdfString($@"
<sdf version='1.12'>
  <model name='m'>
    <link name='l'>
      {sensorXml}
    </link>
  </model>
</sdf>");
            Assert.Empty(errors);
            return root.StandaloneModel!.LinkByName("l")!.SensorByName("s")!;
        }

        /// <summary>Serialize and parse again, like the round trip test does.</summary>
        private static Sensor Reload(Sensor sensor)
        {
            var xml = sensor.ToElement().ToString();
            return LoadSensor(xml);
        }

        // ---- Noise ------------------------------------------------------------------------------------

        [Fact]
        public void Noise_ToElement_WritesTypeAttributeAndAllParameters()
        {
            var noise = new Noise
            {
                Type = NoiseType.GaussianQuantized,
                Mean = 1, StdDev = 2, BiasMean = 3, BiasStdDev = 4,
                DynamicBiasStdDev = 5, DynamicBiasCorrelationTime = 6, Precision = 7,
            };

            var elem = noise.ToElement();

            Assert.Equal("noise", elem.Name);
            Assert.Equal("gaussian_quantized", elem.GetAttribute("type")!.GetAsString());
            Assert.Equal("1", elem.FindElement("mean")!.Value!.GetAsString());
            Assert.Equal("2", elem.FindElement("stddev")!.Value!.GetAsString());
            Assert.Equal("3", elem.FindElement("bias_mean")!.Value!.GetAsString());
            Assert.Equal("4", elem.FindElement("bias_stddev")!.Value!.GetAsString());
            Assert.Equal("5", elem.FindElement("dynamic_bias_stddev")!.Value!.GetAsString());
            Assert.Equal("6", elem.FindElement("dynamic_bias_correlation_time")!.Value!.GetAsString());
            Assert.Equal("7", elem.FindElement("precision")!.Value!.GetAsString());

            var reloaded = new Noise();
            reloaded.Load(elem);
            Assert.True(reloaded.Equals(noise));
        }

        [Fact]
        public void Noise_Load_ReadsTypeFromChildElement()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera>
    <image><width>8</width><height>8</height></image>
    <noise><type>gaussian</type><mean>0.5</mean><stddev>0.25</stddev></noise>
  </camera>
</sensor>");

            Assert.Equal(NoiseType.Gaussian, sensor.Camera!.ImageNoise.Type);
            Assert.Equal(0.25, sensor.Camera.ImageNoise.StdDev);
        }

        [Fact]
        public void Noise_IsDefault()
        {
            Assert.True(new Noise().IsDefault);
            Assert.False(new Noise { Type = NoiseType.Gaussian }.IsDefault);
            Assert.False(new Noise { StdDev = 0.1 }.IsDefault);
        }

        [Fact]
        public void DefaultNoise_IsNotWritten()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='imu'>
  <imu>
    <angular_velocity><y><noise type='gaussian'><stddev>0.5</stddev></noise></y></angular_velocity>
  </imu>
</sensor>");

            var imu = sensor.ToElement().FindElement("imu")!;

            Assert.Null(imu.FindElement("linear_acceleration"));
            var angular = imu.FindElement("angular_velocity")!;
            Assert.Null(angular.FindElement("x"));
            Assert.Null(angular.FindElement("z"));
            Assert.Equal("gaussian", angular.FindElement("y")!.FindElement("noise")!.GetAttribute("type")!.GetAsString());
        }

        [Fact]
        public void NoneNoiseWithValues_IsWritten()
        {
            // Not the default noise even though the type is none: it must not be lost.
            var navsat = new NavSatSensor();
            navsat.HorizontalPositionNoise.StdDev = 2;

            var noise = navsat.ToElement().FindElement("position_sensing")!.FindElement("horizontal")!.FindElement("noise")!;

            Assert.Equal("none", noise.GetAttribute("type")!.GetAsString());
            Assert.Equal("2", noise.FindElement("stddev")!.Value!.GetAsString());
        }

        [Fact]
        public void Sensors_WithoutNoise_WriteNoNoiseElements()
        {
            foreach (var xml in new[]
            {
                "<sensor name='s' type='altimeter'><altimeter/></sensor>",
                "<sensor name='s' type='air_pressure'><air_pressure/></sensor>",
                "<sensor name='s' type='air_speed'><air_speed/></sensor>",
                "<sensor name='s' type='force_torque'><force_torque/></sensor>",
                "<sensor name='s' type='imu'><imu/></sensor>",
                "<sensor name='s' type='magnetometer'><magnetometer/></sensor>",
                "<sensor name='s' type='navsat'><navsat/></sensor>",
            })
            {
                var text = LoadSensor(xml).ToElement().ToString();
                Assert.DoesNotContain("noise", text);
            }
        }

        // ---- Common sensor elements --------------------------------------------------------------------

        [Fact]
        public void Sensor_WritesCommonElementsAndPlugins()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='gps'>
  <pose relative_to='l'>1 2 3 0 0 0</pose>
  <always_on>true</always_on>
  <update_rate>20</update_rate>
  <visualize>true</visualize>
  <topic>/gps</topic>
  <enable_metrics>true</enable_metrics>
  <frame_id>gps_link</frame_id>
  <plugin name='p' filename='libp.so'><x>1</x></plugin>
</sensor>");

            var elem = sensor.ToElement();

            Assert.Equal("s", elem.GetAttribute("name")!.GetAsString());
            Assert.Equal("gps", elem.GetAttribute("type")!.GetAsString());
            var pose = elem.FindElement("pose")!;
            Assert.Equal("l", pose.GetAttribute("relative_to")!.GetAsString());
            Assert.Equal("true", elem.FindElement("always_on")!.Value!.GetAsString());
            Assert.Equal("20", elem.FindElement("update_rate")!.Value!.GetAsString());
            Assert.Equal("true", elem.FindElement("visualize")!.Value!.GetAsString());
            Assert.Equal("/gps", elem.FindElement("topic")!.Value!.GetAsString());
            Assert.Equal("true", elem.FindElement("enable_metrics")!.Value!.GetAsString());
            Assert.Equal("gps_link", elem.FindElement("frame_id")!.Value!.GetAsString());
            Assert.Equal("libp.so", elem.FindElement("plugin")!.GetAttribute("filename")!.GetAsString());

            var reloaded = Reload(sensor);
            Assert.True(reloaded.AlwaysOn);
            Assert.True(reloaded.Visualize);
            Assert.True(reloaded.EnableMetrics);
            Assert.Equal(20, reloaded.UpdateRate);
            Assert.Equal("l", reloaded.PoseRelativeTo);
            Assert.Single(reloaded.Plugins);
        }

        [Fact]
        public void Sensor_ZeroPoseWithoutRelativeTo_IsNotWritten()
        {
            var elem = LoadSensor("<sensor name='s' type='gps'/>").ToElement();
            Assert.Null(elem.FindElement("pose"));
            Assert.Null(elem.FindElement("topic"));
            Assert.Null(elem.FindElement("frame_id"));
        }

        // ---- Camera ------------------------------------------------------------------------------------

        [Fact]
        public void Camera_WithoutOptionalBlocks_WritesOnlyFovImageClip()
        {
            var camera = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera><horizontal_fov>1.0</horizontal_fov><image><width>64</width><height>32</height></image></camera>
</sensor>").ToElement().FindElement("camera")!;

            Assert.NotNull(camera.FindElement("horizontal_fov"));
            Assert.NotNull(camera.FindElement("image"));
            Assert.NotNull(camera.FindElement("clip"));
            foreach (var name in new[] { "lens", "distortion", "noise", "save", "depth_camera", "visibility_mask",
                         "segmentation_type", "box_type", "triggered", "trigger_topic", "camera_info_topic", "optical_frame_id" })
                Assert.Null(camera.FindElement(name));
        }

        [Fact]
        public void Camera_LensIntrinsicsAndProjection_AreWrittenAndReloaded()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera>
    <lens>
      <type>custom</type>
      <scale_to_hfov>false</scale_to_hfov>
      <cutoff_angle>1.25</cutoff_angle>
      <env_texture_size>512</env_texture_size>
      <custom_function><c1>2</c1><c2>3</c2><c3>4</c3><f>5</f><fun>sin</fun></custom_function>
      <intrinsics><fx>300</fx><fy>310</fy><cx>321</cx><cy>241</cy><s>0.5</s></intrinsics>
      <projection><p_fx>301</p_fx><p_fy>311</p_fy><p_cx>322</p_cx><p_cy>242</p_cy><tx>0.1</tx><ty>0.2</ty></projection>
    </lens>
  </camera>
</sensor>");

            var lens = sensor.ToElement().FindElement("camera")!.FindElement("lens")!;

            Assert.Equal("custom", lens.FindElement("type")!.Value!.GetAsString());
            Assert.Equal("false", lens.FindElement("scale_to_hfov")!.Value!.GetAsString());
            Assert.Equal("512", lens.FindElement("env_texture_size")!.Value!.GetAsString());
            Assert.Equal("sin", lens.FindElement("custom_function")!.FindElement("fun")!.Value!.GetAsString());
            var intrinsics = lens.FindElement("intrinsics")!;
            Assert.Equal("300", intrinsics.FindElement("fx")!.Value!.GetAsString());
            Assert.Equal("310", intrinsics.FindElement("fy")!.Value!.GetAsString());
            Assert.Equal("321", intrinsics.FindElement("cx")!.Value!.GetAsString());
            Assert.Equal("241", intrinsics.FindElement("cy")!.Value!.GetAsString());
            Assert.Equal("0.5", intrinsics.FindElement("s")!.Value!.GetAsString());
            var projection = lens.FindElement("projection")!;
            Assert.Equal("301", projection.FindElement("p_fx")!.Value!.GetAsString());
            Assert.Equal("0.2", projection.FindElement("ty")!.Value!.GetAsString());

            var camera = Reload(sensor).Camera!;
            Assert.True(camera.HasLensIntrinsics);
            Assert.True(camera.HasLensProjection);
            Assert.Equal(300, camera.LensIntrinsicsFx);
            Assert.Equal(0.5, camera.LensIntrinsicsS);
            Assert.Equal(322, camera.LensProjectionPCx);
            Assert.Equal(0.2, camera.LensProjectionTy);
            Assert.Equal(4, camera.LensCustomC3);
        }

        [Fact]
        public void Camera_IntrinsicsEqualToDefaults_StayPresent()
        {
            // The block is in the file, so it stays there even though every value is the default.
            var sensor = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera><lens><intrinsics><fx>277</fx><fy>277</fy><cx>160</cx><cy>120</cy><s>0</s></intrinsics></lens></camera>
</sensor>");

            Assert.True(sensor.Camera!.HasLensIntrinsics);
            var lens = sensor.ToElement().FindElement("camera")!.FindElement("lens")!;
            Assert.NotNull(lens.FindElement("intrinsics"));
            Assert.Null(lens.FindElement("projection"));
            Assert.Null(lens.FindElement("custom_function"));
        }

        [Fact]
        public void Camera_NoiseTypeIsAChildElement()
        {
            // camera.sdf has its own <noise> with <type>, not the attribute of noise.sdf.
            var sensor = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera><noise type='gaussian'><mean>0.5</mean><stddev>0.25</stddev></noise></camera>
</sensor>");

            var noise = sensor.ToElement().FindElement("camera")!.FindElement("noise")!;

            Assert.Null(noise.GetAttribute("type"));
            Assert.Equal("gaussian", noise.FindElement("type")!.Value!.GetAsString());
            Assert.Equal("0.5", noise.FindElement("mean")!.Value!.GetAsString());
            Assert.Equal("0.25", noise.FindElement("stddev")!.Value!.GetAsString());
            Assert.Null(noise.FindElement("bias_mean"));

            var reloaded = Reload(sensor).Camera!.ImageNoise;
            Assert.Equal(NoiseType.Gaussian, reloaded.Type);
            Assert.Equal(0.25, reloaded.StdDev);
        }

        [Fact]
        public void Camera_SaveVisibilityMaskAndDepthCamera()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='depth_camera'>
  <camera name='front'>
    <save enabled='true'><path>/tmp/frames</path></save>
    <visibility_mask>4026531840</visibility_mask>
    <depth_camera><output>points</output><clip><near>0.5</near><far>8</far></clip></depth_camera>
  </camera>
</sensor>");
            Assert.Equal(4026531840u, sensor.Camera!.VisibilityMask);

            var camera = sensor.ToElement().FindElement("camera")!;
            Assert.Equal("front", camera.GetAttribute("name")!.GetAsString());
            Assert.Equal("true", camera.FindElement("save")!.GetAttribute("enabled")!.GetAsString());
            Assert.Equal("/tmp/frames", camera.FindElement("save")!.FindElement("path")!.Value!.GetAsString());
            Assert.Equal("4026531840", camera.FindElement("visibility_mask")!.Value!.GetAsString());
            var depth = camera.FindElement("depth_camera")!;
            Assert.Equal("points", depth.FindElement("output")!.Value!.GetAsString());
            Assert.Equal("8", depth.FindElement("clip")!.FindElement("far")!.Value!.GetAsString());

            var reloaded = Reload(sensor);
            Assert.Equal(SensorType.DepthCamera, reloaded.Type);
            Assert.Equal(4026531840u, reloaded.Camera!.VisibilityMask);
            Assert.True(reloaded.Camera.SaveFrames);
            Assert.Equal("/tmp/frames", reloaded.Camera.SavePath);
            Assert.Equal("front", reloaded.Camera.Name);
        }

        [Fact]
        public void Camera_DistortionCenter()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='camera'>
  <camera><distortion><k1>-0.25</k1><center>0.4 0.6</center></distortion></camera>
</sensor>");

            var distortion = sensor.ToElement().FindElement("camera")!.FindElement("distortion")!;
            Assert.Equal("0.4 0.6", distortion.FindElement("center")!.Value!.GetAsString());
            Assert.Equal("-0.25", distortion.FindElement("k1")!.Value!.GetAsString());

            var camera = Reload(sensor).Camera!;
            Assert.Equal(0.4, camera.DistortionCenter.X);
            Assert.Equal(0.6, camera.DistortionCenter.Y);
        }

        // ---- Lidar -------------------------------------------------------------------------------------

        private const string RayXml = @"
<sensor name='s' type='gpu_ray'>
  <ray>
    <scan><horizontal><samples>181</samples><resolution>1</resolution><min_angle>-0.5</min_angle><max_angle>0.5</max_angle></horizontal></scan>
    <range><min>0.1</min><max>9</max></range>
    <noise type='gaussian'><mean>0.1</mean><stddev>0.2</stddev></noise>
    <visibility_mask>2863311530</visibility_mask>
  </ray>
</sensor>";

        [Fact]
        public void Lidar_RayBlock_IsWrittenAsLidarBlock()
        {
            var sensor = LoadSensor(RayXml);
            Assert.NotNull(sensor.Lidar);

            var elem = sensor.ToElement();

            Assert.Null(elem.FindElement("ray"));
            var lidar = elem.FindElement("lidar")!;
            Assert.Equal("181", lidar.FindElement("scan")!.FindElement("horizontal")!.FindElement("samples")!.Value!.GetAsString());
            Assert.Equal("9", lidar.FindElement("range")!.FindElement("max")!.Value!.GetAsString());
            Assert.Equal("2863311530", lidar.FindElement("visibility_mask")!.Value!.GetAsString());

            var noise = lidar.FindElement("noise")!;
            Assert.Null(noise.GetAttribute("type"));
            Assert.Equal("gaussian", noise.FindElement("type")!.Value!.GetAsString());

            var reloaded = Reload(sensor).Lidar!;
            Assert.Equal(181u, reloaded.HorizontalScanSamples);
            Assert.Equal(-0.5, reloaded.HorizontalScanMinAngle.Radians);
            Assert.Equal(9, reloaded.RangeMax);
            Assert.Equal(NoiseType.Gaussian, reloaded.RangeNoise.Type);
            Assert.Equal(0.2, reloaded.RangeNoise.StdDev);
            Assert.Equal(2863311530u, reloaded.VisibilityMask);
        }

        [Fact]
        public void Lidar_TypeAttributeIsTheTypeName()
        {
            Assert.Equal("gpu_lidar", LoadSensor("<sensor name='s' type='gpu_lidar'><lidar/></sensor>")
                .ToElement().GetAttribute("type")!.GetAsString());
            Assert.Equal("lidar", LoadSensor("<sensor name='s' type='ray'><ray/></sensor>")
                .ToElement().GetAttribute("type")!.GetAsString());
        }

        // ---- IMU ---------------------------------------------------------------------------------------

        [Fact]
        public void Imu_OrientationReferenceFrame()
        {
            var sensor = LoadSensor(@"
<sensor name='s' type='imu'>
  <imu>
    <orientation_reference_frame>
      <localization>GRAV_DIR_X</localization>
      <custom_rpy parent_frame='base'>0.1 0.2 0.3</custom_rpy>
      <grav_dir_x parent_frame='world'>0 1 0</grav_dir_x>
    </orientation_reference_frame>
    <enable_orientation>false</enable_orientation>
  </imu>
</sensor>");

            var imu = sensor.ToElement().FindElement("imu")!;

            var reference = imu.FindElement("orientation_reference_frame")!;
            Assert.Equal("GRAV_DIR_X", reference.FindElement("localization")!.Value!.GetAsString());
            var rpy = reference.FindElement("custom_rpy")!;
            Assert.Equal("0.1 0.2 0.3", rpy.Value!.GetAsString());
            Assert.Equal("base", rpy.GetAttribute("parent_frame")!.GetAsString());
            var grav = reference.FindElement("grav_dir_x")!;
            Assert.Equal("0 1 0", grav.Value!.GetAsString());
            Assert.Equal("world", grav.GetAttribute("parent_frame")!.GetAsString());
            Assert.Equal("false", imu.FindElement("enable_orientation")!.Value!.GetAsString());

            var reloaded = Reload(sensor).Imu!;
            Assert.Equal("GRAV_DIR_X", reloaded.Localization);
            Assert.Equal(new Vector3d(0.1, 0.2, 0.3), reloaded.CustomRpy);
            Assert.Equal("base", reloaded.CustomRpyParentFrame);
            Assert.Equal(new Vector3d(0, 1, 0), reloaded.GravityDirX);
            Assert.Equal("world", reloaded.GravityDirXParentFrame);
            Assert.False(reloaded.OrientationEnabled);
        }

        [Fact]
        public void Imu_DefaultOrientationReferenceFrame_IsNotWritten()
        {
            var imu = LoadSensor("<sensor name='s' type='imu'><imu/></sensor>").ToElement().FindElement("imu")!;

            Assert.Null(imu.FindElement("orientation_reference_frame"));
            Assert.Equal("true", imu.FindElement("enable_orientation")!.Value!.GetAsString());
        }

        // ---- Sensors that libsdformat does not convert (yet) -------------------------------------------

        [Fact]
        public void Contact_Sonar_LogicalCamera_Wireless_AreWritten()
        {
            var contact = Reload(LoadSensor(
                "<sensor name='s' type='contact'><contact><collision>c</collision><topic>/t</topic></contact></sensor>"));
            Assert.Equal("c", contact.ContactSensorData!.CollisionName);
            Assert.Equal("/t", contact.ContactSensorData.Topic);

            var sonar = Reload(LoadSensor(
                "<sensor name='s' type='sonar'><sonar><geometry>sphere</geometry><min>1</min><max>2</max><radius>3</radius></sonar></sensor>"));
            Assert.Equal("sphere", sonar.Sonar!.Geometry);
            Assert.Equal(3, sonar.Sonar.Radius);

            var logical = Reload(LoadSensor(
                "<sensor name='s' type='logical_camera'><logical_camera><near>1</near><far>2</far><aspect_ratio>3</aspect_ratio><horizontal_fov>4</horizontal_fov></logical_camera></sensor>"));
            Assert.Equal(3, logical.LogicalCamera!.AspectRatio);
            Assert.Equal(4, logical.LogicalCamera.HorizontalFov);

            var wireless = Reload(LoadSensor(
                "<sensor name='s' type='wireless_transmitter'><transceiver><essid>net</essid><frequency>5000</frequency><gain>1</gain><power>2</power><sensitivity>-3</sensitivity></transceiver></sensor>"));
            Assert.Equal(SensorType.WirelessTransmitter, wireless.Type);
            Assert.Equal("net", wireless.Transceiver!.Essid);
            Assert.Equal(-3, wireless.Transceiver.Sensitivity);
        }

        [Fact]
        public void ForceTorque_FrameAndMeasureDirection()
        {
            var sensor = LoadSensor(
                "<sensor name='s' type='force_torque'><force_torque><frame>parent</frame><measure_direction>parent_to_child</measure_direction></force_torque></sensor>");

            var ft = sensor.ToElement().FindElement("force_torque")!;
            Assert.Equal("parent", ft.FindElement("frame")!.Value!.GetAsString());
            Assert.Equal("parent_to_child", ft.FindElement("measure_direction")!.Value!.GetAsString());

            var reloaded = Reload(sensor).ForceTorque!;
            Assert.Equal(ForceTorqueSensor.FrameType.Parent, reloaded.Frame);
            Assert.Equal(ForceTorqueSensor.MeasureDirectionType.ParentToChild, reloaded.MeasureDirection);
        }
    }
}
