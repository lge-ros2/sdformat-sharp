// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The programmatic DOM API: Add*/Clear*/*ByName/*ByIndex/*NameExists of World, Model, Link, Joint and Actor, and the
// "::" scoped lookups of nested models. Mirrors libsdformat's Model_TEST.cc / World_TEST.cc / Link_TEST.cc /
// Joint_TEST.cc / Actor_TEST.cc and the relevant parts of test/integration/model_dom.cc and world_dom.cc.

using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class BuilderApiTests
    {
        private static Link L(string name) => new Link { Name = name };
        private static Joint J(string name) => new Joint { Name = name };
        private static Frame F(string name) => new Frame { Name = name };
        private static Model M(string name) => new Model { Name = name };
        private static Visual V(string name) => new Visual { Name = name };
        private static Collision C(string name) => new Collision { Name = name };
        private static Sensor S(string name) => new Sensor { Name = name };
        private static Light Li(string name) => new Light { Name = name };

        /// <summary>outer { link l0, joint j0, frame f0, model a { link la, joint ja, frame fa, model b { link lb } } }</summary>
        private static Model Nested()
        {
            var b = M("b");
            b.AddLink(L("lb"));
            b.AddJoint(J("jb"));
            b.AddFrame(F("fb"));

            var a = M("a");
            a.AddLink(L("la"));
            a.AddJoint(J("ja"));
            a.AddFrame(F("fa"));
            Assert.True(a.AddModel(b));

            var outer = M("outer");
            outer.AddLink(L("l0"));
            outer.AddJoint(J("j0"));
            outer.AddFrame(F("f0"));
            Assert.True(outer.AddModel(a));
            return outer;
        }

        // ---- Model: add / count / lookup ----

        [Fact]
        public void Model_NewModel_IsEmpty()
        {
            var model = new Model();
            Assert.Equal(0, model.LinkCount);
            Assert.Equal(0, model.JointCount);
            Assert.Equal(0, model.FrameCount);
            Assert.Equal(0, model.ModelCount);
            Assert.Null(model.CanonicalLink);
            Assert.Equal(string.Empty, model.Name);
            Assert.False(model.Static);
            Assert.False(model.SelfCollide);
            Assert.True(model.AllowAutoDisable);
            Assert.False(model.EnableWind);
            Assert.Equal(Pose3d.Zero, model.RawPose);
            Assert.Equal(string.Empty, model.PoseRelativeTo);
            Assert.Equal(string.Empty, model.PlacementFrameName);
            Assert.Null(model.Element);
        }

        [Fact]
        public void Model_AddLink_StoresTheSameInstanceAndCounts()
        {
            var model = M("m");
            var l0 = L("l0");
            var l1 = L("l1");

            Assert.True(model.AddLink(l0));
            Assert.True(model.AddLink(l1));

            Assert.Equal(2, model.LinkCount);
            Assert.Same(l0, model.LinkByIndex(0));
            Assert.Same(l1, model.LinkByIndex(1));
            Assert.Same(l1, model.LinkByName("l1"));
            Assert.True(model.LinkNameExists("l0"));
            Assert.False(model.LinkNameExists("l2"));
            Assert.Null(model.LinkByName("l2"));
        }

        [Fact]
        public void Model_AddLink_DuplicateNameIsRejectedAndNotAdded()
        {
            var model = M("m");
            var first = L("l");
            first.RawPose = new Pose3d(1, 2, 3, 0, 0, 0);
            Assert.True(model.AddLink(first));

            Assert.False(model.AddLink(L("l")));

            Assert.Equal(1, model.LinkCount);
            Assert.Same(first, model.LinkByName("l"));
        }

        [Fact]
        public void Model_AddJoint_DuplicateNameIsRejectedAndNotAdded()
        {
            var model = M("m");
            var first = J("j");
            Assert.True(model.AddJoint(first));
            Assert.False(model.AddJoint(J("j")));
            Assert.Equal(1, model.JointCount);
            Assert.Same(first, model.JointByName("j"));
            Assert.True(model.JointNameExists("j"));
            Assert.False(model.JointNameExists("k"));
        }

        [Fact]
        public void Model_AddFrame_DuplicateNameIsRejectedAndNotAdded()
        {
            var model = M("m");
            var first = F("f");
            Assert.True(model.AddFrame(first));
            Assert.False(model.AddFrame(F("f")));
            Assert.Equal(1, model.FrameCount);
            Assert.Same(first, model.FrameByName("f"));
            Assert.True(model.FrameNameExists("f"));
            Assert.False(model.FrameNameExists("g"));
        }

        [Fact]
        public void Model_AddModel_DuplicateNameIsRejectedAndNotAdded()
        {
            var model = M("m");
            var first = M("n");
            Assert.True(model.AddModel(first));
            Assert.False(model.AddModel(M("n")));
            Assert.Equal(1, model.ModelCount);
            Assert.Same(first, model.ModelByName("n"));
            Assert.True(model.ModelNameExists("n"));
            Assert.False(model.ModelNameExists("o"));
        }

        [Fact]
        public void Model_EntityKindsHaveSeparateNameSpacesForTheAddMethods()
        {
            // libsdformat's Model::Add* only look at their own kind: a link and a joint may share a name here
            // (the frame-semantics graph rejects that later, when the graphs are built).
            var model = M("m");
            Assert.True(model.AddLink(L("x")));
            Assert.True(model.AddJoint(J("x")));
            Assert.True(model.AddFrame(F("x")));
            Assert.True(model.AddModel(M("x")));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(2)]
        [InlineData(100)]
        public void Model_ByIndex_OutOfRangeIsNull(int index)
        {
            var model = M("m");
            model.AddLink(L("a"));
            model.AddLink(L("b"));
            model.AddJoint(J("a"));
            model.AddJoint(J("b"));
            model.AddFrame(F("a"));
            model.AddFrame(F("b"));
            model.AddModel(M("a"));
            model.AddModel(M("b"));

            Assert.Null(model.LinkByIndex(index));
            Assert.Null(model.JointByIndex(index));
            Assert.Null(model.FrameByIndex(index));
            Assert.Null(model.ModelByIndex(index));
        }

        [Fact]
        public void Model_ByIndex_ValidRangeFollowsInsertionOrder()
        {
            var model = M("m");
            model.AddJoint(J("z"));
            model.AddJoint(J("a"));
            model.AddFrame(F("z"));
            model.AddFrame(F("a"));
            model.AddModel(M("z"));
            model.AddModel(M("a"));

            Assert.Equal("z", model.JointByIndex(0)!.Name);
            Assert.Equal("a", model.JointByIndex(1)!.Name);
            Assert.Equal("z", model.FrameByIndex(0)!.Name);
            Assert.Equal("a", model.FrameByIndex(1)!.Name);
            Assert.Equal("z", model.ModelByIndex(0)!.Name);
            Assert.Equal("a", model.ModelByIndex(1)!.Name);
        }

        [Fact]
        public void Model_ClearMethods_EmptyOnlyTheirOwnCollection()
        {
            var model = M("m");
            model.AddLink(L("l"));
            model.AddJoint(J("j"));
            model.AddFrame(F("f"));
            model.AddModel(M("n"));
            model.AddPlugin(new Plugin("lib.so", "p"));

            model.ClearLinks();
            Assert.Equal(0, model.LinkCount);
            Assert.Equal(1, model.JointCount);
            model.ClearJoints();
            Assert.Equal(0, model.JointCount);
            Assert.Equal(1, model.FrameCount);
            model.ClearFrames();
            Assert.Equal(0, model.FrameCount);
            Assert.Equal(1, model.ModelCount);
            model.ClearModels();
            Assert.Equal(0, model.ModelCount);
            Assert.Single(model.Plugins);
            model.ClearPlugins();
            Assert.Empty(model.Plugins);
        }

        [Fact]
        public void Model_AfterClear_TheNameIsFreeAgain()
        {
            var model = M("m");
            Assert.True(model.AddLink(L("l")));
            Assert.False(model.AddLink(L("l")));
            model.ClearLinks();
            Assert.False(model.LinkNameExists("l"));
            Assert.True(model.AddLink(L("l")));
            Assert.Equal(1, model.LinkCount);
        }

        [Fact]
        public void Model_AddPlugin_KeepsOrderAndAllowsDuplicates()
        {
            var model = M("m");
            model.AddPlugin(new Plugin("a.so", "p"));
            model.AddPlugin(new Plugin("b.so", "p"));
            Assert.Equal(2, model.Plugins.Count);
            Assert.Equal("a.so", model.Plugins[0].Filename);
            Assert.Equal("b.so", model.Plugins[1].Filename);
        }

        // ---- Model: nested "::" lookups ----

        [Fact]
        public void Model_ModelByName_ResolvesScopedNames()
        {
            var outer = Nested();
            Assert.Equal("a", outer.ModelByName("a")!.Name);
            Assert.Equal("b", outer.ModelByName("a::b")!.Name);
            Assert.Same(outer.ModelByName("a")!.ModelByName("b"), outer.ModelByName("a::b"));
            Assert.True(outer.ModelNameExists("a::b"));
            Assert.Null(outer.ModelByName("b"));
            Assert.Null(outer.ModelByName("a::c"));
            Assert.Null(outer.ModelByName("c::b"));
            Assert.Null(outer.ModelByName("a::b::c"));
            Assert.Null(outer.ModelByName("a::"));
            Assert.Null(outer.ModelByName("::a"));
            Assert.Null(outer.ModelByName(""));
        }

        [Fact]
        public void Model_LinkByName_ResolvesScopedNames()
        {
            var outer = Nested();
            Assert.Equal("l0", outer.LinkByName("l0")!.Name);
            Assert.Equal("la", outer.LinkByName("a::la")!.Name);
            Assert.Equal("lb", outer.LinkByName("a::b::lb")!.Name);
            Assert.Same(outer.ModelByName("a::b")!.LinkByName("lb"), outer.LinkByName("a::b::lb"));
            Assert.True(outer.LinkNameExists("a::b::lb"));

            Assert.Null(outer.LinkByName("la"));
            Assert.Null(outer.LinkByName("a::lb"));
            Assert.Null(outer.LinkByName("a::b::la"));
            Assert.Null(outer.LinkByName("c::la"));
            Assert.False(outer.LinkNameExists("a::nope"));
        }

        [Fact]
        public void Model_JointByNameAndFrameByName_ResolveScopedNames()
        {
            var outer = Nested();
            Assert.Equal("ja", outer.JointByName("a::ja")!.Name);
            Assert.Equal("jb", outer.JointByName("a::b::jb")!.Name);
            Assert.True(outer.JointNameExists("a::b::jb"));
            Assert.Null(outer.JointByName("ja"));
            Assert.False(outer.JointNameExists("a::jb"));

            Assert.Equal("fa", outer.FrameByName("a::fa")!.Name);
            Assert.Equal("fb", outer.FrameByName("a::b::fb")!.Name);
            Assert.True(outer.FrameNameExists("a::b::fb"));
            Assert.Null(outer.FrameByName("fa"));
            Assert.False(outer.FrameNameExists("a::fb"));
        }

        [Fact]
        public void Model_ScopedName_FallsBackToAVerbatimMatchWhenTheNestedModelIsMissing()
        {
            // libsdformat still allows "::" inside a name until the character is reserved.
            var model = M("m");
            Assert.True(model.AddLink(L("odd::link")));
            Assert.True(model.AddJoint(J("odd::joint")));
            Assert.True(model.AddFrame(F("odd::frame")));

            Assert.NotNull(model.LinkByName("odd::link"));
            Assert.NotNull(model.JointByName("odd::joint"));
            Assert.NotNull(model.FrameByName("odd::frame"));
            Assert.False(model.AddLink(L("odd::link")));
        }

        [Fact]
        public void Model_Add_RejectsANameThatAScopedLookupAlreadyFinds()
        {
            var outer = Nested();

            Assert.False(outer.AddLink(L("a::la")));
            Assert.False(outer.AddJoint(J("a::b::jb")));
            Assert.False(outer.AddFrame(F("a::fa")));
            Assert.False(outer.AddModel(M("a::b")));

            Assert.Equal(1, outer.LinkCount);
            Assert.Equal(1, outer.JointCount);
            Assert.Equal(1, outer.FrameCount);
            Assert.Equal(1, outer.ModelCount);
        }

        [Fact]
        public void Model_Add_AcceptsNamesOfADifferentScope()
        {
            var outer = Nested();
            // "la" exists in "a" but not in outer's own scope.
            Assert.True(outer.AddLink(L("la")));
            Assert.Equal(2, outer.LinkCount);
        }

        // ---- Model: canonical link ----

        [Fact]
        public void Model_CanonicalLink_DefaultsToTheFirstLink()
        {
            var model = M("m");
            model.AddLink(L("first"));
            model.AddLink(L("second"));

            Assert.Same(model.LinkByIndex(0), model.CanonicalLink);
            var (link, name) = model.CanonicalLinkAndRelativeName();
            Assert.Same(model.LinkByIndex(0), link);
            Assert.Equal("first", name);
            Assert.Equal(string.Empty, model.CanonicalLinkName);
        }

        [Fact]
        public void Model_CanonicalLink_FollowsTheNamedLink()
        {
            var model = M("m");
            model.AddLink(L("first"));
            model.AddLink(L("second"));
            model.CanonicalLinkName = "second";

            Assert.Same(model.LinkByIndex(1), model.CanonicalLink);
            Assert.Equal("second", model.CanonicalLinkAndRelativeName().Name);
        }

        [Fact]
        public void Model_CanonicalLink_NamedLinkThatDoesNotExistGivesNullButKeepsTheName()
        {
            var model = M("m");
            model.AddLink(L("first"));
            model.CanonicalLinkName = "ghost";

            var (link, name) = model.CanonicalLinkAndRelativeName();
            Assert.Null(link);
            Assert.Equal("ghost", name);
            Assert.Null(model.CanonicalLink);
        }

        [Fact]
        public void Model_CanonicalLink_CanBeScoped()
        {
            var outer = Nested();
            outer.CanonicalLinkName = "a::b::lb";
            Assert.Same(outer.LinkByName("a::b::lb"), outer.CanonicalLink);
            Assert.Equal("a::b::lb", outer.CanonicalLinkAndRelativeName().Name);
        }

        [Fact]
        public void Model_CanonicalLink_WithoutOwnLinksIsTheFirstNestedModelsCanonicalLink()
        {
            var inner = M("inner");
            inner.AddLink(L("body"));
            var middle = M("middle");
            middle.AddModel(inner);
            var outer = M("outer");
            outer.AddModel(middle);

            var (link, name) = outer.CanonicalLinkAndRelativeName();
            Assert.Same(inner.LinkByIndex(0), link);
            Assert.Equal("middle::inner::body", name);
            Assert.Same(link, outer.CanonicalLink);
        }

        [Fact]
        public void Model_CanonicalLink_OnlyLooksAtTheFirstNestedModel()
        {
            var firstEmpty = M("first");
            var second = M("second");
            second.AddLink(L("body"));
            var outer = M("outer");
            outer.AddModel(firstEmpty);
            outer.AddModel(second);

            var (link, name) = outer.CanonicalLinkAndRelativeName();
            Assert.Null(link);
            Assert.Equal(string.Empty, name);
        }

        [Fact]
        public void Model_CanonicalLink_OwnLinkWinsOverNestedModels()
        {
            var outer = Nested();
            Assert.Equal("l0", outer.CanonicalLinkAndRelativeName().Name);
        }

        // ---- World ----

        [Fact]
        public void World_NewWorld_HasTheSdfDefaults()
        {
            var world = new World();
            Assert.Equal(string.Empty, world.Name);
            Assert.Equal("default", world.AudioDevice);
            Assert.Equal(new Vector3d(0, 0, -9.8), world.Gravity);
            Assert.Equal(Vector3d.Zero, world.WindLinearVelocity);
            Assert.Equal(5.5645e-6, world.MagneticField.X);
            Assert.Equal(22.8758e-6, world.MagneticField.Y);
            Assert.Equal(-42.3884e-6, world.MagneticField.Z);
            Assert.Equal(0, world.ModelCount);
            Assert.Equal(0, world.ActorCount);
            Assert.Equal(0, world.LightCount);
            Assert.Equal(0, world.FrameCount);
            Assert.Equal(0, world.JointCount);
            Assert.Null(world.SphericalCoordinatesInfo);
            Assert.Null(world.AtmosphereInfo);
            Assert.Null(world.SceneInfo);
            Assert.Null(world.GuiInfo);
        }

        [Fact]
        public void World_AddModel_DuplicateNameIsRejected()
        {
            var world = new World { Name = "w" };
            var first = M("m");
            Assert.True(world.AddModel(first));
            Assert.False(world.AddModel(M("m")));
            Assert.Equal(1, world.ModelCount);
            Assert.Same(first, world.ModelByName("m"));
            Assert.Same(first, world.ModelByIndex(0));
            Assert.Null(world.ModelByIndex(1));
            Assert.Null(world.ModelByIndex(-1));
            Assert.True(world.ModelNameExists("m"));
            Assert.False(world.ModelNameExists("n"));
        }

        [Fact]
        public void World_ModelByName_ResolvesScopedNames()
        {
            var world = new World();
            world.AddModel(Nested());

            Assert.Equal("outer", world.ModelByName("outer")!.Name);
            Assert.Equal("a", world.ModelByName("outer::a")!.Name);
            Assert.Equal("b", world.ModelByName("outer::a::b")!.Name);
            Assert.True(world.ModelNameExists("outer::a::b"));
            Assert.Null(world.ModelByName("a"));
            Assert.Null(world.ModelByName("outer::b"));
            Assert.Null(world.ModelByName("x::a"));
            Assert.Null(world.ModelByName("outer::a::"));
        }

        [Fact]
        public void World_AddActor_AddJoint_AddLight_AddFrame_RejectDuplicates()
        {
            var world = new World();
            var actor = new Actor { Name = "x" };
            var joint = J("x");
            var light = Li("x");
            var frame = F("x");

            Assert.True(world.AddActor(actor));
            Assert.True(world.AddJoint(joint));
            Assert.True(world.AddLight(light));
            Assert.True(world.AddFrame(frame));

            Assert.False(world.AddActor(new Actor { Name = "x" }));
            Assert.False(world.AddJoint(J("x")));
            Assert.False(world.AddLight(Li("x")));
            Assert.False(world.AddFrame(F("x")));

            Assert.Equal(1, world.ActorCount);
            Assert.Equal(1, world.JointCount);
            Assert.Equal(1, world.LightCount);
            Assert.Equal(1, world.FrameCount);
            Assert.Same(actor, world.ActorByName("x"));
            Assert.Same(joint, world.JointByName("x"));
            Assert.Same(light, world.LightByName("x"));
            Assert.Same(frame, world.FrameByName("x"));
        }

        [Fact]
        public void World_ByNameAndExists_ForTheNonModelEntities()
        {
            var world = new World();
            world.AddActor(new Actor { Name = "a1" });
            world.AddActor(new Actor { Name = "a2" });
            world.AddLight(Li("sun"));
            world.AddFrame(F("f"));
            world.AddJoint(J("j"));

            Assert.True(world.ActorNameExists("a2"));
            Assert.False(world.ActorNameExists("a3"));
            Assert.Null(world.ActorByName("a3"));
            Assert.Equal("a1", world.ActorByIndex(0)!.Name);
            Assert.Null(world.ActorByIndex(2));
            Assert.Null(world.ActorByIndex(-1));

            Assert.True(world.LightNameExists("sun"));
            Assert.Null(world.LightByName("moon"));
            Assert.Null(world.LightByIndex(1));

            Assert.True(world.FrameNameExists("f"));
            Assert.Null(world.FrameByName("g"));
            Assert.Null(world.FrameByIndex(1));

            Assert.True(world.JointNameExists("j"));
            Assert.Null(world.JointByName("k"));
            Assert.Null(world.JointByIndex(1));
        }

        [Fact]
        public void World_ClearMethods_EmptyOnlyTheirOwnCollection()
        {
            var world = new World();
            world.AddModel(M("m"));
            world.AddActor(new Actor { Name = "a" });
            world.AddLight(Li("l"));
            world.AddFrame(F("f"));
            world.AddJoint(J("j"));
            world.AddPhysics(new Physics { Name = "p" });
            world.AddPlugin(new Plugin("lib.so", "p"));

            world.ClearModels();
            Assert.Equal(0, world.ModelCount);
            Assert.Equal(1, world.ActorCount);
            world.ClearActors();
            Assert.Equal(0, world.ActorCount);
            Assert.Equal(1, world.LightCount);
            world.ClearLights();
            Assert.Equal(0, world.LightCount);
            Assert.Equal(1, world.FrameCount);
            world.ClearFrames();
            Assert.Equal(0, world.FrameCount);
            Assert.Equal(1, world.JointCount);
            world.ClearJoints();
            Assert.Equal(0, world.JointCount);
            Assert.Equal(1, world.PhysicsCount);
            world.ClearPhysics();
            Assert.Equal(0, world.PhysicsCount);
            Assert.Single(world.Plugins);
            world.ClearPlugins();
            Assert.Empty(world.Plugins);
        }

        [Fact]
        public void World_AddPhysics_RejectsDuplicateNamesAndTracksTheDefault()
        {
            var world = new World();
            Assert.Null(world.PhysicsDefault);

            var slow = new Physics { Name = "slow" };
            var fast = new Physics { Name = "fast", IsDefault = true };
            Assert.True(world.AddPhysics(slow));
            Assert.True(world.AddPhysics(fast));
            Assert.False(world.AddPhysics(new Physics { Name = "slow" }));

            Assert.Equal(2, world.PhysicsCount);
            Assert.Same(slow, world.PhysicsByIndex(0));
            Assert.Same(fast, world.PhysicsByIndex(1));
            Assert.Null(world.PhysicsByIndex(2));
            Assert.Null(world.PhysicsByIndex(-1));
            Assert.True(world.PhysicsNameExists("fast"));
            Assert.False(world.PhysicsNameExists("other"));
            Assert.Same(fast, world.PhysicsDefault);
        }

        [Fact]
        public void World_PhysicsDefault_FallsBackToTheFirstProfileWhenNoneIsFlagged()
        {
            var world = new World();
            var first = new Physics { Name = "first" };
            world.AddPhysics(first);
            world.AddPhysics(new Physics { Name = "second" });

            Assert.Same(first, world.PhysicsDefault);
        }

        [Fact]
        public void Physics_NewPhysics_IsNotTheDefaultProfile()
        {
            var physics = new Physics();
            Assert.False(physics.IsDefault);
            Assert.Equal("default_physics", physics.Name);
            Assert.Equal("ode", physics.EngineType);
            Assert.Equal(0.001, physics.MaxStepSize);
            Assert.Equal(1.0, physics.RealTimeFactor);
            Assert.Equal(1000.0, physics.RealTimeUpdateRate);
            Assert.Equal(20, physics.MaxContacts);
        }

        // ---- Link ----

        [Fact]
        public void Link_NewLink_HasTheSdfDefaults()
        {
            var link = new Link();
            Assert.True(link.EnableGravity);
            Assert.False(link.EnableWind);
            Assert.False(link.Kinematic);
            Assert.False(link.SelfCollide);
            Assert.False(link.AutoInertia);
            Assert.False(link.AutoInertiaSaved);
            Assert.Null(link.Density);
            Assert.Equal(0, link.VisualCount);
            Assert.Equal(0, link.CollisionCount);
            Assert.Equal(0, link.SensorCount);
            Assert.Equal(0, link.LightCount);
            Assert.Equal(0, link.ParticleEmitterCount);
            Assert.Equal(0, link.ProjectorCount);
            Assert.Equal(Pose3d.Zero, link.RawPose);
        }

        [Fact]
        public void Link_AddVisual_Collision_Sensor_Light_RejectDuplicates()
        {
            var link = L("l");
            var visual = V("x");
            var collision = C("x");
            var sensor = S("x");
            var light = Li("x");

            Assert.True(link.AddVisual(visual));
            Assert.True(link.AddCollision(collision));
            Assert.True(link.AddSensor(sensor));
            Assert.True(link.AddLight(light));
            Assert.False(link.AddVisual(V("x")));
            Assert.False(link.AddCollision(C("x")));
            Assert.False(link.AddSensor(S("x")));
            Assert.False(link.AddLight(Li("x")));

            Assert.Equal(1, link.VisualCount);
            Assert.Equal(1, link.CollisionCount);
            Assert.Equal(1, link.SensorCount);
            Assert.Equal(1, link.LightCount);
            Assert.Same(visual, link.VisualByName("x"));
            Assert.Same(collision, link.CollisionByName("x"));
            Assert.Same(sensor, link.SensorByName("x"));
            Assert.Same(light, link.LightByName("x"));
            Assert.True(link.VisualNameExists("x"));
            Assert.True(link.CollisionNameExists("x"));
            Assert.True(link.SensorNameExists("x"));
            Assert.True(link.LightNameExists("x"));
        }

        [Fact]
        public void Link_ByIndexAndByName_MissingEntriesAreNull()
        {
            var link = L("l");
            link.AddVisual(V("v"));
            link.AddCollision(C("c"));
            link.AddSensor(S("s"));
            link.AddLight(Li("li"));

            foreach (var index in new[] { -1, 1, 7 })
            {
                Assert.Null(link.VisualByIndex(index));
                Assert.Null(link.CollisionByIndex(index));
                Assert.Null(link.SensorByIndex(index));
                Assert.Null(link.LightByIndex(index));
            }
            Assert.Equal("v", link.VisualByIndex(0)!.Name);
            Assert.Equal("c", link.CollisionByIndex(0)!.Name);
            Assert.Equal("s", link.SensorByIndex(0)!.Name);
            Assert.Equal("li", link.LightByIndex(0)!.Name);

            Assert.Null(link.VisualByName("nope"));
            Assert.Null(link.CollisionByName("nope"));
            Assert.Null(link.SensorByName("nope"));
            Assert.Null(link.LightByName("nope"));
            Assert.False(link.VisualNameExists("nope"));
            Assert.False(link.CollisionNameExists("nope"));
            Assert.False(link.SensorNameExists("nope"));
            Assert.False(link.LightNameExists("nope"));
        }

        [Fact]
        public void Link_ClearMethods_EmptyOnlyTheirOwnCollection()
        {
            var link = L("l");
            link.AddVisual(V("v"));
            link.AddCollision(C("c"));
            link.AddSensor(S("s"));
            link.AddLight(Li("li"));

            link.ClearVisuals();
            Assert.Equal(0, link.VisualCount);
            Assert.Equal(1, link.CollisionCount);
            link.ClearCollisions();
            Assert.Equal(0, link.CollisionCount);
            Assert.Equal(1, link.SensorCount);
            link.ClearSensors();
            Assert.Equal(0, link.SensorCount);
            Assert.Equal(1, link.LightCount);
            link.ClearLights();
            Assert.Equal(0, link.LightCount);

            Assert.True(link.AddVisual(V("v")));
        }

        private static Element NamedElement(string element, string name)
        {
            var e = new Element { Name = element };
            e.SetAttributeValue("name", name);
            return e;
        }

        [Fact]
        public void Link_ParticleEmitters_AreKeyedByTheirNameAttribute()
        {
            var link = L("l");
            var emitter = NamedElement("particle_emitter", "smoke");

            Assert.True(link.AddParticleEmitter(emitter));
            Assert.False(link.AddParticleEmitter(NamedElement("particle_emitter", "smoke")));
            Assert.True(link.AddParticleEmitter(NamedElement("particle_emitter", "dust")));

            Assert.Equal(2, link.ParticleEmitterCount);
            Assert.Same(emitter, link.ParticleEmitterByIndex(0));
            Assert.Equal("dust", link.ParticleEmitterByIndex(1)!.GetAttribute("name")!.GetAsString());
            Assert.Null(link.ParticleEmitterByIndex(2));
            Assert.Null(link.ParticleEmitterByIndex(-1));
            Assert.Same(emitter, link.ParticleEmitterByName("smoke"));
            Assert.True(link.ParticleEmitterNameExists("dust"));
            Assert.False(link.ParticleEmitterNameExists("fog"));
            Assert.Null(link.ParticleEmitterByName("fog"));

            link.ClearParticleEmitters();
            Assert.Equal(0, link.ParticleEmitterCount);
            Assert.Equal(0, link.ProjectorCount);
        }

        [Fact]
        public void Link_Projectors_AreKeyedByTheirNameAttribute()
        {
            var link = L("l");
            var projector = NamedElement("projector", "beam");

            Assert.True(link.AddProjector(projector));
            Assert.False(link.AddProjector(NamedElement("projector", "beam")));

            Assert.Equal(1, link.ProjectorCount);
            Assert.Same(projector, link.ProjectorByIndex(0));
            Assert.Null(link.ProjectorByIndex(1));
            Assert.Same(projector, link.ProjectorByName("beam"));
            Assert.True(link.ProjectorNameExists("beam"));
            Assert.False(link.ProjectorNameExists("other"));
            Assert.Null(link.ProjectorByName("other"));

            link.ClearProjectors();
            Assert.Equal(0, link.ProjectorCount);
        }

        [Fact]
        public void Link_ParticleEmitterAndProjector_UnnamedElementsCollideAsEmptyNames()
        {
            var link = L("l");
            Assert.True(link.AddParticleEmitter(new Element { Name = "particle_emitter" }));
            Assert.False(link.AddParticleEmitter(new Element { Name = "particle_emitter" }));
            Assert.True(link.ParticleEmitterNameExists(""));
        }

        // ---- Joint ----

        [Fact]
        public void Joint_NewJoint_HasTheSdfDefaults()
        {
            var joint = new Joint();
            Assert.Equal(JointType.Invalid, joint.Type);
            Assert.Equal(string.Empty, joint.ParentName);
            Assert.Equal(string.Empty, joint.ChildName);
            Assert.Null(joint.Axis);
            Assert.Null(joint.Axis2);
            Assert.Equal(0, joint.SensorCount);
            Assert.False(joint.ProvideFeedback);
        }

        [Fact]
        public void Joint_Axes_AreAddressedByIndexZeroAndOne()
        {
            var joint = J("j");
            var first = new JointAxis { Xyz = Vector3d.UnitX };
            var second = new JointAxis { Xyz = Vector3d.UnitY };

            joint.SetAxis(0, first);
            joint.SetAxis(1, second);

            Assert.Same(first, joint.GetAxis(0));
            Assert.Same(second, joint.GetAxis(1));
            Assert.Same(first, joint.Axis);
            Assert.Same(second, joint.Axis2);
            Assert.Null(joint.GetAxis(2));
            Assert.Null(joint.GetAxis(-1));

            // Out-of-range indices are ignored.
            joint.SetAxis(2, new JointAxis());
            joint.SetAxis(-1, new JointAxis());
            Assert.Same(first, joint.Axis);
            Assert.Same(second, joint.Axis2);
        }

        [Fact]
        public void Joint_Sensors_RejectDuplicatesAndSupportLookups()
        {
            var joint = J("j");
            var sensor = S("ft");

            Assert.True(joint.AddSensor(sensor));
            Assert.False(joint.AddSensor(S("ft")));
            Assert.True(joint.AddSensor(S("other")));

            Assert.Equal(2, joint.SensorCount);
            Assert.Same(sensor, joint.SensorByIndex(0));
            Assert.Null(joint.SensorByIndex(2));
            Assert.Null(joint.SensorByIndex(-1));
            Assert.Same(sensor, joint.SensorByName("ft"));
            Assert.Null(joint.SensorByName("none"));
            Assert.True(joint.SensorNameExists("other"));
            Assert.False(joint.SensorNameExists("none"));

            joint.ClearSensors();
            Assert.Equal(0, joint.SensorCount);
        }

        // ---- Actor ----

        [Fact]
        public void Actor_NewActor_HasTheSdfDefaults()
        {
            var actor = new Actor();
            Assert.Equal(1.0, actor.SkinScale);
            Assert.True(actor.ScriptLoop);
            Assert.True(actor.ScriptAutoStart);
            Assert.Equal(0.0, actor.ScriptDelayStart);
            Assert.Equal(0, actor.LinkCount);
            Assert.Equal(0, actor.JointCount);
            Assert.Equal(0, actor.AnimationCount);
            Assert.Equal(0, actor.TrajectoryCount);
        }

        [Fact]
        public void Actor_AddLinkAndAddJoint_RejectDuplicates()
        {
            var actor = new Actor { Name = "a" };
            var link = L("body");
            var joint = J("hip");

            Assert.True(actor.AddLink(link));
            Assert.False(actor.AddLink(L("body")));
            Assert.True(actor.AddJoint(joint));
            Assert.False(actor.AddJoint(J("hip")));

            Assert.Equal(1, actor.LinkCount);
            Assert.Equal(1, actor.JointCount);
            Assert.Same(link, actor.LinkByIndex(0));
            Assert.Same(joint, actor.JointByIndex(0));
            Assert.Null(actor.LinkByIndex(1));
            Assert.Null(actor.LinkByIndex(-1));
            Assert.Null(actor.JointByIndex(1));
            Assert.Null(actor.JointByIndex(-1));
            Assert.True(actor.LinkNameExists("body"));
            Assert.False(actor.LinkNameExists("head"));
            Assert.True(actor.JointNameExists("hip"));
            Assert.False(actor.JointNameExists("knee"));
        }

        [Fact]
        public void Actor_Clear_RemovesLinksJointsAndPlugins()
        {
            var actor = new Actor { Name = "a" };
            actor.AddLink(L("body"));
            actor.AddJoint(J("hip"));
            actor.AddPlugin(new Plugin("lib.so", "p"));

            actor.ClearLinks();
            actor.ClearJoints();
            actor.ClearPlugins();

            Assert.Equal(0, actor.LinkCount);
            Assert.Equal(0, actor.JointCount);
            Assert.Empty(actor.Plugins);
            Assert.True(actor.AddLink(L("body")));
        }

        [Fact]
        public void Actor_AnimationsAndTrajectories_AreAppendedAndIndexed()
        {
            var actor = new Actor { Name = "a" };
            var walk = new Animation { Name = "walk", Filename = "walk.dae" };
            var run = new Animation { Name = "run", Filename = "run.dae" };
            actor.AddAnimation(walk);
            actor.AddAnimation(run);

            Assert.Equal(2, actor.AnimationCount);
            Assert.Same(walk, actor.AnimationByIndex(0));
            Assert.Same(run, actor.AnimationByIndex(1));
            Assert.Null(actor.AnimationByIndex(2));
            Assert.Null(actor.AnimationByIndex(-1));
            Assert.True(actor.AnimationNameExists("run"));
            Assert.False(actor.AnimationNameExists("jump"));

            var trajectory = new Trajectory { Id = 4, Type = "walk" };
            actor.AddTrajectory(trajectory);
            Assert.Equal(1, actor.TrajectoryCount);
            Assert.Same(trajectory, actor.TrajectoryByIndex(0));
            Assert.Null(actor.TrajectoryByIndex(1));
            Assert.Null(actor.TrajectoryByIndex(-1));
            Assert.True(actor.TrajectoryIdExists(4));
            Assert.False(actor.TrajectoryIdExists(5));
        }

        [Fact]
        public void Trajectory_Waypoints_AppendInOrder()
        {
            var trajectory = new Trajectory { Id = 1, Type = "square" };
            trajectory.Waypoints.Add(new Waypoint { Time = 0, Pose = new Pose3d(0, 0, 0, 0, 0, 0) });
            trajectory.Waypoints.Add(new Waypoint { Time = 1.5, Pose = new Pose3d(1, 0, 0, 0, 0, 0) });

            Assert.Equal(2, trajectory.Waypoints.Count);
            Assert.Equal(1.5, trajectory.Waypoints[1].Time);
            Assert.Equal(1.0, trajectory.Waypoints[1].Pose.Position.X);
        }

        // ---- Visual / Sensor / Light plugins ----

        [Fact]
        public void Visual_And_Sensor_Plugins_AddAndClear()
        {
            var visual = V("v");
            var sensor = S("s");
            visual.AddPlugin(new Plugin("v.so", "vp"));
            sensor.AddPlugin(new Plugin("s.so", "sp"));
            sensor.AddPlugin(new Plugin("s2.so", "sp2"));

            Assert.Single(visual.Plugins);
            Assert.Equal(2, sensor.Plugins.Count);
            visual.ClearPlugins();
            sensor.ClearPlugins();
            Assert.Empty(visual.Plugins);
            Assert.Empty(sensor.Plugins);
        }

        // ---- Root ----

        [Fact]
        public void Root_AddWorld_DuplicateNameReturnsAnErrorAndDoesNotAdd()
        {
            var root = new Root();
            Assert.Empty(root.AddWorld(new World { Name = "w" }));

            var errors = root.AddWorld(new World { Name = "w" });

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.DuplicateName, error.Code);
            Assert.Equal(1, root.WorldCount);
            Assert.True(root.WorldNameExists("w"));
            Assert.NotNull(root.WorldByName("w"));
            Assert.Null(root.WorldByName("x"));
            Assert.Null(root.WorldByIndex(1));
            Assert.Null(root.WorldByIndex(-1));
            root.ClearWorlds();
            Assert.Equal(0, root.WorldCount);
        }

        [Fact]
        public void Root_ClearActorLightModel_ResetsTheStandaloneEntities()
        {
            var root = new Root
            {
                StandaloneModel = M("m"),
                StandaloneLight = Li("l"),
                StandaloneActor = new Actor { Name = "a" },
            };
            root.ClearActorLightModel();
            Assert.Null(root.StandaloneModel);
            Assert.Null(root.StandaloneLight);
            Assert.Null(root.StandaloneActor);
        }
    }
}
