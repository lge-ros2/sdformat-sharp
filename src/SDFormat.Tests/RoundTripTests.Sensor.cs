// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Round trip hook for sensors: every field that Sensor.ToElement() writes, for every sensor type.

using System.Collections.Generic;
using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public partial class RoundTripTests
    {
        static partial void DescribeSensor(StringBuilder sb, Sensor sensor, string indent)
        {
            var i = indent + "  ";
            sb.AppendLine($"{i}pose {Pose(sensor)}");
            sb.AppendLine($"{i}always_on={sensor.AlwaysOn} update_rate={Num(sensor.UpdateRate)} " +
                          $"visualize={sensor.Visualize} enable_metrics={sensor.EnableMetrics}");
            sb.AppendLine($"{i}topic='{sensor.Topic}' frame_id='{sensor.FrameId}'");

            if (sensor.Altimeter != null)
            {
                sb.AppendLine($"{i}altimeter");
                sb.AppendLine($"{i}  vertical_position {Num(sensor.Altimeter.VerticalPositionNoise)}");
                sb.AppendLine($"{i}  vertical_velocity {Num(sensor.Altimeter.VerticalVelocityNoise)}");
            }

            if (sensor.AirPressure != null)
            {
                sb.AppendLine($"{i}air_pressure reference_altitude={Num(sensor.AirPressure.ReferenceAltitude)}");
                sb.AppendLine($"{i}  pressure {Num(sensor.AirPressure.PressureNoise)}");
            }

            if (sensor.AirSpeed != null)
            {
                sb.AppendLine($"{i}air_speed");
                sb.AppendLine($"{i}  pressure {Num(sensor.AirSpeed.PressureNoise)}");
            }

            if (sensor.ContactSensorData != null)
            {
                var c = sensor.ContactSensorData;
                sb.AppendLine($"{i}contact collision='{c.CollisionName}' topic='{c.Topic}'");
            }

            if (sensor.ForceTorque != null)
            {
                var ft = sensor.ForceTorque;
                sb.AppendLine($"{i}force_torque frame={ft.Frame} measure_direction={ft.MeasureDirection}");
                sb.AppendLine($"{i}  force x {Num(ft.ForceXNoise)}");
                sb.AppendLine($"{i}  force y {Num(ft.ForceYNoise)}");
                sb.AppendLine($"{i}  force z {Num(ft.ForceZNoise)}");
                sb.AppendLine($"{i}  torque x {Num(ft.TorqueXNoise)}");
                sb.AppendLine($"{i}  torque y {Num(ft.TorqueYNoise)}");
                sb.AppendLine($"{i}  torque z {Num(ft.TorqueZNoise)}");
            }

            if (sensor.Imu != null)
            {
                var imu = sensor.Imu;
                sb.AppendLine($"{i}imu enable_orientation={imu.OrientationEnabled}");
                sb.AppendLine($"{i}  localization={imu.Localization}");
                sb.AppendLine($"{i}  custom_rpy={Num(imu.CustomRpy)} parent_frame='{imu.CustomRpyParentFrame}'");
                sb.AppendLine($"{i}  grav_dir_x={Num(imu.GravityDirX)} parent_frame='{imu.GravityDirXParentFrame}'");
                sb.AppendLine($"{i}  angular_velocity x {Num(imu.AngularVelocityXNoise)}");
                sb.AppendLine($"{i}  angular_velocity y {Num(imu.AngularVelocityYNoise)}");
                sb.AppendLine($"{i}  angular_velocity z {Num(imu.AngularVelocityZNoise)}");
                sb.AppendLine($"{i}  linear_acceleration x {Num(imu.LinearAccelerationXNoise)}");
                sb.AppendLine($"{i}  linear_acceleration y {Num(imu.LinearAccelerationYNoise)}");
                sb.AppendLine($"{i}  linear_acceleration z {Num(imu.LinearAccelerationZNoise)}");
            }

            if (sensor.Lidar != null)
            {
                var l = sensor.Lidar;
                sb.AppendLine($"{i}lidar visibility_mask={l.VisibilityMask}");
                sb.AppendLine($"{i}  horizontal samples={l.HorizontalScanSamples} resolution={Num(l.HorizontalScanResolution)} " +
                              $"min_angle={Num(l.HorizontalScanMinAngle.Radians)} max_angle={Num(l.HorizontalScanMaxAngle.Radians)}");
                sb.AppendLine($"{i}  vertical samples={l.VerticalScanSamples} resolution={Num(l.VerticalScanResolution)} " +
                              $"min_angle={Num(l.VerticalScanMinAngle.Radians)} max_angle={Num(l.VerticalScanMaxAngle.Radians)}");
                sb.AppendLine($"{i}  range min={Num(l.RangeMin)} max={Num(l.RangeMax)} resolution={Num(l.RangeResolution)}");
                sb.AppendLine($"{i}  {Num(l.RangeNoise)}");
            }

            if (sensor.LogicalCamera != null)
            {
                var c = sensor.LogicalCamera;
                sb.AppendLine($"{i}logical_camera near={Num(c.Near)} far={Num(c.Far)} " +
                              $"aspect_ratio={Num(c.AspectRatio)} horizontal_fov={Num(c.HorizontalFov)}");
            }

            if (sensor.Magnetometer != null)
            {
                var m = sensor.Magnetometer;
                sb.AppendLine($"{i}magnetometer");
                sb.AppendLine($"{i}  x {Num(m.XNoise)}");
                sb.AppendLine($"{i}  y {Num(m.YNoise)}");
                sb.AppendLine($"{i}  z {Num(m.ZNoise)}");
            }

            if (sensor.NavSat != null)
            {
                var n = sensor.NavSat;
                sb.AppendLine($"{i}navsat");
                sb.AppendLine($"{i}  position horizontal {Num(n.HorizontalPositionNoise)}");
                sb.AppendLine($"{i}  position vertical {Num(n.VerticalPositionNoise)}");
                sb.AppendLine($"{i}  velocity horizontal {Num(n.HorizontalVelocityNoise)}");
                sb.AppendLine($"{i}  velocity vertical {Num(n.VerticalVelocityNoise)}");
            }

            if (sensor.Sonar != null)
            {
                var s = sensor.Sonar;
                sb.AppendLine($"{i}sonar geometry={s.Geometry} min={Num(s.Min)} max={Num(s.Max)} radius={Num(s.Radius)}");
            }

            if (sensor.Transceiver != null)
            {
                var t = sensor.Transceiver;
                sb.AppendLine($"{i}transceiver essid='{t.Essid}' frequency={Num(t.Frequency)} gain={Num(t.Gain)} " +
                              $"power={Num(t.Power)} sensitivity={Num(t.Sensitivity)}");
            }

            if (sensor.Camera != null)
                DescribeCamera(sb, sensor.Camera, i);

            foreach (var plugin in sensor.Plugins)
            {
                sb.AppendLine($"{i}plugin {plugin.Name} {plugin.Filename}");
                foreach (var content in plugin.Contents)
                    sb.AppendLine($"{i}  {content.ToString().Replace("\r", "").Replace("\n", " ").Trim()}");
            }
        }

        private static void DescribeCamera(StringBuilder sb, CameraSensor c, string i)
        {
            sb.AppendLine($"{i}camera name='{c.Name}' horizontal_fov={Num(c.HorizontalFov)}");
            sb.AppendLine($"{i}  image {c.ImageWidth}x{c.ImageHeight} format={c.ImageFormat} anti_aliasing={c.AntiAliasingValue}");
            sb.AppendLine($"{i}  clip near={Num(c.NearClip)} far={Num(c.FarClip)}");
            sb.AppendLine($"{i}  triggered={c.HasTriggeredCamera} trigger_topic='{c.TriggerTopic}' " +
                          $"camera_info_topic='{c.CameraInfoTopic}' optical_frame_id='{c.OpticalFrameId}'");
            sb.AppendLine($"{i}  depth_camera has={c.HasDepthCamera} output={c.DepthCameraOutput} " +
                          $"near={Num(c.DepthNearClip)} far={Num(c.DepthFarClip)}");
            sb.AppendLine($"{i}  save enabled={c.SaveFrames} path='{c.SavePath}'");
            sb.AppendLine($"{i}  visibility_mask={c.VisibilityMask}");
            sb.AppendLine($"{i}  segmentation_type has={c.HasSegmentationType} {c.SegmentationType} " +
                          $"box_type has={c.HasBoxType} {c.BoxType}");
            sb.AppendLine($"{i}  {Num(c.ImageNoise)}");
            sb.AppendLine($"{i}  distortion k1={Num(c.DistortionK1)} k2={Num(c.DistortionK2)} k3={Num(c.DistortionK3)} " +
                          $"p1={Num(c.DistortionP1)} p2={Num(c.DistortionP2)} center={Num(c.DistortionCenter.X)} {Num(c.DistortionCenter.Y)}");
            sb.AppendLine($"{i}  lens type={c.LensType} scale_to_hfov={c.LensScaleToHfov} cutoff_angle={Num(c.LensCutoffAngle)} " +
                          $"env_texture_size={c.LensEnvTextureSize}");
            sb.AppendLine($"{i}    custom_function has={c.HasLensCustomFunction} c1={Num(c.LensCustomC1)} c2={Num(c.LensCustomC2)} " +
                          $"c3={Num(c.LensCustomC3)} f={Num(c.LensCustomF)} fun={c.LensCustomFun}");
            sb.AppendLine($"{i}    intrinsics has={c.HasLensIntrinsics} fx={Num(c.LensIntrinsicsFx)} fy={Num(c.LensIntrinsicsFy)} " +
                          $"cx={Num(c.LensIntrinsicsCx)} cy={Num(c.LensIntrinsicsCy)} s={Num(c.LensIntrinsicsS)}");
            sb.AppendLine($"{i}    projection has={c.HasLensProjection} p_fx={Num(c.LensProjectionPFx)} p_fy={Num(c.LensProjectionPFy)} " +
                          $"p_cx={Num(c.LensProjectionPCx)} p_cy={Num(c.LensProjectionPCy)} " +
                          $"tx={Num(c.LensProjectionTx)} ty={Num(c.LensProjectionTy)}");
        }
    }
}
