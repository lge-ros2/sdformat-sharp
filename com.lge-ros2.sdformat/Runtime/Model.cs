// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Model.hh

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// A model describes a complete robot or object, consisting of links
    /// connected by joints, with optional nested models.
    /// </summary>
    public class Model : SdfNamedPosedElement
    {
        /// <summary>Whether the model is static (does not move).</summary>
        public bool Static { get; set; }

        /// <summary>Whether self-collision is enabled.</summary>
        public bool SelfCollide { get; set; }

        /// <summary>Whether auto-disable is allowed.</summary>
        public bool AllowAutoDisable { get; set; } = true;

        /// <summary>Whether wind is enabled for this model.</summary>
        public bool EnableWind { get; set; }

        /// <summary>Name of the canonical link.</summary>
        public string CanonicalLinkName { get; set; } = string.Empty;

        /// <summary>Placement frame name.</summary>
        public string PlacementFrameName { get; set; } = string.Empty;

        /// <summary>URI of the included model.</summary>
        public string Uri { get; set; } = string.Empty;

        /// <summary>Links in this model.</summary>
        public List<Link> Links { get; } = new();

        /// <summary>Joints in this model.</summary>
        public List<Joint> Joints { get; } = new();

        /// <summary>Explicit frames in this model.</summary>
        public List<Frame> Frames { get; } = new();

        /// <summary>Nested models.</summary>
        public List<Model> Models { get; } = new();

        /// <summary>Plugins.</summary>
        public List<Plugin> Plugins { get; } = new();

        /// <summary>Include elements (before resolution).</summary>
        public List<Include> Includes { get; } = new();

        /// <summary>Grippers.</summary>
        public List<Gripper> Grippers { get; } = new();

        // ---- Link accessors ----
        // Like libsdformat, LinkByName / JointByName / FrameByName / ModelByName understand "::"-scoped names that
        // address entities of nested models ("nested::link"); names that do not resolve that way are looked up
        // verbatim among this model's own entities.

        /// <summary>Number of links.</summary>
        public int LinkCount => Links.Count;

        /// <summary>The link at <paramref name="index"/>, or null when out of range.</summary>
        public Link? LinkByIndex(int index) =>
            index >= 0 && index < Links.Count ? Links[index] : null;

        /// <summary>The link named <paramref name="name"/> (<c>"nested::link"</c> for nested models), or null.</summary>
        public Link? LinkByName(string name)
        {
            var sep = name.LastIndexOf("::", StringComparison.Ordinal);
            if (sep >= 0)
            {
                var nested = ModelByName(name.Substring(0, sep));
                if (nested != null)
                    return nested.LinkByName(name.Substring(sep + 2));
            }
            return Links.FirstOrDefault(l => l.Name == name);
        }

        /// <summary>Whether <see cref="LinkByName"/> finds a link.</summary>
        public bool LinkNameExists(string name) => LinkByName(name) != null;

        /// <summary>Add a link; false (and nothing added) when the name is already in use.</summary>
        public bool AddLink(Link link)
        {
            if (LinkNameExists(link.Name)) return false;
            Links.Add(link);
            return true;
        }

        /// <summary>Remove all links.</summary>
        public void ClearLinks() => Links.Clear();

        // ---- Joint accessors ----

        /// <summary>Number of joints.</summary>
        public int JointCount => Joints.Count;

        /// <summary>The joint at <paramref name="index"/>, or null when out of range.</summary>
        public Joint? JointByIndex(int index) =>
            index >= 0 && index < Joints.Count ? Joints[index] : null;

        /// <summary>The joint named <paramref name="name"/> (<c>"nested::joint"</c> for nested models), or null.</summary>
        public Joint? JointByName(string name)
        {
            var sep = name.LastIndexOf("::", StringComparison.Ordinal);
            if (sep >= 0)
            {
                var nested = ModelByName(name.Substring(0, sep));
                if (nested != null)
                    return nested.JointByName(name.Substring(sep + 2));
            }
            return Joints.FirstOrDefault(j => j.Name == name);
        }

        /// <summary>Whether <see cref="JointByName"/> finds a joint.</summary>
        public bool JointNameExists(string name) => JointByName(name) != null;

        /// <summary>Add a joint; false (and nothing added) when the name is already in use.</summary>
        public bool AddJoint(Joint joint)
        {
            if (JointNameExists(joint.Name)) return false;
            Joints.Add(joint);
            return true;
        }

        /// <summary>Remove all joints.</summary>
        public void ClearJoints() => Joints.Clear();

        // ---- Frame accessors ----

        /// <summary>Number of explicit frames.</summary>
        public int FrameCount => Frames.Count;

        /// <summary>The frame at <paramref name="index"/>, or null when out of range.</summary>
        public Frame? FrameByIndex(int index) =>
            index >= 0 && index < Frames.Count ? Frames[index] : null;

        /// <summary>The frame named <paramref name="name"/> (<c>"nested::frame"</c> for nested models), or null.</summary>
        public Frame? FrameByName(string name)
        {
            var sep = name.LastIndexOf("::", StringComparison.Ordinal);
            if (sep >= 0)
            {
                var nested = ModelByName(name.Substring(0, sep));
                if (nested != null)
                    return nested.FrameByName(name.Substring(sep + 2));
            }
            return Frames.FirstOrDefault(f => f.Name == name);
        }

        /// <summary>Whether <see cref="FrameByName"/> finds a frame.</summary>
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

        // ---- Model accessors (nested) ----

        /// <summary>Number of directly nested models.</summary>
        public int ModelCount => Models.Count;

        /// <summary>The nested model at <paramref name="index"/>, or null when out of range.</summary>
        public Model? ModelByIndex(int index) =>
            index >= 0 && index < Models.Count ? Models[index] : null;

        /// <summary>The nested model named <paramref name="name"/> (<c>"a::b"</c> for deeper levels), or null.</summary>
        public Model? ModelByName(string name) => FindModel(Models, name);

        /// <summary>Whether <see cref="ModelByName"/> finds a model.</summary>
        public bool ModelNameExists(string name) => ModelByName(name) != null;

        /// <summary>Add a nested model; false (and nothing added) when the name is already in use.</summary>
        public bool AddModel(Model model)
        {
            if (ModelNameExists(model.Name)) return false;
            Models.Add(model);
            return true;
        }

        /// <summary>Remove all nested models.</summary>
        public void ClearModels() => Models.Clear();

        /// <summary>Find a model in <paramref name="models"/> by a "::"-scoped name (World and Model share this).</summary>
        internal static Model? FindModel(List<Model> models, string name)
        {
            var sep = name.IndexOf("::", StringComparison.Ordinal);
            var first = sep < 0 ? name : name.Substring(0, sep);
            var next = models.FirstOrDefault(m => m.Name == first);
            if (next != null && sep >= 0)
                return next.ModelByName(name.Substring(sep + 2));
            return next;
        }

        /// <summary>
        /// Build the pose-relative-to graph of this model's scope (rooted at <c>__model__</c>); the entry point of
        /// <see cref="SemanticPose"/> resolution. Problems found while building are returned in
        /// <paramref name="errors"/>.
        /// </summary>
        public PoseRelativeToGraph BuildPoseRelativeToGraph(out List<SdfError> errors) =>
            PoseRelativeToGraph.Build(this, out errors);

        /// <summary>
        /// Build errors and unresolvable frames of this model's pose-relative-to graph (the pose part of
        /// libsdformat's <c>Model::ValidateGraphs</c>).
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

        /// <summary>
        /// The canonical link: the one named by <see cref="CanonicalLinkName"/>, otherwise the first link, otherwise
        /// the canonical link of the first nested model (depth first). Null when there is none.
        /// </summary>
        public Link? CanonicalLink => CanonicalLinkAndRelativeName().Link;

        /// <summary>
        /// Model::CanonicalLinkAndRelativeName: the canonical link (see <see cref="CanonicalLink"/>) and its name
        /// relative to this model, e.g. <c>"nested::link"</c> when it lives in a nested model. The name is empty
        /// when the model has no link at all.
        /// </summary>
        public (Link? Link, string Name) CanonicalLinkAndRelativeName()
        {
            if (!string.IsNullOrEmpty(CanonicalLinkName))
                return (LinkByName(CanonicalLinkName), CanonicalLinkName);

            if (Links.Count > 0)
                return (Links[0], Links[0].Name);

            if (Models.Count > 0)
            {
                var (link, name) = Models[0].CanonicalLinkAndRelativeName();
                if (name.Length > 0)
                    name = Models[0].Name + "::" + name;
                return (link, name);
            }

            return (null, string.Empty);
        }

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf) => Load(sdf, null);

        /// <summary>Load from an SDF element with parser configuration for include resolution.</summary>
        public List<SdfError> Load(Element sdf, ParserConfig? config)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var nameAttr = sdf.GetAttribute("name");
            if (nameAttr != null) Name = nameAttr.GetAsString();

            var canonicalLink = sdf.GetAttribute("canonical_link");
            if (canonicalLink != null) CanonicalLinkName = canonicalLink.GetAsString();

            var placementFrame = sdf.GetAttribute("placement_frame");
            if (placementFrame != null) PlacementFrameName = placementFrame.GetAsString();

            var poseElem = sdf.FindElement("pose");
            // A <pose relative_to='frame'/> without text is a zero pose in that frame.
            if (poseElem != null)
            {
                if (poseElem.Value != null)
                    RawPose = poseElem.Value.Pose3dValue;
                var relTo = poseElem.GetAttribute("relative_to");
                if (relTo != null) PoseRelativeTo = relTo.GetAsString();
            }

            var staticElem = sdf.FindElement("static");
            if (staticElem?.Value != null) Static = staticElem.Value.BoolValue;

            var selfCollide = sdf.FindElement("self_collide");
            if (selfCollide?.Value != null) SelfCollide = selfCollide.Value.BoolValue;

            var allowAutoDisable = sdf.FindElement("allow_auto_disable");
            if (allowAutoDisable?.Value != null) AllowAutoDisable = allowAutoDisable.Value.BoolValue;

            var enableWind = sdf.FindElement("enable_wind");
            if (enableWind?.Value != null) EnableWind = enableWind.Value.BoolValue;

            // Load links
            var linkElem = sdf.FindElement("link");
            while (linkElem != null)
            {
                var link = new Link();
                errors.AddRange(link.Load(linkElem));
                Links.Add(link);
                linkElem = linkElem.GetNextElement("link");
            }

            // Load joints
            var jointElem = sdf.FindElement("joint");
            while (jointElem != null)
            {
                var joint = new Joint();
                errors.AddRange(joint.Load(jointElem));
                Joints.Add(joint);
                jointElem = jointElem.GetNextElement("joint");
            }

            // Load frames
            var frameElem = sdf.FindElement("frame");
            while (frameElem != null)
            {
                var frame = new Frame();
                errors.AddRange(frame.Load(frameElem));
                Frames.Add(frame);
                frameElem = frameElem.GetNextElement("frame");
            }

            // Load nested models
            var modelElem = sdf.FindElement("model");
            while (modelElem != null)
            {
                var model = new Model();
                errors.AddRange(model.Load(modelElem, config));
                Models.Add(model);
                modelElem = modelElem.GetNextElement("model");
            }

            // Load plugins
            var pluginElem = sdf.FindElement("plugin");
            while (pluginElem != null)
            {
                var plugin = new Plugin();
                errors.AddRange(plugin.Load(pluginElem));
                Plugins.Add(plugin);
                pluginElem = pluginElem.GetNextElement("plugin");
            }

            // Load grippers
            var gripperElem = sdf.FindElement("gripper");
            while (gripperElem != null)
            {
                var gripper = new Gripper();
                errors.AddRange(gripper.Load(gripperElem));
                Grippers.Add(gripper);
                gripperElem = gripperElem.GetNextElement("gripper");
            }

            // Load includes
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
            var elem = new Element { Name = "model" };
            elem.AddAttribute("name", "string", "", true);
            elem.GetAttribute("name")!.SetFromString(Name);

            if (!string.IsNullOrEmpty(CanonicalLinkName))
                elem.SetAttributeValue("canonical_link", CanonicalLinkName);
            if (!string.IsNullOrEmpty(PlacementFrameName))
                elem.SetAttributeValue("placement_frame", PlacementFrameName);

            // Like libsdformat, the flags are always written.
            elem.AddValueElement("static", Static);
            elem.AddValueElement("self_collide", SelfCollide);
            elem.AddValueElement("allow_auto_disable", AllowAutoDisable);
            elem.AddValueElement("enable_wind", EnableWind);

            InsertPoseElement(elem);

            foreach (var link in Links)
                elem.InsertElement(link.ToElement());
            foreach (var joint in Joints)
                elem.InsertElement(joint.ToElement());
            foreach (var frame in Frames)
                elem.InsertElement(frame.ToElement());
            foreach (var model in Models)
                elem.InsertElement(model.ToElement());
            foreach (var gripper in Grippers)
                elem.InsertElement(gripper.ToElement());
            foreach (var plugin in Plugins)
                elem.InsertElement(plugin.ToElement());
            foreach (var include in Includes)
                if (!include.IsResolved)
                    elem.InsertElement(include.ToElement());

            return elem;
        }
    }
}
