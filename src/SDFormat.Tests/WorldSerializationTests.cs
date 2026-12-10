// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Focused ToElement() tests for the world area (the broad coverage is RoundTripTests + roundtrip/world.sdf).

using System.Globalization;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class WorldSerializationTests
    {
        private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

        private static Element ParseElement(string xml)
        {
            var (element, errors) = new SdfParser().Parse(xml);
            Assert.Empty(errors);
            Assert.NotNull(element);
            return element!;
        }

        private static Root LoadWorld(string worldXml)
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='1.12'>{worldXml}</sdf>");
            Assert.Empty(errors);
            return root;
        }

        // ---- Gripper ----

        [Fact]
        public void Gripper_ToElement_WritesTheWholeGripper()
        {
            var gripper = new Gripper
            {
                Name = "claw",
                GraspCheckMinContactCount = 3,
                GraspCheckAttachSteps = 30,
                GraspCheckDetachSteps = 50,
                PalmLink = "palm",
            };
            gripper.GripperLinks.Add("finger_left");
            gripper.GripperLinks.Add("finger_right");

            var elem = gripper.ToElement();

            Assert.Equal("gripper", elem.Name);
            Assert.Equal("claw", elem.GetAttribute("name")!.GetAsString());
            var graspCheck = elem.FindElement("grasp_check")!;
            Assert.Equal("3", graspCheck.FindElement("min_contact_count")!.Value!.GetAsString());
            Assert.Equal("30", graspCheck.FindElement("attach_steps")!.Value!.GetAsString());
            Assert.Equal("50", graspCheck.FindElement("detach_steps")!.Value!.GetAsString());
            Assert.Equal(2, elem.Children.Count(c => c.Name == "gripper_link"));
            Assert.Equal("palm", elem.FindElement("palm_link")!.Value!.GetAsString());

            var reloaded = new Gripper();
            Assert.Empty(reloaded.Load(ParseElement(elem.ToString())));
            Assert.Equal("claw", reloaded.Name);
            Assert.Equal(3, reloaded.GraspCheckMinContactCount);
            Assert.Equal(30, reloaded.GraspCheckAttachSteps);
            Assert.Equal(50, reloaded.GraspCheckDetachSteps);
            Assert.Equal(new[] { "finger_left", "finger_right" }, reloaded.GripperLinks);
            Assert.Equal("palm", reloaded.PalmLink);
        }

        // ---- Root version ----

        [Fact]
        public void Root_ToElement_DeclaresTheLatestVersionForAConvertedFile()
        {
            var root = new Root();
            root.Load(Path.Combine(DataDir, "test_converter_v1_4.sdf"));

            var xml = root.ToElement().ToString();

            Assert.Equal(SdfDocument.DefaultVersion, root.ToElement().GetAttribute("version")!.GetAsString());
            var reloaded = new Root();
            reloaded.LoadSdfString(xml);
            Assert.Equal(SdfDocument.DefaultVersion, reloaded.Version);
            Assert.Equal(SdfDocument.DefaultVersion, reloaded.ToElement().GetAttribute("version")!.GetAsString());
        }

        [Fact]
        public void Root_ToElement_DoesNotDeclareTheOldVersionOverLatestContent()
        {
            // An unconverted tree keeps the version it was written with.
            var sdf = new Element { Name = "sdf" };
            sdf.SetAttributeValue("version", "1.4");
            sdf.AddElement("world").SetAttributeValue("name", "old");
            var root = new Root();
            root.LoadFromElement(sdf);
            Assert.Equal("1.4", root.Version);

            var written = root.ToElement();

            Assert.Equal(SdfDocument.DefaultVersion, written.GetAttribute("version")!.GetAsString());
        }

        // ---- Physics ----

        [Fact]
        public void Physics_MultipleProfiles_KeepNamesTypesAndTheDefault()
        {
            var world = new World { Name = "w" };
            world.PhysicsProfiles.Add(new Physics { Name = "slow", IsDefault = false, EngineType = "bullet", MaxStepSize = 0.01 });
            world.PhysicsProfiles.Add(new Physics { Name = "fast", IsDefault = true, EngineType = "dart", MaxStepSize = 0.0005, MaxContacts = 7 });
            world.PhysicsProfiles.Add(new Physics { Name = "plain", IsDefault = false });
            var root = new Root();
            root.Worlds.Add(world);

            var reloaded = new Root();
            Assert.Empty(reloaded.LoadSdfString(root.ToElement().ToString()));

            var profiles = reloaded.Worlds[0].PhysicsProfiles;
            Assert.Equal(new[] { "slow", "fast", "plain" }, profiles.Select(p => p.Name));
            Assert.Equal(new[] { false, true, false }, profiles.Select(p => p.IsDefault));
            Assert.Equal(new[] { "bullet", "dart", "ode" }, profiles.Select(p => p.EngineType));
            Assert.Equal(0.01, profiles[0].MaxStepSize);
            Assert.Equal(0.0005, profiles[1].MaxStepSize);
            Assert.Equal(7, profiles[1].MaxContacts);
            Assert.Equal("fast", reloaded.Worlds[0].PhysicsDefault!.Name);
        }

        [Fact]
        public void Physics_EngineParameters_AreWrittenOnlyForTheEnginesThatAreSet()
        {
            var physics = new Physics { Name = "p", Ode = new PhysicsOde { SolverIters = 99, ConstraintsErp = 0.5 } };

            var elem = physics.ToElement();

            Assert.NotNull(elem.FindElement("ode"));
            Assert.Null(elem.FindElement("bullet"));
            Assert.Null(elem.FindElement("simbody"));
            Assert.Null(elem.FindElement("dart"));
            Assert.Equal("99", elem.FindElement("ode")!.FindElement("solver")!.FindElement("iters")!.Value!.GetAsString());
            Assert.Equal("0.5", elem.FindElement("ode")!.FindElement("constraints")!.FindElement("erp")!.Value!.GetAsString());
        }

        // ---- Plugin ----

        [Fact]
        public void Plugin_Content_SurvivesXmlSpecialCharacters()
        {
            var plugin = new Plugin("libspecial.so", "special",
                "<config key='a&amp;b' note=\"it's &lt;ok&gt;\">x &lt; y &amp;&amp; z</config><other>1</other>");
            Assert.Equal(2, plugin.Contents.Count);

            var xml = plugin.ToElement().ToString();

            Assert.Contains("&amp;", xml);
            Assert.Contains("&lt;", xml);
            Assert.DoesNotContain("x < y", xml);

            var reloaded = new Plugin();
            Assert.Empty(reloaded.Load(ParseElement(xml)));
            Assert.Equal("special", reloaded.Name);
            Assert.Equal("libspecial.so", reloaded.Filename);
            Assert.Equal(2, reloaded.Contents.Count);
            var config = reloaded.Contents[0];
            Assert.Equal("a&b", config.GetAttribute("key")!.GetAsString());
            Assert.Equal("it's <ok>", config.GetAttribute("note")!.GetAsString());
            Assert.Equal("x < y && z", config.Value!.GetAsString());
            Assert.Equal("1", reloaded.Contents[1].Value!.GetAsString());
        }

        [Fact]
        public void Plugin_Attributes_WithSpecialCharactersRoundTrip()
        {
            var plugin = new Plugin { Name = "a&b<c>'d\"", Filename = "lib&.so" };

            var reloaded = new Plugin();
            reloaded.Load(ParseElement(plugin.ToElement().ToString()));

            Assert.Equal(plugin.Name, reloaded.Name);
            Assert.Equal(plugin.Filename, reloaded.Filename);
        }

        // ---- State / actor details ----

        [Fact]
        public void State_Times_AreWrittenAsSecondsAndNanoseconds()
        {
            var state = new State { WorldName = "w", SimTime = 12.34, WallTime = 0.5, RealTime = 0, Iterations = 18446744073709551615UL };

            var elem = state.ToElement();

            Assert.Equal("12 340000000", elem.FindElement("sim_time")!.Value!.GetAsString());
            Assert.Equal("0 500000000", elem.FindElement("wall_time")!.Value!.GetAsString());
            Assert.Equal("0 0", elem.FindElement("real_time")!.Value!.GetAsString());

            var reloaded = new State();
            Assert.Empty(reloaded.Load(ParseElement(elem.ToString())));
            Assert.Equal(12.34, reloaded.SimTime, 9);
            Assert.Equal(0.5, reloaded.WallTime, 9);
            Assert.Equal(18446744073709551615UL, reloaded.Iterations);
        }

        [Fact]
        public void State_PlainSecondsAndSecNsecBothLoad()
        {
            var plain = new State();
            plain.Load(ParseElement("<state world_name='w'><sim_time>3.25</sim_time></state>"));
            var split = new State();
            split.Load(ParseElement("<state world_name='w'><sim_time>3 250000000</sim_time></state>"));

            Assert.Equal(3.25, plain.SimTime, 9);
            Assert.Equal(3.25, split.SimTime, 9);
        }

        [Fact]
        public void Trajectory_Tension_IsAnAttribute()
        {
            var trajectory = new Trajectory { Id = 3, Type = "walk", Tension = 0.25 };
            trajectory.Waypoints.Add(new Waypoint { Time = 1.5, Pose = new Pose3d(1, 2, 3, 0, 0, 0.5) });

            var elem = trajectory.ToElement();

            Assert.Equal("3", elem.GetAttribute("id")!.GetAsString());
            Assert.Equal("walk", elem.GetAttribute("type")!.GetAsString());
            Assert.Equal("0.25", elem.GetAttribute("tension")!.GetAsString());
            Assert.Null(elem.FindElement("tension"));

            var reloaded = new Trajectory();
            Assert.Empty(reloaded.Load(ParseElement(elem.ToString())));
            Assert.Equal(3UL, reloaded.Id);
            Assert.Equal(0.25, reloaded.Tension);
            Assert.Single(reloaded.Waypoints);
            Assert.Equal(1.5, reloaded.Waypoints[0].Time);
        }

        [Fact]
        public void World_ToElement_UsesInvariantCultureForNumbers()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var world = new World { Name = "w", Gravity = new Vector3d(0, 0, -1.5) };
                world.PhysicsProfiles.Add(new Physics { MaxStepSize = 0.25 });
                world.AtmosphereInfo = new Atmosphere { Pressure = 1000.5 };

                var xml = world.ToElement().ToString();

                Assert.Contains("0.25", xml);
                Assert.Contains("1000.5", xml);
                Assert.DoesNotContain("0,25", xml);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Fact]
        public void World_UnresolvedIncludes_AreWrittenAsIncludes()
        {
            var world = new World { Name = "w" };
            world.Includes.Add(new Include { Uri = "model://never_resolved", Name = "kept" });

            var elem = world.ToElement();

            Assert.Single(elem.Children, c => c.Name == "include");
        }
    }
}
