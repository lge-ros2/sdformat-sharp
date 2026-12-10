// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Regression tests for DOM loading bugs found while testing the builder API and for CLOiSim-visible data that was
// dropped: GPS sensors written with <gps>, the pose of the GUI camera, several <uri> in a material <script>, and a
// <pose relative_to='frame'/> without text.

using System.Linq;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class BuilderLoadFixesTests
    {
        private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data", "cloisim");

        private static Root Load(string body, string version = "1.9")
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='{version}'>{body}</sdf>");
            Assert.True(errors.Count == 0, string.Join("; ", errors.Select(e => e.ToString())));
            return root;
        }

        private static Root Roundtrip(Root root)
        {
            var reloaded = new Root();
            var xml = root.ToElement().ToString();
            var errors = reloaded.LoadSdfString(xml);
            Assert.True(errors.Count == 0, string.Join("; ", errors.Select(e => e.ToString())) + "\n" + xml);
            return reloaded;
        }

        // ---- GPS sensors ----

        private const string GpsModel = @"
<model name='m'>
  <link name='l'>
    <sensor name='gps' type='gps'>
      <update_rate>10</update_rate>
      <gps>
        <position_sensing>
          <horizontal><noise type='gaussian'><mean>0.1</mean><stddev>0.5</stddev></noise></horizontal>
          <vertical><noise type='gaussian'><mean>0.2</mean><stddev>1.5</stddev></noise></vertical>
        </position_sensing>
        <velocity_sensing>
          <horizontal><noise type='gaussian'><stddev>0.05</stddev></noise></horizontal>
          <vertical><noise type='gaussian'><stddev>0.1</stddev></noise></vertical>
        </velocity_sensing>
      </gps>
    </sensor>
  </link>
