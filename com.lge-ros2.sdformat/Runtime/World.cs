// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - World.hh

#nullable enable

using System.Collections.Generic;
using System.Linq;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// A world is a container for models, actors, lights, and other objects.
    /// It also holds environment settings (gravity, atmosphere, scene, etc.).
    /// </summary>
    public class World : SdfElement
    {
        /// <summary>Name of the world.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Audio device URI.</summary>
        public string AudioDevice { get; set; } = "default";

        /// <summary>Wind linear velocity.</summary>
        public Vector3d WindLinearVelocity { get; set; } = Vector3d.Zero;

        /// <summary>Gravity vector (m/s^2).</summary>
        public Vector3d Gravity { get; set; } = new(0, 0, -9.8);

        /// <summary>Magnetic field vector (Tesla).</summary>
        public Vector3d MagneticField { get; set; } = new(5.5645e-6, 22.8758e-6, -42.3884e-6);

        /// <summary>Spherical coordinates.</summary>
        public SphericalCoordinates? SphericalCoordinatesInfo { get; set; }

        /// <summary>Atmosphere settings.</summary>
        public Atmosphere? AtmosphereInfo { get; set; }

        /// <summary>Scene settings.</summary>
        public Scene? SceneInfo { get; set; }

        /// <summary>GUI settings.</summary>
        public Gui? GuiInfo { get; set; }

        /// <summary>Models in this world.</summary>
        public List<Model> Models { get; } = new();

        /// <summary>Actors in this world.</summary>
        public List<Actor> Actors { get; } = new();

        /// <summary>Lights in this world.</summary>
        public List<Light> Lights { get; } = new();

        /// <summary>Frames in this world.</summary>
        public List<Frame> Frames { get; } = new();

        /// <summary>Joints in this world.</summary>
        public List<Joint> Joints { get; } = new();

        /// <summary>Physics profiles.</summary>
        public List<Physics> PhysicsProfiles { get; } = new();

        /// <summary>Plugins.</summary>
        public List<Plugin> Plugins { get; } = new();

        /// <summary>Include elements (before resolution).</summary>
        public List<Include> Includes { get; } = new();

        /// <summary>Road elements.</summary>
        public List<Road> Roads { get; } = new();

        /// <summary>Population elements.</summary>
        public List<Population> Populations { get; } = new();

        /// <summary>State snapshots.</summary>
        public List<State> States { get; } = new();

        // ---- Model accessors ----

        /// <summary>Number of models.</summary>
        public int ModelCount => Models.Count;

        /// <summary>The model at <paramref name="index"/>, or null when out of range.</summary>
        public Model? ModelByIndex(int index) =>
            index >= 0 && index < Models.Count ? Models[index] : null;

        /// <summary>The model named <paramref name="name"/> (<c>"a::b"</c> for nested models), or null.</summary>
        public Model? ModelByName(string name) => Model.FindModel(Models, name);

        /// <summary>Whether <see cref="ModelByName"/> finds a model.</summary>
        public bool ModelNameExists(string name) => ModelByName(name) != null;

        /// <summary>Add a model; false (and nothing added) when the name is already in use.</summary>
        public bool AddModel(Model model)
        {
            if (ModelNameExists(model.Name)) return false;
            Models.Add(model);
            return true;
        }

        /// <summary>Remove all models.</summary>
        public void ClearModels() => Models.Clear();

        // ---- Actor accessors ----

        /// <summary>Number of actors.</summary>
        public int ActorCount => Actors.Count;

        /// <summary>The actor at <paramref name="index"/>, or null when out of range.</summary>
        public Actor? ActorByIndex(int index) =>
            index >= 0 && index < Actors.Count ? Actors[index] : null;

        /// <summary>The actor named <paramref name="name"/>, or null.</summary>
        public Actor? ActorByName(string name) =>
            Actors.FirstOrDefault(a => a.Name == name);

        /// <summary>Whether an actor with this name exists.</summary>
        public bool ActorNameExists(string name) => ActorByName(name) != null;

        /// <summary>Add an actor; false (and nothing added) when the name is already in use.</summary>
        public bool AddActor(Actor actor)
        {
            if (ActorNameExists(actor.Name)) return false;
            Actors.Add(actor);
            return true;
        }

        /// <summary>Remove all actors.</summary>
        public void ClearActors() => Actors.Clear();

        // ---- Light accessors ----

        /// <summary>Number of lights.</summary>
        public int LightCount => Lights.Count;

        /// <summary>The light at <paramref name="index"/>, or null when out of range.</summary>
        public Light? LightByIndex(int index) =>
            index >= 0 && index < Lights.Count ? Lights[index] : null;

        /// <summary>The light named <paramref name="name"/>, or null.</summary>
        public Light? LightByName(string name) =>
            Lights.FirstOrDefault(l => l.Name == name);

        /// <summary>Whether a light with this name exists.</summary>
        public bool LightNameExists(string name) => LightByName(name) != null;

        /// <summary>Add a light; false (and nothing added) when the name is already in use.</summary>
        public bool AddLight(Light light)
        {
            if (LightNameExists(light.Name)) return false;
            Lights.Add(light);
            return true;
        }

        /// <summary>Remove all lights.</summary>
        public void ClearLights() => Lights.Clear();

        // ---- Frame accessors ----

        /// <summary>Number of explicit frames.</summary>
        public int FrameCount => Frames.Count;

        /// <summary>The frame at <paramref name="index"/>, or null when out of range.</summary>
        public Frame? FrameByIndex(int index) =>
            index >= 0 && index < Frames.Count ? Frames[index] : null;

        /// <summary>The frame named <paramref name="name"/>, or null.</summary>
        public Frame? FrameByName(string name) =>
            Frames.FirstOrDefault(f => f.Name == name);

        /// <summary>Whether a frame with this name exists.</summary>
        public bool FrameNameExists(string name) => FrameByName(name) != null;

        /// <summary>Add a frame; false (and nothing added) when the name is already in use.</summary>
        public bool AddFrame(Frame frame)
        {
            if (FrameNameExists(frame.Name)) return false;
            Frames.Add(frame);
            return true;
        }

        /// <summary>Remove all frames.</summary>
        public void ClearFrames() => Frames.Clear();

        // ---- Joint accessors ----

        /// <summary>Number of world-level joints.</summary>
        public int JointCount => Joints.Count;

        /// <summary>The joint at <paramref name="index"/>, or null when out of range.</summary>
        public Joint? JointByIndex(int index) =>
            index >= 0 && index < Joints.Count ? Joints[index] : null;

        /// <summary>The joint named <paramref name="name"/>, or null.</summary>
        public Joint? JointByName(string name) =>
            Joints.FirstOrDefault(j => j.Name == name);

        /// <summary>Whether a joint with this name exists.</summary>
        public bool JointNameExists(string name) => JointByName(name) != null;

        /// <summary>Add a joint; false (and nothing added) when the name is already in use.</summary>
        public bool AddJoint(Joint joint)
        {
            if (JointNameExists(joint.Name)) return false;
            Joints.Add(joint);
            return true;
        }

        /// <summary>Remove all world-level joints.</summary>
        public void ClearJoints() => Joints.Clear();

        // ---- Physics accessors ----

        /// <summary>Number of physics profiles.</summary>
        public int PhysicsCount => PhysicsProfiles.Count;

        /// <summary>The physics profile at <paramref name="index"/>, or null when out of range.</summary>
        public Physics? PhysicsByIndex(int index) =>
            index >= 0 && index < PhysicsProfiles.Count ? PhysicsProfiles[index] : null;

        /// <summary>
        /// The profile flagged <c>default</c>, otherwise the first one (World::PhysicsDefault); null when there
        /// are no profiles.
        /// </summary>
        public Physics? PhysicsDefault =>
            PhysicsProfiles.FirstOrDefault(p => p.IsDefault) ?? (PhysicsProfiles.Count > 0 ? PhysicsProfiles[0] : null);

        /// <summary>Whether a physics profile with this name exists.</summary>
        public bool PhysicsNameExists(string name) =>
            PhysicsProfiles.Any(p => p.Name == name);

        /// <summary>Add a physics profile; false (and nothing added) when the name is already in use.</summary>
        public bool AddPhysics(Physics physics)
        {
            if (PhysicsNameExists(physics.Name)) return false;
            PhysicsProfiles.Add(physics);
            return true;
        }

        /// <summary>Remove all physics profiles.</summary>
        public void ClearPhysics() => PhysicsProfiles.Clear();

        /// <summary>
        /// Build the pose-relative-to graph of this world's scope (rooted at <c>world</c>); the entry point of
        /// <see cref="SemanticPose"/> resolution. Problems found while building are returned in
        /// <paramref name="errors"/>.
        /// </summary>
        public PoseRelativeToGraph BuildPoseRelativeToGraph(out List<SdfError> errors) =>
            PoseRelativeToGraph.Build(this, out errors);

        /// <summary>
        /// Build errors and unresolvable frames of this world's pose-relative-to graph (the pose part of
        /// libsdformat's <c>World::ValidateGraphs</c>).
        /// </summary>
        public List<SdfError> ValidatePoseRelativeToGraph()
        {
            var graph = BuildPoseRelativeToGraph(out var errors);
            errors.AddRange(graph.Validate());
            return errors;
        }

        // ---- Plugin accessors ----
        public void ClearPlugins() => Plugins.Clear();
        public void AddPlugin(Plugin plugin) => Plugins.Add(plugin);

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf) => Load(sdf, null);

        /// <summary>Load from an SDF element with parser configuration for include resolution.</summary>
        public List<SdfError> Load(Element sdf, ParserConfig? config)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var nameAttr = sdf.GetAttribute("name");
            if (nameAttr != null) Name = nameAttr.GetAsString();

            // Gravity
            var gravity = sdf.FindElement("gravity");
            if (gravity?.Value != null) Gravity = gravity.Value.Vector3dValue;

            // Magnetic field
            var magField = sdf.FindElement("magnetic_field");
            if (magField?.Value != null) MagneticField = magField.Value.Vector3dValue;

            // Wind
            if (sdf.HasElement("wind"))
            {
                var wind = sdf.FindElement("wind")!;
                var linearVel = wind.FindElement("linear_velocity");
                if (linearVel?.Value != null) WindLinearVelocity = linearVel.Value.Vector3dValue;
            }

            // Audio device
            var audioDevice = sdf.FindElement("audio");
            if (audioDevice != null)
            {
                var device = audioDevice.FindElement("device");
                if (device?.Value != null) AudioDevice = device.Value.GetAsString();
            }

            // Atmosphere
            if (sdf.HasElement("atmosphere"))
            {
                AtmosphereInfo = new Atmosphere();
                errors.AddRange(AtmosphereInfo.Load(sdf.FindElement("atmosphere")!));
            }

            // Scene
            if (sdf.HasElement("scene"))
            {
                SceneInfo = new Scene();
                errors.AddRange(SceneInfo.Load(sdf.FindElement("scene")!));
            }

            // GUI
            if (sdf.HasElement("gui"))
            {
                GuiInfo = new Gui();
                errors.AddRange(GuiInfo.Load(sdf.FindElement("gui")!));
            }

            // Spherical coordinates
            if (sdf.HasElement("spherical_coordinates"))
            {
                var scElem = sdf.FindElement("spherical_coordinates")!;
                SphericalCoordinatesInfo = new SphericalCoordinates();
                var surfModel = scElem.FindElement("surface_model");
                if (surfModel?.Value != null)
                {
                    SphericalCoordinatesInfo.Surface = surfModel.Value.GetAsString().ToUpperInvariant() switch
                    {
                        "EARTH_WGS84" => SphericalCoordinates.SurfaceType.EarthWgs84,
                        _ => SphericalCoordinates.SurfaceType.EarthWgs84,
                    };
                }
                var worldFrame = scElem.FindElement("world_frame_orientation");
                if (worldFrame?.Value != null) SphericalCoordinatesInfo.WorldFrameOrientation = worldFrame.Value.GetAsString();
                var lat = scElem.FindElement("latitude_deg");
                if (lat?.Value != null) SphericalCoordinatesInfo.LatitudeDeg = lat.Value.DoubleValue;
                var lon = scElem.FindElement("longitude_deg");
                if (lon?.Value != null) SphericalCoordinatesInfo.LongitudeDeg = lon.Value.DoubleValue;
                var elev = scElem.FindElement("elevation");
                if (elev?.Value != null) SphericalCoordinatesInfo.ElevationM = elev.Value.DoubleValue;
                var heading = scElem.FindElement("heading_deg");
                if (heading?.Value != null) SphericalCoordinatesInfo.HeadingDeg = heading.Value.DoubleValue;
            }

            // Physics profiles
            var physicsElem = sdf.FindElement("physics");
            while (physicsElem != null)
            {
                var physics = new Physics();
                errors.AddRange(physics.Load(physicsElem));
                PhysicsProfiles.Add(physics);
                physicsElem = physicsElem.GetNextElement("physics");
            }

            // Models
            var modelElem = sdf.FindElement("model");
            while (modelElem != null)
            {
                var model = new Model();
                errors.AddRange(model.Load(modelElem, config));
                Models.Add(model);
                modelElem = modelElem.GetNextElement("model");
            }

            // Actors
            var actorElem = sdf.FindElement("actor");
            while (actorElem != null)
            {
                var actor = new Actor();
                errors.AddRange(actor.Load(actorElem));
                Actors.Add(actor);
                actorElem = actorElem.GetNextElement("actor");
            }

            // Lights
            var lightElem = sdf.FindElement("light");
            while (lightElem != null)
            {
                var light = new Light();
                errors.AddRange(light.Load(lightElem));
                Lights.Add(light);
                lightElem = lightElem.GetNextElement("light");
            }

            // Frames
            var frameElem = sdf.FindElement("frame");
            while (frameElem != null)
            {
                var frame = new Frame();
                errors.AddRange(frame.Load(frameElem));
                Frames.Add(frame);
                frameElem = frameElem.GetNextElement("frame");
            }

            // Joints
            var jointElem = sdf.FindElement("joint");
            while (jointElem != null)
            {
                var joint = new Joint();
                errors.AddRange(joint.Load(jointElem));
                Joints.Add(joint);
                jointElem = jointElem.GetNextElement("joint");
            }

            // Plugins
            var pluginElem = sdf.FindElement("plugin");
            while (pluginElem != null)
            {
                var plugin = new Plugin();
                errors.AddRange(plugin.Load(pluginElem));
                Plugins.Add(plugin);
                pluginElem = pluginElem.GetNextElement("plugin");
            }

            // Roads
            var roadElem = sdf.FindElement("road");
            while (roadElem != null)
            {
                var road = new Road();
                errors.AddRange(road.Load(roadElem));
                Roads.Add(road);
                roadElem = roadElem.GetNextElement("road");
            }

            // Populations
            var popElem = sdf.FindElement("population");
            while (popElem != null)
            {
                var pop = new Population();
                errors.AddRange(pop.Load(popElem));
                Populations.Add(pop);
                popElem = popElem.GetNextElement("population");
            }

            // States
            var stateElem = sdf.FindElement("state");
            while (stateElem != null)
            {
                var state = new State();
                errors.AddRange(state.Load(stateElem));
                States.Add(state);
                stateElem = stateElem.GetNextElement("state");
            }

            // Includes
            var includeElem = sdf.FindElement("include");
            while (includeElem != null)
            {
                var (inc, incErrors) = Include.Load(includeElem);
                errors.AddRange(incErrors);
                Includes.Add(inc);

                if (config != null)
                    errors.AddRange(inc.ResolveAndApply(this, config));

                includeElem = includeElem.GetNextElement("include");
            }

            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "world" };
            elem.SetAttributeValue("name", Name);

            elem.AddValueElement("gravity", Gravity.ToString());
            elem.AddValueElement("magnetic_field", MagneticField.ToString());
            elem.AddElement("wind").AddValueElement("linear_velocity", WindLinearVelocity.ToString());

            if (AudioDevice != "default")
                elem.AddElement("audio").AddValueElement("device", AudioDevice);

            if (SphericalCoordinatesInfo != null)
                elem.InsertElement(SphericalCoordinatesToElement(SphericalCoordinatesInfo));

            if (AtmosphereInfo != null)
                elem.InsertElement(AtmosphereInfo.ToElement());
            if (SceneInfo != null)
                elem.InsertElement(SceneInfo.ToElement());
            if (GuiInfo != null)
                elem.InsertElement(GuiInfo.ToElement());

            foreach (var physics in PhysicsProfiles)
                elem.InsertElement(physics.ToElement());
            foreach (var model in Models)
                elem.InsertElement(model.ToElement());
            foreach (var actor in Actors)
                elem.InsertElement(actor.ToElement());
            foreach (var light in Lights)
                elem.InsertElement(light.ToElement());
            foreach (var frame in Frames)
                elem.InsertElement(frame.ToElement());
            foreach (var joint in Joints)
                elem.InsertElement(joint.ToElement());
            foreach (var plugin in Plugins)
                elem.InsertElement(plugin.ToElement());
            foreach (var road in Roads)
                elem.InsertElement(road.ToElement());
            foreach (var population in Populations)
                elem.InsertElement(population.ToElement());
            foreach (var state in States)
                elem.InsertElement(state.ToElement());
            foreach (var include in Includes)
                if (!include.IsResolved)
                    elem.InsertElement(include.ToElement());

            return elem;
        }

        // SphericalCoordinates (Math/MathTypes.cs) has no ToElement of its own.
        private static Element SphericalCoordinatesToElement(SphericalCoordinates coordinates)
        {
            var elem = new Element { Name = "spherical_coordinates" };
            elem.AddValueElement("surface_model", "EARTH_WGS84");
            elem.AddValueElement("world_frame_orientation", coordinates.WorldFrameOrientation);
            elem.AddValueElement("latitude_deg", coordinates.LatitudeDeg);
            elem.AddValueElement("longitude_deg", coordinates.LongitudeDeg);
            elem.AddValueElement("elevation", coordinates.ElevationM);
            elem.AddValueElement("heading_deg", coordinates.HeadingDeg);
            return elem;
        }
    }
}
