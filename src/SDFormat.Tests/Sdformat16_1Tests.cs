// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Parity tests for behavior added in libsdformat 16.1.0:
//  - Contact category_bitmask is optional (gazebosim/sdformat#1630)
//  - NavSat::ToElement() (gazebosim/sdformat#1585)

using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class Sdformat16_1Tests
    {
        private static Contact LoadContact(string contactXml)
        {
            var root = new Root();
            var errors = root.LoadSdfString($@"
<sdf version='1.12'>
  <model name='m'>
    <link name='l'>
      <collision name='c'>
        <geometry><box><size>1 1 1</size></box></geometry>
        <surface>
          <contact>{contactXml}</contact>
        </surface>
      </collision>
    </link>
  </model>
</sdf>");
            Assert.Empty(errors);
            var collision = root.StandaloneModel!.LinkByName("l")!.CollisionByName("c")!;
            return collision.SurfaceInfo!.ContactInfo!;
        }

        [Fact]
        public void Contact_WithoutCategoryBitmask_IsNull()
        {
            var contact = LoadContact("<collide_bitmask>0x01</collide_bitmask>");
            Assert.Equal((ushort)0x01, contact.CollideBitmask);
            Assert.Null(contact.CategoryBitmask);
        }

        [Fact]
        public void Contact_WithCategoryBitmask_IsParsed()
        {
            var contact = LoadContact("<category_bitmask>0x0F</category_bitmask>");
            Assert.Equal((ushort)0x0F, contact.CategoryBitmask);
        }

        [Fact]
        public void NavSat_ToElement_EmitsOnlyConfiguredNoise()
        {
            var navsat = new NavSatSensor();
            navsat.VerticalVelocityNoise.Type = NoiseType.Gaussian;

            var elem = navsat.ToElement();

            Assert.Equal("navsat", elem.Name);
            Assert.Null(elem.FindElement("position_sensing"));
            var noise = elem.FindElement("velocity_sensing")?.FindElement("vertical")?.FindElement("noise");
            Assert.NotNull(noise);
            Assert.Equal("gaussian", noise!.GetAttribute("type")!.GetAsString());
            Assert.Null(elem.FindElement("velocity_sensing")!.FindElement("horizontal"));
        }

        [Fact]
        public void Sensor_ToElement_IncludesNavSat()
        {
            var root = new Root();
            var errors = root.LoadSdfString(@"
<sdf version='1.12'>
  <model name='m'>
    <link name='l'>
      <sensor name='gps' type='navsat'>
        <navsat>
          <position_sensing>
            <horizontal><noise type='gaussian'><stddev>0.5</stddev></noise></horizontal>
          </position_sensing>
        </navsat>
      </sensor>
    </link>
  </model>
</sdf>");
            Assert.Empty(errors);
            var sensor = root.StandaloneModel!.LinkByName("l")!.SensorByName("gps")!;

            var elem = sensor.ToElement();

            var noise = elem.FindElement("navsat")?.FindElement("position_sensing")
                ?.FindElement("horizontal")?.FindElement("noise");
            Assert.NotNull(noise);
        }
    }
}
