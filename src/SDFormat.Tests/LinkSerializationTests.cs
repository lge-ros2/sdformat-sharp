// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Focused ToElement() tests for link / collision / visual / surface / material.

using System.Linq;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class LinkSerializationTests
    {
        private static string Text(Element parent, string name) =>
            parent.FindElement(name)?.Value?.GetAsString() ?? "<missing>";

        private static Link LoadLink(string linkXml)
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='1.12'><model name='m'>{linkXml}</model></sdf>");
            Assert.Empty(errors);
            return root.StandaloneModel!.Links[0];
        }

        /// <summary>Serialize a link, wrap it into a model, and load it again.</summary>
        private static Link Reload(Link link, out string xml)
        {
            var model = new Element { Name = "model" };
            model.AddAttribute("name", "string", "", true);
            model.GetAttribute("name")!.SetFromString("m");
            model.InsertElement(link.ToElement());
            var sdf = new Element { Name = "sdf" };
            sdf.SetAttributeValue("version", "1.12");
            sdf.InsertElement(model);
            xml = sdf.ToString();

            var root = new Root();
            Assert.Empty(root.LoadSdfString(xml));
            return root.StandaloneModel!.Links[0];
        }

        // ---- Link ------------------------------------------------------------------------------------

        [Fact]
        public void Link_DefaultsWriteOnlyEnableWindAndKinematic()
        {
            var elem = new Link { Name = "l" }.ToElement();
            Assert.Equal("link", elem.Name);
            Assert.Equal("false", Text(elem, "enable_wind"));
            Assert.Equal("false", Text(elem, "kinematic"));
            // The default inertial is all zeros, which would not be a valid <inertial>.
            Assert.Null(elem.FindElement("inertial"));

            Assert.Null(elem.FindElement("pose"));
            Assert.Null(elem.FindElement("gravity"));
            Assert.Null(elem.FindElement("self_collide"));
            Assert.Null(elem.FindElement("must_be_base_link"));
            Assert.Null(elem.FindElement("velocity_decay"));
            Assert.Null(elem.FindElement("battery"));
            Assert.Null(elem.FindElement("audio_sink"));
            Assert.Empty(elem.Children.Where(c => c.Name == "audio_source"));
        }

        [Fact]
        public void Link_InertialOptionalPartsAreOmittedWhenUnset()
        {
            var link = new Link { Name = "l" };
            link.Inertial.Mass = 2.0;
            var inertial = link.ToElement().FindElement("inertial")!;
            Assert.Null(inertial.GetAttribute("auto"));
            Assert.Equal("2", Text(inertial, "mass"));
            Assert.Equal("0 0 0 0 0 0", Text(inertial, "pose"));
            Assert.Null(inertial.FindElement("density"));
            Assert.Null(inertial.FindElement("fluid_added_mass"));
            Assert.Null(inertial.FindElement("auto_inertia_params"));
        }

        [Fact]
        public void Link_InertialIsWritten_WithAutoDensityAndFluidAddedMass()
        {
            var link = new Link { Name = "l", AutoInertia = true, Density = 2500.0 };
            link.Inertial.Mass = 4.0;
            link.Inertial.Pose = new Pose3d(0.1, 0.2, 0.3, 0, 0, 0);
            link.Inertial.Ixx = 1; link.Inertial.Iyy = 2; link.Inertial.Izz = 3;
            link.Inertial.Ixy = 0.1; link.Inertial.Ixz = 0.2; link.Inertial.Iyz = 0.3;
            link.FluidAddedMass = Enumerable.Range(1, 21).Select(i => (double)i).ToArray();

            var inertial = link.ToElement().FindElement("inertial")!;
            Assert.Equal("true", inertial.GetAttribute("auto")!.GetAsString());
            Assert.Equal("4", Text(inertial, "mass"));
            Assert.Equal("2500", Text(inertial, "density"));
            var inertia = inertial.FindElement("inertia")!;
            Assert.Equal("1", Text(inertia, "ixx"));
            Assert.Equal("0.1", Text(inertia, "ixy"));
            Assert.Equal("0.3", Text(inertia, "iyz"));
            var fluid = inertial.FindElement("fluid_added_mass")!;
            Assert.Equal("1", Text(fluid, "xx"));
            Assert.Equal("7", Text(fluid, "yy"));
            Assert.Equal("21", Text(fluid, "rr"));

            var back = Reload(link, out _);
            Assert.True(back.AutoInertia);
            Assert.Equal(2500.0, back.Density);
            Assert.Equal(4.0, back.Inertial.Mass);
            Assert.Equal(Enumerable.Range(1, 21).Select(i => (double)i), back.FluidAddedMass!);
        }

        [Fact]
        public void Link_RawParticleEmittersAndProjectorsAreCloned()
        {
            var link = LoadLink(@"
<link name='l'>
  <particle_emitter name='smoke' type='cylinder'>
    <rate>42</rate>
    <topic>/smoke</topic>
  </particle_emitter>
  <projector name='beam'>
    <texture>beam.png</texture>
    <fov>1.2</fov>
  </projector>
</link>");
            var elem = link.ToElement();

            var emitter = elem.FindElement("particle_emitter")!;
            Assert.NotSame(link.ParticleEmitters[0], emitter);
            Assert.Equal("smoke", emitter.GetAttribute("name")!.GetAsString());
            Assert.Equal("cylinder", emitter.GetAttribute("type")!.GetAsString());
            Assert.Equal("42", Text(emitter, "rate"));
            Assert.Equal("/smoke", Text(emitter, "topic"));

            var projector = elem.FindElement("projector")!;
            Assert.NotSame(link.Projectors[0], projector);
            Assert.Equal("beam.png", Text(projector, "texture"));
            Assert.Equal("1.2", Text(projector, "fov"));

            // The source elements are untouched.
            Assert.Equal("42", Text(link.ParticleEmitters[0], "rate"));
        }

        [Fact]
        public void Link_OptionalFlagsOnlyWrittenWhenNonDefault()
        {
            var link = new Link
            {
                Name = "l",
                EnableGravity = false,
                SelfCollide = true,
                MustBeBaseLink = true,
                EnableWind = true,
                Kinematic = true,
                VelocityDecayLinear = 0.5,
                BatteryName = "b",
                BatteryVoltage = 12.0,
                HasAudioSink = true,
            };
            var elem = link.ToElement();
            Assert.Equal("false", Text(elem, "gravity"));
            Assert.Equal("true", Text(elem, "self_collide"));
            Assert.Equal("true", Text(elem, "must_be_base_link"));
            Assert.Equal("true", Text(elem, "enable_wind"));
            Assert.Equal("true", Text(elem, "kinematic"));
            Assert.Equal("0.5", Text(elem.FindElement("velocity_decay")!, "linear"));
            Assert.Equal("12", Text(elem.FindElement("battery")!, "voltage"));
            Assert.Equal("b", elem.FindElement("battery")!.GetAttribute("name")!.GetAsString());
            Assert.NotNull(elem.FindElement("audio_sink"));

            var back = Reload(link, out _);
            Assert.False(back.EnableGravity);
            Assert.True(back.SelfCollide);
            Assert.True(back.MustBeBaseLink);
            Assert.True(back.EnableWind);
            Assert.True(back.Kinematic);
            Assert.Equal(0.5, back.VelocityDecayLinear);
            Assert.Equal(0.0, back.VelocityDecayAngular);
            Assert.Equal("b", back.BatteryName);
            Assert.Equal(12.0, back.BatteryVoltage);
            Assert.True(back.HasAudioSink);
        }

        [Fact]
        public void AudioSource_WritesAllFieldsAndContactSurfaces()
        {
            var source = new AudioSource { Uri = "a.wav", Pitch = 2, Gain = 0.5, Loop = true };
            source.ContactSurfaces.Add("c1");
            source.ContactSurfaces.Add("c2");
            var link = new Link { Name = "l" };
            link.AudioSources.Add(source);

            var elem = link.ToElement().FindElement("audio_source")!;
            Assert.Equal("a.wav", Text(elem, "uri"));
            Assert.Equal("2", Text(elem, "pitch"));
            Assert.Equal("0.5", Text(elem, "gain"));
            Assert.Equal("true", Text(elem, "loop"));
            Assert.Equal(new[] { "c1", "c2" },
                elem.FindElement("contact")!.Children.Where(c => c.Name == "collision")
                    .Select(c => c.Value!.GetAsString()));

            var back = Reload(link, out _).AudioSources[0];
            Assert.Equal("a.wav", back.Uri);
            Assert.Equal(2.0, back.Pitch);
            Assert.Equal(0.5, back.Gain);
            Assert.True(back.Loop);
            Assert.Equal(new[] { "c1", "c2" }, back.ContactSurfaces);
        }

        // ---- Collision / Surface ---------------------------------------------------------------------

        [Fact]
        public void Collision_OptionalElementsAreOmittedWhenUnset()
        {
            var elem = new Collision { Name = "c" }.ToElement();
            Assert.Equal("collision", elem.Name);
            Assert.NotNull(elem.FindElement("geometry"));
            Assert.Null(elem.FindElement("density"));
            Assert.Null(elem.FindElement("laser_retro"));
            Assert.Null(elem.FindElement("max_contacts"));
            Assert.Null(elem.FindElement("surface"));
            Assert.Null(elem.FindElement("auto_inertia_params"));
        }

        [Fact]
        public void Collision_WritesNonDefaultsAndSurface()
        {
            var c = new Collision { Name = "c", Density = 700, LaserRetro = 2.5, MaxContacts = 3 };
            c.SurfaceInfo = new Surface { BounceInfo = new Bounce { RestitutionCoefficient = 0.5 } };

            var elem = c.ToElement();
            Assert.Equal("700", Text(elem, "density"));
            Assert.Equal("2.5", Text(elem, "laser_retro"));
            Assert.Equal("3", Text(elem, "max_contacts"));
            Assert.Equal("0.5", Text(elem.FindElement("surface")!.FindElement("bounce")!, "restitution_coefficient"));
        }

        [Fact]
        public void Contact_CategoryBitmaskIsOmittedWhenNull()
        {
            var contact = new Contact { CollideBitmask = 0x0F };
            var elem = contact.ToElement();
            Assert.Equal("15", Text(elem, "collide_bitmask"));
            Assert.Null(elem.FindElement("category_bitmask"));

            var reloaded = new Contact();
            reloaded.Load(elem);
            Assert.Equal((ushort)0x0F, reloaded.CollideBitmask);
            Assert.Null(reloaded.CategoryBitmask);
        }

        [Fact]
        public void Contact_CategoryBitmaskAndBitmasksRoundTrip()
        {
            var contact = new Contact
            {
                CollideBitmask = 0xFFFF,
                CategoryBitmask = 0x8001,
                CollideWithoutContact = true,
                CollideWithoutContactBitmask = 4294967295u,
            };
            var elem = contact.ToElement();
            Assert.Equal("65535", Text(elem, "collide_bitmask"));
            Assert.Equal("32769", Text(elem, "category_bitmask"));
            Assert.Equal("true", Text(elem, "collide_without_contact"));
            Assert.Equal("4294967295", Text(elem, "collide_without_contact_bitmask"));

            var back = Reload(CollisionLink(new Surface { ContactInfo = contact }), out _)
                .Collisions[0].SurfaceInfo!.ContactInfo!;
            Assert.Equal((ushort)0xFFFF, back.CollideBitmask);
            Assert.Equal((ushort?)0x8001, back.CategoryBitmask);
            Assert.True(back.CollideWithoutContact);
            Assert.Equal(4294967295u, back.CollideWithoutContactBitmask);
        }

        [Fact]
        public void Contact_DefaultsOnlyWriteCollideBitmask()
        {
            var elem = new Contact().ToElement();
            Assert.Equal(new[] { "collide_bitmask" }, elem.Children.Select(c => c.Name));
        }

        [Fact]
        public void Surface_WritesOnlyTheParts_ThatAreSet()
        {
            Assert.Empty(new Surface().ToElement().Children);

            var surface = new Surface
            {
                FrictionInfo = new Friction { Ode = new OdeFriction { Mu = 0.3, Fdir1 = new Vector3d(1, 0, 0) } },
                SoftContact = new DartSoftContact { Stiffness = 7 },
            };
            var elem = surface.ToElement();
            var friction = elem.FindElement("friction")!;
            Assert.Equal("0.3", Text(friction.FindElement("ode")!, "mu"));
            Assert.Equal("1 0 0", Text(friction.FindElement("ode")!, "fdir1"));
            Assert.Null(friction.FindElement("bullet"));
            Assert.Null(friction.FindElement("torsional"));
            Assert.Null(elem.FindElement("contact"));
            Assert.Null(elem.FindElement("bounce"));
            Assert.Equal("7", Text(elem.FindElement("soft_contact")!.FindElement("dart")!, "stiffness"));
        }

        [Fact]
        public void Surface_TorsionalAndBulletFrictionRoundTrip()
        {
            var surface = new Surface
            {
                FrictionInfo = new Friction
                {
                    Bullet = new BulletFriction { Friction = 0.4, Friction2 = 0.5, RollingFriction = 0.6, Fdir1 = new Vector3d(0, 0, 1) },
                    TorsionalFriction = new Torsional
                    {
                        Coefficient = 0.2, UsePatchRadius = false, PatchRadius = 0.1, SurfaceRadius = 0.3, OdeSlip = 0.05
                    },
                },
            };
            var back = Reload(CollisionLink(surface), out _).Collisions[0].SurfaceInfo!.FrictionInfo!;
            Assert.Null(back.Ode);
            Assert.Equal(0.4, back.Bullet!.Friction);
            Assert.Equal(0.5, back.Bullet.Friction2);
            Assert.Equal(0.6, back.Bullet.RollingFriction);
            Assert.Equal(new Vector3d(0, 0, 1), back.Bullet.Fdir1);
            Assert.Equal(0.2, back.TorsionalFriction!.Coefficient);
            Assert.False(back.TorsionalFriction.UsePatchRadius);
            Assert.Equal(0.1, back.TorsionalFriction.PatchRadius);
            Assert.Equal(0.3, back.TorsionalFriction.SurfaceRadius);
            Assert.Equal(0.05, back.TorsionalFriction.OdeSlip);
        }

        private static Link CollisionLink(Surface surface)
        {
            var link = new Link { Name = "l" };
            link.Collisions.Add(new Collision { Name = "c", SurfaceInfo = surface });
            return link;
        }

        // ---- Visual / Material -----------------------------------------------------------------------

        [Fact]
        public void Visual_WritesFlagsAndOnlyWritesLaserRetroWhenSet()
        {
            var elem = new Visual { Name = "v" }.ToElement();
            Assert.Equal("true", Text(elem, "cast_shadows"));
            Assert.Equal("0", Text(elem, "transparency"));
            Assert.Equal("4294967295", Text(elem, "visibility_flags"));
            Assert.Null(elem.FindElement("laser_retro"));
            Assert.Null(elem.FindElement("meta"));
            Assert.Null(elem.FindElement("material"));

            var visual = new Visual { Name = "v", CastShadows = false, Transparency = 0.3f, HasLaserRetro = true, LaserRetro = 7, MetaLayer = 2 };
            visual.AddPlugin(new Plugin("libp.so", "p"));
            var link = new Link { Name = "l" };
            link.Visuals.Add(visual);

            elem = visual.ToElement();
            Assert.Equal("0.3", Text(elem, "transparency"));
            Assert.Equal("7", Text(elem, "laser_retro"));
            Assert.Equal("2", Text(elem.FindElement("meta")!, "layer"));

            var back = Reload(link, out _).Visuals[0];
            Assert.False(back.CastShadows);
            Assert.Equal(0.3f, back.Transparency);
            Assert.Equal(0xFFFFFFFFu, back.VisibilityFlags);
            Assert.True(back.HasLaserRetro);
            Assert.Equal(7.0, back.LaserRetro);
            Assert.Equal(2, back.MetaLayer);
            Assert.Equal("p", back.Plugins[0].Name);
            Assert.Equal("libp.so", back.Plugins[0].Filename);
        }

        [Fact]
        public void Material_WritesColorsAndShaderButNoScriptByDefault()
        {
            var elem = new Material().ToElement();
            Assert.Equal("material", elem.Name);
            Assert.Equal("0 0 0 1", Text(elem, "ambient"));
            Assert.Equal("1 1 1 1", Text(elem, "diffuse"));
            Assert.Equal("true", Text(elem, "lighting"));
            Assert.Equal("false", Text(elem, "double_sided"));
            Assert.Equal("pixel", elem.FindElement("shader")!.GetAttribute("type")!.GetAsString());
            Assert.Null(elem.FindElement("script"));
            Assert.Null(elem.FindElement("pbr"));
            Assert.Null(elem.FindElement("shininess"));
        }

        [Theory]
        [InlineData(ShaderType.Pixel, "pixel")]
        [InlineData(ShaderType.Vertex, "vertex")]
        [InlineData(ShaderType.NormalMapObjectSpace, "normal_map_object_space")]
        [InlineData(ShaderType.NormalMapTangentSpace, "normal_map_tangent_space")]
        public void Material_ShaderTypesRoundTrip(ShaderType shader, string text)
        {
            var material = new Material { Shader = shader, NormalMap = "n.png" };
            var elem = material.ToElement();
            Assert.Equal(text, elem.FindElement("shader")!.GetAttribute("type")!.GetAsString());

            var link = new Link { Name = "l" };
            link.Visuals.Add(new Visual { Name = "v", MaterialInfo = material });
            var back = Reload(link, out _).Visuals[0].MaterialInfo!;
            Assert.Equal(shader, back.Shader);
            Assert.Equal("n.png", back.NormalMap);
        }

        [Fact]
        public void Material_ScriptIsWritten_WhenSet()
        {
            var material = new Material { ScriptUri = "file://scripts", ScriptName = "Gazebo/Red" };
            var script = material.ToElement().FindElement("script")!;
            Assert.Equal("file://scripts", Text(script, "uri"));
            Assert.Equal("Gazebo/Red", Text(script, "name"));
        }

        [Fact]
        public void Pbr_OnlyConfiguredWorkflowsAreWritten()
        {
            var metalOnly = new Pbr();
            metalOnly.SetWorkflow(PbrWorkflowType.Metal, new PbrWorkflow { AlbedoMap = "a.png", Metalness = 0.9, Roughness = 0.1 });
            var pbr = metalOnly.ToElement();
            Assert.Equal("pbr", pbr.Name);
            Assert.NotNull(pbr.FindElement("metal"));
            Assert.Null(pbr.FindElement("specular"));
            var metal = pbr.FindElement("metal")!;
            Assert.Equal("a.png", Text(metal, "albedo_map"));
            Assert.Equal("0.9", Text(metal, "metalness"));
            Assert.Equal("0.1", Text(metal, "roughness"));
            Assert.Null(metal.FindElement("glossiness"));

            var specularOnly = new Pbr();
            specularOnly.SetWorkflow(PbrWorkflowType.Specular, new PbrWorkflow { GlossinessMap = "g.png", Glossiness = 0.4 });
            pbr = specularOnly.ToElement();
            Assert.Null(pbr.FindElement("metal"));
            var specular = pbr.FindElement("specular")!;
            Assert.Equal("g.png", Text(specular, "glossiness_map"));
            Assert.Equal("0.4", Text(specular, "glossiness"));
            Assert.Null(specular.FindElement("metalness"));
            // Maps that are not set stay out of the output.
            Assert.Null(specular.FindElement("albedo_map"));
        }

        [Fact]
        public void Pbr_NormalMapTypeAndLightMapUvSetRoundTrip()
        {
            var workflow = new PbrWorkflow
            {
                NormalMap = "n.png", NormalMapType = NormalMapSpace.Object, LightMap = "l.png", LightMapTexCoordSet = 3,
            };
            var material = new Material { PbrMaterial = new Pbr() };
            material.PbrMaterial.SetWorkflow(PbrWorkflowType.Metal, workflow);

            var metal = material.ToElement().FindElement("pbr")!.FindElement("metal")!;
            Assert.Equal("object", metal.FindElement("normal_map")!.GetAttribute("type")!.GetAsString());
            Assert.Equal("3", metal.FindElement("light_map")!.GetAttribute("uv_set")!.GetAsString());

            var link = new Link { Name = "l" };
            link.Visuals.Add(new Visual { Name = "v", MaterialInfo = material });
            var back = Reload(link, out _).Visuals[0].MaterialInfo!.PbrMaterial!.GetWorkflow(PbrWorkflowType.Metal)!;
            Assert.Equal("n.png", back.NormalMap);
            Assert.Equal(NormalMapSpace.Object, back.NormalMapType);
            Assert.Equal("l.png", back.LightMap);
            Assert.Equal(3u, back.LightMapTexCoordSet);
            Assert.Null(link.Visuals[0].MaterialInfo!.PbrMaterial!.GetWorkflow(PbrWorkflowType.Specular));
        }
    }
}
