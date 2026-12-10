// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Serializing worlds and models that have <include>s: a resolved include is written through the entity it
// loaded, an unresolved one as <include> again; and Include itself round trips.

using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class IncludeSerializationTests : IncludeTestBase
    {
        private static Include ParseInclude(string xml)
        {
            var (element, errors) = new SdfParser().Parse(xml);
            Assert.Empty(errors);
            var (include, includeErrors) = Include.Load(element!);
            Assert.Empty(includeErrors);
            return include;
        }

        private static int Count(string text, string part)
        {
            int count = 0;
            for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
                count++;
            return count;
        }

        // ---- Resolved includes --------------------------------------------------------------------------

        [Fact]
        public void ResolvedInclude_IsWrittenAsTheModelItLoaded_NotAsAnInclude()
        {
            AddModel("box", Box("box", "base_link"));

            var (world, errors) = LoadWorld(Inc("model://box", "<name>crate</name><pose>1 2 3 0 0 0</pose><static>true</static>"), Config());
            var text = world.ToElement().ToString();

            AssertNoErrors(errors);
            Assert.DoesNotContain("<include", text);
            Assert.Contains("<model name='crate'>", text);
            Assert.Contains("<link name='base_link'", text);
        }

        [Fact]
        public void ResolvedInclude_RoundTripsWithoutAnyParserConfig()
        {
            AddModel("box", Box("box", "base_link", "0 0 1 0 0 0"));
            AddModel("walker", "<actor name=\"walker\"><skin><filename>s.dae</filename></skin></actor>");
            AddModel("lamp", "<light name=\"lamp\" type=\"point\"/>");

            var (world, errors) = LoadWorld(
                Inc("model://box", "<name>crate</name><pose>1 2 3 0 0 0</pose><static>true</static><plugin name=\"p\" filename=\"p.so\"/>") +
                Inc("model://walker") + Inc("model://lamp"), Config());
            AssertNoErrors(errors);

            var first = new Root();
            first.Worlds.Add(world);
            var xml = first.ToElement().ToString();

            var second = new Root();
            AssertNoErrors(second.LoadSdfString(xml, new ParserConfig()));
            var reloaded = second.Worlds[0];

            Assert.Equal("crate", reloaded.Models[0].Name);
            Assert.True(reloaded.Models[0].Static);
            AssertPose(1, 2, 3, 0, 0, 0, reloaded.Models[0].RawPose);
            Assert.Equal("p", Assert.Single(reloaded.Models[0].Plugins).Name);
            Assert.Equal("walker", Assert.Single(reloaded.Actors).Name);
            Assert.Equal("lamp", Assert.Single(reloaded.Lights).Name);
            Assert.Empty(reloaded.Includes);
            Assert.Equal(xml, second.ToElement().ToString());
        }

        [Fact]
        public void MergedInclude_IsWrittenAsItsChildrenWithTheProxyFrame_AndRoundTrips()
        {
            AddModel("robot", "<model name=\"robot\"><link name=\"chassis\"/><link name=\"wheel\"/>" +
                "<joint name=\"j\" type=\"revolute\"><parent>chassis</parent><child>wheel</child>" +
                "<axis><xyz expressed_in=\"__model__\">0 0 1</xyz></axis></joint></model>");

            var (model, errors) = LoadModel("<link name=\"own\"/>" +
                Inc("model://robot", "<pose>1 2 3 0 0 0</pose>", " merge=\"true\""), Config());
            AssertNoErrors(errors);

            var xml = model.ToElement().ToString();
            Assert.DoesNotContain("<include", xml);
            Assert.Contains("name='_merged__robot__model__'", xml);
            Assert.Contains("attached_to='chassis'", xml);
            Assert.Contains("expressed_in='_merged__robot__model__'", xml);
            Assert.Equal(2, Count(xml, "relative_to='_merged__robot__model__'"));

            var reloaded = new Root();
            AssertNoErrors(reloaded.LoadSdfString(SdfDoc(xml), new ParserConfig()));
            Assert.Equal(xml, reloaded.StandaloneModel!.ToElement().ToString());
            Assert.Equal(new[] { "own", "chassis", "wheel" }, reloaded.StandaloneModel.Links.Select(l => l.Name));
        }

        [Fact]
        public void NestedResolvedIncludes_RoundTrip()
        {
            AddModel("wheel", Box("wheel", "rim"));
            AddModel("cart", "<model name=\"cart\"><link name=\"body\"/>" +
                Inc("model://wheel", "<name>w1</name>") + Inc("model://wheel", "<name>w2</name>", "") + "</model>");

            var (world, errors) = LoadWorld(Inc("model://cart"), Config());
            AssertNoErrors(errors);

            var first = new Root();
            first.Worlds.Add(world);
            var xml = first.ToElement().ToString();
            var second = new Root();
            AssertNoErrors(second.LoadSdfString(xml, new ParserConfig()));

            Assert.Equal(xml, second.ToElement().ToString());
            Assert.Equal(new[] { "w1", "w2" }, second.Worlds[0].Models[0].Models.Select(m => m.Name));
        }

        // ---- Unresolved includes ------------------------------------------------------------------------

        [Fact]
        public void UnresolvedInclude_IsWrittenAsInclude_WithEverythingItHad()
        {
            var (world, errors) = LoadWorld(Inc("model://nothing",
                "<name>n</name><static>true</static><placement_frame>pf</placement_frame>" +
                "<pose relative_to=\"r\">1 2 3 0 0 0</pose><plugin name=\"p\" filename=\"p.so\"/>", " merge=\"true\""), Config());
            AssertError(errors, ErrorCode.UriLookup);

            var text = world.ToElement().ToString();

            Assert.Equal(1, Count(text, "<include"));
            Assert.Contains("merge='true'", text);
            Assert.Contains("<uri>model://nothing</uri>", text);
            Assert.Contains("<name>n</name>", text);
            Assert.Contains("<static>true</static>", text);
            Assert.Contains("<placement_frame>pf</placement_frame>", text);
            Assert.Contains("relative_to='r'", text);
            Assert.Contains("<plugin name='p' filename='p.so'", text);
        }

        [Fact]
        public void UnresolvedInclude_RoundTrips_AndKeepsItsError()
        {
            var (world, errors) = LoadWorld(Inc("model://nothing", "<name>n</name><pose>1 2 3 0 0 0</pose>"), Config());
            Assert.Single(errors);
            var first = new Root();
            first.Worlds.Add(world);
            var xml = first.ToElement().ToString();

            var second = new Root();
            var secondErrors = second.LoadSdfString(xml, Config());

            AssertError(secondErrors, ErrorCode.UriLookup, "model://nothing");
            var include = Assert.Single(second.Worlds[0].Includes);
            Assert.Equal("n", include.Name);
            AssertPose(1, 2, 3, 0, 0, 0, include.RawPose);
            Assert.False(include.IsResolved);
            Assert.Equal(xml, second.ToElement().ToString());
        }

        [Fact]
        public void MixedWorld_WritesOnlyTheUnresolvedIncludes()
        {
            AddModel("box", Box("box"));

            var (world, errors) = LoadWorld(
                Inc("model://box") + Inc("model://nothing", "<name>missing</name>") + Inc("model://box", "<name>box2</name>"), Config());

            Assert.Single(errors);
            var text = world.ToElement().ToString();
            Assert.Equal(1, Count(text, "<include"));
            Assert.Contains("model://nothing", text);
            Assert.Contains("<model name='box'>", text);
            Assert.Contains("<model name='box2'>", text);
        }

        [Fact]
        public void UnresolvedIncludeInsideAModel_IsWrittenInsideTheModel()
        {
            var (model, errors) = LoadModel("<link name=\"own\"/>" + Inc("model://nothing", "<name>missing</name>"), Config());

            Assert.Single(errors);
            var element = model.ToElement();
            var include = Assert.Single(element.Children, c => c.Name == "include");
            Assert.Equal("model://nothing", include.FindElement("uri")!.Value!.GetAsString());
        }

        [Fact]
        public void IncludeWithAnIdentityPose_KeepsItsPose_WhenWrittenAgain()
        {
            var include = ParseInclude("<include><uri>model://x</uri><pose>0 0 0 0 0 0</pose></include>");

            var text = include.ToElement().ToString();

            Assert.True(include.HasPose);
            Assert.Contains("<pose>0 0 0 0 0 0</pose>", text);
        }

        // ---- Include itself ----------------------------------------------------------------------------

        [Fact]
        public void Include_LoadToElementLoad_KeepsEveryProperty()
        {
            var original = ParseInclude(
                "<include merge=\"true\"><uri>model://x</uri><name>nm</name><static>false</static>" +
                "<placement_frame>pf</placement_frame><pose relative_to=\"fr\">1 2 3 0 0 0.5</pose>" +
                "<plugin name=\"a\" filename=\"a.so\"/><plugin name=\"b\" filename=\"b.so\"/></include>");

            var copy = ParseInclude(original.ToElement().ToString());

            Assert.Equal(original.Uri, copy.Uri);
            Assert.Equal(original.Name, copy.Name);
            Assert.Equal(original.Merge, copy.Merge);
            Assert.Equal(original.Static, copy.Static);
            Assert.Equal(false, copy.Static);
            Assert.Equal(original.PlacementFrame, copy.PlacementFrame);
            Assert.Equal(original.PoseRelativeTo, copy.PoseRelativeTo);
            Assert.Equal(original.RawPose, copy.RawPose);
            Assert.Equal(new[] { "a", "b" }, copy.Plugins.Select(p => p.Name));
            Assert.Equal(original.ToElement().ToString(), copy.ToElement().ToString());
        }

        [Fact]
        public void Include_WithOnlyAUri_WritesOnlyTheUri()
        {
            var text = new Include { Uri = "model://x" }.ToElement().ToString();

            Assert.Contains("<uri>model://x</uri>", text);
            Assert.DoesNotContain("<name>", text);
            Assert.DoesNotContain("<pose", text);
            Assert.DoesNotContain("<static>", text);
            Assert.DoesNotContain("<placement_frame>", text);
            Assert.DoesNotContain("merge", text);
        }

        [Fact]
        public void Include_WithOnlyARelativeTo_WritesThePose()
        {
            var text = new Include { Uri = "model://x", PoseRelativeTo = "somewhere" }.ToElement().ToString();

            Assert.Contains("relative_to='somewhere'", text);
            Assert.Contains("<pose", text);
        }

        [Fact]
        public void Include_BuiltInCode_CanBeApplied()
        {
            AddModel("box", Box("box"));
            var include = new Include
            {
                Uri = "model://box",
                Name = "built",
                Static = true,
                RawPose = new Pose3d(1, 2, 3, 0, 0, 0),
            };
            var world = new World { Name = "w" };

            var errors = include.ResolveAndApply(world, Config());

            AssertNoErrors(errors);
            Assert.True(include.IsResolved);
            var model = Assert.Single(world.Models);
            Assert.Equal("built", model.Name);
            Assert.True(model.Static);
            AssertPose(1, 2, 3, 0, 0, 0, model.RawPose);
        }

        [Fact]
        public void Include_BuiltInCode_CanBeAppliedToAModel()
        {
            AddModel("box", Box("box"));
            var include = new Include { Uri = "model://box", Name = "inner" };
            var model = new Model { Name = "outer" };

            var errors = include.ResolveAndApply(model, Config());

            AssertNoErrors(errors);
            Assert.Equal("inner", Assert.Single(model.Models).Name);
        }

        [Fact]
        public void Include_BuiltInCode_WithAnIdentityPoseMarkedAsSet_ReplacesThePose()
        {
            AddModel("box", Box("box", "base", "4 4 4 0 0 0"));
            var world = new World { Name = "w" };

            new Include { Uri = "model://box", HasPose = true }.ResolveAndApply(world, Config());
            new Include { Uri = "model://box", Name = "keeps" }.ResolveAndApply(world, Config());

            Assert.Equal(Pose3d.Zero, world.Models[0].RawPose);
            AssertPose(4, 4, 4, 0, 0, 0, world.Models[1].RawPose);
        }
    }
}