</model>";

        private static void AssertGpsNoise(Sensor sensor)
        {
            var navSat = Assert.IsType<NavSatSensor>(sensor.NavSat);
            Assert.Equal(NoiseType.Gaussian, navSat.HorizontalPositionNoise.Type);
            Assert.Equal(0.1, navSat.HorizontalPositionNoise.Mean, 12);
            Assert.Equal(0.5, navSat.HorizontalPositionNoise.StdDev, 12);
            Assert.Equal(NoiseType.Gaussian, navSat.VerticalPositionNoise.Type);
            Assert.Equal(0.2, navSat.VerticalPositionNoise.Mean, 12);
            Assert.Equal(1.5, navSat.VerticalPositionNoise.StdDev, 12);
            Assert.Equal(NoiseType.Gaussian, navSat.HorizontalVelocityNoise.Type);
            Assert.Equal(0.05, navSat.HorizontalVelocityNoise.StdDev, 12);
            Assert.Equal(NoiseType.Gaussian, navSat.VerticalVelocityNoise.Type);
            Assert.Equal(0.1, navSat.VerticalVelocityNoise.StdDev, 12);
        }

        [Fact]
        public void GpsSensor_LoadsItsNoiseFromTheGpsElement()
        {
            var sensor = Load(GpsModel).StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;

            // CLOiSim switches on the type string, so a "gps" sensor stays a "gps" one ...
            Assert.Equal(SensorType.Gps, sensor.Type);
            Assert.Equal("gps", sensor.TypeStr);
            // ... but its data is what libsdformat calls a NavSat.
            AssertGpsNoise(sensor);
            Assert.Equal(10, sensor.UpdateRate);
        }

        [Fact]
        public void GpsSensor_LoadsItsNoiseFromTheNavSatElementToo()
        {
            var sensor = Load(GpsModel.Replace("<gps>", "<navsat>").Replace("</gps>", "</navsat>"))
                .StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;

            Assert.Equal(SensorType.Gps, sensor.Type);
            AssertGpsNoise(sensor);
        }

        [Fact]
        public void GpsSensor_NavSatTypeAcceptsTheGpsElement()
        {
            var sensor = Load(GpsModel.Replace("type='gps'", "type='navsat'"))
                .StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;

            Assert.Equal(SensorType.NavSat, sensor.Type);
            Assert.Equal("navsat", sensor.TypeStr);
            AssertGpsNoise(sensor);
        }

        [Fact]
        public void GpsSensor_WithoutADataElement_HasNoNavSat()
        {
            var sensor = Load("<model name='m'><link name='l'><sensor name='gps' type='gps'/></link></model>")
                .StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;

            Assert.Equal(SensorType.Gps, sensor.Type);
            Assert.Null(sensor.NavSat);
        }

        [Fact]
        public void GpsSensor_IsWrittenAsNavSatAndKeepsItsNoiseThroughTheRoundTrip()
        {
            var root = Load(GpsModel);

            var sensorElement = root.StandaloneModel!.LinkByName("l")!.SensorByName("gps")!.ToElement();

            Assert.Equal("gps", sensorElement.GetAttribute("type")!.GetAsString());
            Assert.NotNull(sensorElement.FindElement("navsat"));
            Assert.Null(sensorElement.FindElement("gps"));

            var reloaded = Roundtrip(root).StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;
            Assert.Equal(SensorType.Gps, reloaded.Type);
            AssertGpsNoise(reloaded);
            // Writing it again changes nothing.
            Assert.Equal(root.ToElement().ToString(), Roundtrip(root).ToElement().ToString());
        }

        [Fact]
        public void GpsSensor_BuiltInCode_IsWrittenWithItsNavSatData()
        {
            var sensor = new Sensor { Name = "gps", Type = SensorType.Gps };
            sensor.NavSat = new NavSatSensor
            {
                HorizontalPositionNoise = new Noise { Type = NoiseType.Gaussian, StdDev = 0.25 },
            };
            var link = new Link { Name = "l" };
            link.AddSensor(sensor);
            var model = new Model { Name = "m" };
            model.AddLink(link);

            var reloaded = Roundtrip(new Root { StandaloneModel = model }).StandaloneModel!
                .LinkByName("l")!.SensorByName("gps")!;

            Assert.Equal(SensorType.Gps, reloaded.Type);
            Assert.Equal(0.25, reloaded.NavSat!.HorizontalPositionNoise.StdDev);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DiffbotSample_GpsSensor_KeepsItsPositionNoise(bool roundTrip)
        {
            var root = new Root();
            Assert.Empty(root.Load(Path.Combine(DataDir, "diffbot_sensors.sdf")));
            if (roundTrip)
                root = Roundtrip(root);

            var gps = root.StandaloneModel!.LinkByName("base_link")!.SensorByName("gps_sensor")!;

            Assert.Equal(SensorType.Gps, gps.Type);
            var navSat = Assert.IsType<NavSatSensor>(gps.NavSat);
            Assert.Equal(NoiseType.Gaussian, navSat.HorizontalPositionNoise.Type);
            Assert.Equal(0.0, navSat.HorizontalPositionNoise.Mean, 12);
            Assert.Equal(0.5, navSat.HorizontalPositionNoise.StdDev, 12);
            Assert.Equal(NoiseType.Gaussian, navSat.VerticalPositionNoise.Type);
            Assert.Equal(1.5, navSat.VerticalPositionNoise.StdDev, 12);
            // The sample has no <velocity_sensing>: the noise stays at its default.
            Assert.Equal(NoiseType.None, navSat.HorizontalVelocityNoise.Type);
            Assert.Equal(NoiseType.None, navSat.VerticalVelocityNoise.Type);
        }

        // ---- GUI camera pose ----

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LabWorld_GuiCamera_KeepsItsPose(bool roundTrip)
        {
            var root = new Root();
            Assert.Empty(root.Load(Path.Combine(DataDir, "lab_world.world")));
            if (roundTrip)
                root = Roundtrip(root);

            var camera = root.Worlds[0].GuiInfo!.Camera!;

            Assert.Equal("user_camera", camera.Name);
            Assert.Equal(-6.57078, camera.RawPose.Position.X, 9);
            Assert.Equal(-1.40504, camera.RawPose.Position.Y, 9);
            Assert.Equal(10.0509, camera.RawPose.Position.Z, 9);
            Assert.Equal(0.0, camera.RawPose.Euler.X, 9);
            Assert.Equal(1.5707, camera.RawPose.Euler.Y, 9);
            Assert.Equal(0.0, camera.RawPose.Euler.Z, 9);
            Assert.Equal(string.Empty, camera.PoseRelativeTo);
            Assert.Equal("orbit", camera.ViewController);
            Assert.Equal("perspective", camera.ProjectionType);
        }

        [Fact]
        public void GuiCamera_PoseWithRelativeTo_IsLoadedAndWritten()
        {
            var world = Load(@"
<world name='w'>
  <frame name='home'/>
  <gui>
    <camera name='cam'>
      <pose relative_to='home'>1 2 3 0 0.5 0</pose>
      <view_controller>ortho</view_controller>
    </camera>
  </gui>
</world>").Worlds[0];

            var camera = world.GuiInfo!.Camera!;
            Assert.Equal("home", camera.PoseRelativeTo);
            Assert.Equal(new Vector3d(1, 2, 3), camera.RawPose.Position);

            var element = camera.ToElement();
            var pose = element.FindElement("pose")!;
            Assert.Equal("home", pose.GetAttribute("relative_to")!.GetAsString());
            Assert.Equal(camera.RawPose, Pose3d.Parse(pose.Value!.GetAsString()));

            var reloaded = Roundtrip(new Root { Worlds = { world } }).Worlds[0].GuiInfo!.Camera!;
            Assert.Equal("home", reloaded.PoseRelativeTo);
            Assert.Equal(1.0, reloaded.RawPose.Position.X);
            Assert.Equal("ortho", reloaded.ViewController);
        }

        [Fact]
        public void GuiCamera_DefaultPose_IsNotWritten()
        {
            var camera = new GuiCamera { Name = "c" };
            Assert.Equal(Pose3d.Zero, camera.RawPose);
            Assert.Equal(string.Empty, camera.PoseRelativeTo);
            Assert.Null(camera.ToElement().FindElement("pose"));
        }

        [Fact]
        public void GuiCamera_ZeroPoseWithRelativeTo_IsWritten()
        {
            var camera = new GuiCamera { Name = "c", PoseRelativeTo = "f" };
            var pose = camera.ToElement().FindElement("pose")!;
            Assert.Equal("f", pose.GetAttribute("relative_to")!.GetAsString());
        }

        [Fact]
        public void GuiCamera_PoseWithoutText_IsAZeroPoseInTheNamedFrame()
        {
            var camera = Load("<world name='w'><frame name='f'/><gui><camera name='c'><pose relative_to='f'/></camera></gui></world>")
                .Worlds[0].GuiInfo!.Camera!;
            Assert.Equal("f", camera.PoseRelativeTo);
            Assert.Equal(Pose3d.Zero, camera.RawPose);
        }

        // ---- Several <uri> in a material <script> ----

        private const string PbrMaterialModel = @"
<model name='m'>
  <link name='l'>
    <visual name='v'>
      <geometry><box><size>1 1 1</size></box></geometry>
      <material>
        <script>
          <uri>materials/scripts</uri>
          <uri>materials/textures</uri>
          <name>Cloisim/Wood</name>
        </script>
      </material>
    </visual>
  </link>
</model>";

        [Fact]
        public void MaterialScript_KeepsEveryUriInOrder()
        {
            var material = Load(PbrMaterialModel).StandaloneModel!.LinkByName("l")!.VisualByName("v")!.MaterialInfo!;

            Assert.Equal(new[] { "materials/scripts", "materials/textures" }, material.ScriptUris);
            Assert.Equal("materials/scripts", material.ScriptUri);
            Assert.Equal("Cloisim/Wood", material.ScriptName);
        }

        [Fact]
        public void MaterialScript_WritesEveryUriAndKeepsThemThroughTheRoundTrip()
        {
            var root = Load(PbrMaterialModel);
            var material = root.StandaloneModel!.LinkByName("l")!.VisualByName("v")!.MaterialInfo!;

            var script = material.ToElement().FindElement("script")!;
            var uris = new List<string>();
            for (var uri = script.FindElement("uri"); uri != null; uri = uri.GetNextElement("uri"))
                uris.Add(uri.Value!.GetAsString());
            Assert.Equal(new[] { "materials/scripts", "materials/textures" }, uris);
            Assert.Equal("Cloisim/Wood", script.FindElement("name")!.Value!.GetAsString());

            var reloaded = Roundtrip(root).StandaloneModel!.LinkByName("l")!.VisualByName("v")!.MaterialInfo!;
            Assert.Equal(new[] { "materials/scripts", "materials/textures" }, reloaded.ScriptUris);
            Assert.Equal(root.ToElement().ToString(), Roundtrip(root).ToElement().ToString());
        }

        [Fact]
        public void MaterialScript_SingleUri_BehavesAsBefore()
        {
            var material = Load(PbrMaterialModel.Replace("<uri>materials/textures</uri>", ""))
                .StandaloneModel!.LinkByName("l")!.VisualByName("v")!.MaterialInfo!;

            Assert.Equal(new[] { "materials/scripts" }, material.ScriptUris);
            Assert.Equal("materials/scripts", material.ScriptUri);
        }

        [Fact]
        public void MaterialScript_ScriptUriProperty_ActsOnTheFirstEntry()
        {
            var material = new Material();
            Assert.Equal(string.Empty, material.ScriptUri);
            Assert.Empty(material.ScriptUris);

            material.ScriptUri = "a";
            Assert.Equal(new[] { "a" }, material.ScriptUris);
            material.ScriptUris.Add("b");
            material.ScriptUri = "c";
            Assert.Equal(new[] { "c", "b" }, material.ScriptUris);
            Assert.Equal("c", material.ScriptUri);

            material.ScriptUri = "";
            Assert.Equal(new[] { "b" }, material.ScriptUris);
            material.ScriptUri = "";
            Assert.Empty(material.ScriptUris);
            material.ScriptUri = "";
            Assert.Empty(material.ScriptUris);
        }

        [Fact]
        public void MaterialScript_NameWithoutUri_WritesAnEmptyUri()
        {
            var material = new Material { ScriptName = "Gazebo/Red" };

            var script = material.ToElement().FindElement("script")!;

            Assert.Equal("Gazebo/Red", script.FindElement("name")!.Value!.GetAsString());
            Assert.Equal(string.Empty, script.FindElement("uri")!.Value!.GetAsString());
        }

        [Fact]
        public void MaterialScript_NoScript_WritesNoScriptElement()
        {
            Assert.Null(new Material().ToElement().FindElement("script"));
        }

        // ---- <pose relative_to='frame'/> without text ----

        [Fact]
        public void PoseWithRelativeToButWithoutText_IsLoadedForEveryEntityKind()
        {
            var root = Load(@"
<world name='w'>
  <frame name='f'/>
  <light name='sun' type='directional'><pose relative_to='f'/></light>
  <actor name='a'><pose relative_to='f'/><script><trajectory id='0' type='x'/></script></actor>
  <model name='m'>
    <pose relative_to='f'/>
    <link name='l'>
      <pose relative_to='m_frame'/>
      <visual name='v'><pose relative_to='l'/><geometry><box><size>1 1 1</size></box></geometry></visual>
      <collision name='c'><pose relative_to='l'/><geometry><box><size>1 1 1</size></box></geometry></collision>
      <sensor name='s' type='imu'><pose relative_to='l'/></sensor>
      <light name='ll' type='point'><pose relative_to='l'/></light>
    </link>
    <joint name='j' type='fixed'><pose relative_to='l'/><parent>l</parent><child>l2</child></joint>
    <link name='l2'/>
    <frame name='m_frame'><pose relative_to='l2'/></frame>
  </model>
</world>");
            var world = root.Worlds[0];
            var model = world.ModelByName("m")!;
            var link = model.LinkByName("l")!;

            Assert.Equal("f", world.LightByName("sun")!.PoseRelativeTo);
            Assert.Equal("f", world.ActorByName("a")!.PoseRelativeTo);
            Assert.Equal("f", model.PoseRelativeTo);
            Assert.Equal("m_frame", link.PoseRelativeTo);
            Assert.Equal("l", link.VisualByName("v")!.PoseRelativeTo);
            Assert.Equal("l", link.CollisionByName("c")!.PoseRelativeTo);
            Assert.Equal("l", link.SensorByName("s")!.PoseRelativeTo);
            Assert.Equal("l", link.LightByName("ll")!.PoseRelativeTo);
            Assert.Equal("l", model.JointByName("j")!.PoseRelativeTo);
            Assert.Equal("l2", model.FrameByName("m_frame")!.PoseRelativeTo);

            Assert.Equal(Pose3d.Zero, model.RawPose);
            Assert.Equal(Pose3d.Zero, link.RawPose);
            Assert.Equal(Pose3d.Zero, model.FrameByName("m_frame")!.RawPose);
        }

        [Fact]
        public void PoseWithRelativeToButWithoutText_SurvivesTheRoundTrip()
        {
            var model = Roundtrip(Load(@"
<model name='m'>
  <link name='a'/>
  <frame name='F3'><pose relative_to='a'>0 0 3 0 0 0</pose></frame>
  <frame name='F4'><pose relative_to='F3'/></frame>
</model>")).StandaloneModel!;

            Assert.Equal("F3", model.FrameByName("F4")!.PoseRelativeTo);
            Assert.Equal(Pose3d.Zero, model.FrameByName("F4")!.RawPose);
        }
    }
}
