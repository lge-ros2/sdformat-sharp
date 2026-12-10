// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - SemanticPose.hh, and the PoseRelativeTo part of FrameSemantics.cc

#nullable enable

using System.Collections.Generic;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// A pose together with the frame it is expressed in, which can be resolved against a
    /// <see cref="PoseRelativeToGraph"/> to the pose in any other frame of that graph (libsdformat's
    /// sdf::SemanticPose).
    /// <para>
    /// What differs from libsdformat: DOM objects do not hold on to a graph, so there is no
    /// <c>Link.SemanticPose()</c>. Build the graph of a <see cref="Model"/> or <see cref="World"/> with
    /// <c>BuildPoseRelativeToGraph</c> and ask it for <see cref="PoseRelativeToGraph.SemanticPoseOf(string)"/>
    /// (links, joints, frames, models) or <see cref="PoseRelativeToGraph.SemanticPoseOf(Pose3d, string, string)"/>
    /// (visuals, collisions, sensors, lights). A SemanticPose built without a graph can only resolve to the
    /// frame it is relative to.
    /// </para>
    /// </summary>
    public class SemanticPose
    {
        /// <summary>
        /// Name of the entity in the graph. When set, resolving ignores <see cref="RelativeTo"/> and
        /// <see cref="RawPose"/> and reads the pose from the graph; empty for entities without a graph vertex
        /// (visual, collision, sensor, light).
        /// </summary>
        public string Name { get; } = string.Empty;

        /// <summary>The raw pose value.</summary>
        public Pose3d RawPose { get; set; } = Pose3d.Zero;

        /// <summary>The frame the raw pose is relative to (empty = <see cref="DefaultResolveTo"/>).</summary>
        public string RelativeTo { get; set; } = string.Empty;

        /// <summary>Frame that an empty <c>relative_to</c> / an empty resolve target stands for.</summary>
        public string DefaultResolveTo { get; set; } = string.Empty;

        /// <summary>The graph used to resolve; null when constructed without one.</summary>
        public PoseRelativeToGraph? Graph { get; }

        /// <summary>
        /// Construct a semantic pose without a graph: it resolves only to its own <paramref name="relativeTo"/>
        /// frame (and to the default, an empty target), giving the raw pose.
        /// </summary>
        public SemanticPose(Pose3d rawPose, string relativeTo)
        {
            RawPose = rawPose;
            RelativeTo = relativeTo;
        }

        /// <summary>Construct a semantic pose of an entity that has no vertex in the graph (e.g. a visual).</summary>
        public SemanticPose(Pose3d rawPose, string relativeTo, string defaultResolveTo, PoseRelativeToGraph? graph)
        {
            RawPose = rawPose;
            RelativeTo = relativeTo;
            DefaultResolveTo = defaultResolveTo;
            Graph = graph;
        }

        /// <summary>Construct a semantic pose of the entity <paramref name="name"/>, a vertex of the graph.</summary>
        public SemanticPose(string name, Pose3d rawPose, string relativeTo, string defaultResolveTo,
            PoseRelativeToGraph? graph)
            : this(rawPose, relativeTo, defaultResolveTo, graph)
        {
            Name = name;
        }

        /// <summary>
        /// Resolve the pose of the entity in the frame <paramref name="resolveTo"/>.
        /// </summary>
        /// <param name="pose">Output: the resolved pose; zero when errors are returned.</param>
        /// <param name="resolveTo">
        /// Frame to express the pose in; empty means <see cref="DefaultResolveTo"/> (for links the model frame,
        /// for joints the child link, for visuals the parent link, ...).
        /// </param>
        /// <returns>List of errors (empty if successful).</returns>
        public List<SdfError> Resolve(out Pose3d pose, string resolveTo = "")
        {
            pose = Pose3d.Zero;
            var errors = new List<SdfError>();

            if (Graph == null)
            {
                // Without a graph only the raw pose is known, which is the pose in the frame it is relative to.
                var relativeToFrame = RelativeTo.Length > 0 ? RelativeTo : DefaultResolveTo;
                if (resolveTo.Length == 0 || resolveTo == relativeToFrame)
                {
                    pose = RawPose;
                    return errors;
                }
                errors.Add(new SdfError(ErrorCode.PoseRelativeToGraphError,
                    "SemanticPose has invalid pointer to PoseRelativeToGraph."));
                return errors;
            }

            var relative = RelativeTo.Length > 0 ? RelativeTo : DefaultResolveTo;
            var target = resolveTo.Length > 0 ? resolveTo : DefaultResolveTo;

            Pose3d resolved;
            if (Name.Length == 0)
            {
                errors = Graph.ResolvePose(relative, target, out resolved);
                resolved = resolved * RawPose;
            }
            else
            {
                errors = Graph.ResolvePose(Name, target, out resolved);
            }

            if (errors.Count == 0)
                pose = resolved;
            return errors;
        }
    }

    /// <summary>
    /// The pose-relative-to graph of a model or world scope (libsdformat's PoseRelativeToGraph, built by
    /// buildPoseRelativeToGraph): one vertex per frame, each with a single edge to the frame it is placed in.
    /// <para>
    /// A model graph (<see cref="Model.BuildPoseRelativeToGraph"/>) is rooted at <c>__model__</c> and holds the
    /// links, joints, frames and nested models; a world graph (<see cref="World.BuildPoseRelativeToGraph"/>) is
    /// rooted at <c>world</c> and holds the models, joints and frames. A nested model <c>n</c> contributes the
    /// vertices <c>n</c>, <c>n::__model__</c> (the same frame as <c>n</c>) and <c>n::name</c> for everything it
    /// holds.
    /// </para>
    /// <para>
    /// Frame defaults follow libsdformat: an empty <c>relative_to</c> is the scope root for links and models, the
    /// child link for joints and <c>attached_to</c> for frames. A model with a <c>placement_frame</c> is placed
    /// so that the placement frame, not the model frame, sits at the model's raw pose.
    /// </para>
    /// <para>
    /// Not covered compared to libsdformat: the FrameAttachedTo graph (<c>ResolveAttachedToBody</c>,
    /// <c>Joint.ResolveChildLink</c>), interface models, the <c>__root__</c> vertex above the scope (so the pose of
    /// a standalone root model cannot be queried), and caching - the graph is a snapshot of the DOM at build
    /// time. An entity whose name is already taken in its scope is reported and left out, where libsdformat adds
    /// a second, conflicting edge.
    /// </para>
    /// </summary>
    public sealed class PoseRelativeToGraph
    {
        /// <summary>Name of the root vertex of a model scope.</summary>
        public const string ModelFrameName = "__model__";

        /// <summary>Name of the root vertex of a world scope.</summary>
        public const string WorldFrameName = "world";

        private sealed class Vertex
        {
            /// <summary>Frame this one is placed in; null for the scope root (and for unconnected vertices).</summary>
            public string? Parent;
            public Pose3d Pose = Pose3d.Zero;
            public string DefaultResolveTo = string.Empty;
        }

        private readonly struct Scope
        {
            public Scope(string prefix, string root, string parentType, string parentName, bool isWorld)
            {
                Prefix = prefix;
                Root = root;
                ParentType = parentType;
                ParentName = parentName;
                IsWorld = isWorld;
            }

            /// <summary>"" or "nested::": prepended to the names that the entities of the scope use.</summary>
            public string Prefix { get; }
            /// <summary>Full name of the scope's root frame.</summary>
            public string Root { get; }
            public string ParentType { get; }
            public string ParentName { get; }
            public bool IsWorld { get; }
        }

        private readonly Dictionary<string, Vertex> _vertices = new();
        private readonly List<string> _names = new();

        private PoseRelativeToGraph(string scopeContextName)
        {
            ScopeContextName = scopeContextName;
        }

        /// <summary><c>__model__</c> for a model graph, <c>world</c> for a world graph: the frame everything resolves to.</summary>
        public string ScopeContextName { get; }

        /// <summary>Names of all frames of the graph, in the order they were added, including the root.</summary>
        public IReadOnlyList<string> FrameNames => _names;

        /// <summary>Whether the graph has a frame with this name (scoped with <c>::</c> for nested models).</summary>
        public bool HasFrame(string name) => _vertices.ContainsKey(name);

        // ---- Building ----

        /// <summary>
        /// Build the graph of a model scope. Problems in the DOM (unknown or self-referencing relative_to,
        /// duplicate names, an unresolvable placement frame) are reported in <paramref name="errors"/>.
        /// </summary>
        public static PoseRelativeToGraph Build(Model model, out List<SdfError> errors)
        {
            errors = new List<SdfError>();
            var graph = new PoseRelativeToGraph(ModelFrameName);
            graph.AddVertex(ModelFrameName, null, Pose3d.Zero, string.Empty);
            graph.AddModelContents(model, string.Empty, errors);

            // Like libsdformat, the root model's placement frame has to resolve inside the model.
            if (model.PlacementFrameName.Length > 0)
                graph.ResolveModelPose(model.RawPose, model.PlacementFrameName, string.Empty, errors);
            return graph;
        }

        /// <summary>Build the graph of a world scope. Problems in the DOM are reported in <paramref name="errors"/>.</summary>
        public static PoseRelativeToGraph Build(World world, out List<SdfError> errors)
        {
            errors = new List<SdfError>();
            var graph = new PoseRelativeToGraph(WorldFrameName);
            graph.AddVertex(WorldFrameName, null, Pose3d.Zero, string.Empty);

            // Vertices first, so relative_to may refer to entities that come later.
            var models = new List<Model>();
            foreach (var model in world.Models)
            {
                if (graph.CheckDuplicate("Model", model.Name, string.Empty, "World", world.Name, errors))
                    continue;
                graph.AddModelVertices(model, string.Empty, WorldFrameName, errors);
                models.Add(model);
            }
            var joints = new List<Joint>();
            foreach (var joint in world.Joints)
            {
                if (graph.CheckDuplicate("Joint", joint.Name, string.Empty, "World", world.Name, errors))
                    continue;
                graph.AddVertex(joint.Name, null, Pose3d.Zero, joint.ChildName);
                joints.Add(joint);
            }
            var frames = new List<Frame>();
            foreach (var frame in world.Frames)
            {
                if (graph.CheckDuplicate("Frame", frame.Name, string.Empty, "World", world.Name, errors))
                    continue;
                graph.AddVertex(frame.Name, null, Pose3d.Zero, WorldFrameName);
                frames.Add(frame);
            }

            var scope = new Scope(string.Empty, WorldFrameName, "World", world.Name, true);
            foreach (var model in models)
                graph.AddModelEdge(model, scope, errors);
            foreach (var joint in joints)
                graph.AddEdge(joint.Name, "Joint", joint.RawPose, joint.PoseRelativeTo, joint.ChildName,
                    "relative_to", ErrorCode.PoseRelativeToInvalid, scope, errors);
            foreach (var frame in frames)
                graph.AddFrameEdge(frame, scope, errors);
            return graph;
        }

        private void AddVertex(string name, string? parent, Pose3d pose, string defaultResolveTo)
        {
            _vertices[name] = new Vertex { Parent = parent, Pose = pose, DefaultResolveTo = defaultResolveTo };
            _names.Add(name);
        }

        /// <summary>Report (and return true) when the name is already a vertex.</summary>
        private bool CheckDuplicate(string elementType, string name, string prefix, string parentType,
            string parentName, List<SdfError> errors)
        {
            if (!_vertices.ContainsKey(prefix + name))
                return false;
            errors.Add(new SdfError(ErrorCode.DuplicateName,
                elementType + " with non-unique name [" + name + "] detected in " + parentType.ToLowerInvariant() +
                " with name [" + parentName + "]."));
            return true;
        }

        /// <summary>Add the vertices of the contents of a model scope, then their edges.</summary>
        private void AddModelContents(Model model, string prefix, List<SdfError> errors)
        {
            var scopeRoot = prefix + ModelFrameName;
            var links = new List<Link>();
            var joints = new List<Joint>();
            var frames = new List<Frame>();
            var models = new List<Model>();

            foreach (var link in model.Links)
            {
                if (CheckDuplicate("Link", link.Name, prefix, "Model", model.Name, errors))
                    continue;
                AddVertex(prefix + link.Name, null, Pose3d.Zero, scopeRoot);
                links.Add(link);
            }
            foreach (var joint in model.Joints)
            {
                if (CheckDuplicate("Joint", joint.Name, prefix, "Model", model.Name, errors))
                    continue;
                AddVertex(prefix + joint.Name, null, Pose3d.Zero,
                    joint.ChildName.Length > 0 ? prefix + joint.ChildName : string.Empty);
                joints.Add(joint);
            }
            foreach (var frame in model.Frames)
            {
                if (CheckDuplicate("Frame", frame.Name, prefix, "Model", model.Name, errors))
                    continue;
                AddVertex(prefix + frame.Name, null, Pose3d.Zero, scopeRoot);
                frames.Add(frame);
            }
            foreach (var nested in model.Models)
            {
                if (CheckDuplicate("Model", nested.Name, prefix, "Model", model.Name, errors))
                    continue;
                AddModelVertices(nested, prefix, scopeRoot, errors);
                models.Add(nested);
            }

            var scope = new Scope(prefix, scopeRoot, "Model", model.Name, false);
            foreach (var link in links)
                AddEdge(link.Name, "Link", link.RawPose, link.PoseRelativeTo, string.Empty,
                    "relative_to", ErrorCode.PoseRelativeToInvalid, scope, errors);
            foreach (var joint in joints)
                AddEdge(joint.Name, "Joint", joint.RawPose, joint.PoseRelativeTo, joint.ChildName,
                    "relative_to", ErrorCode.PoseRelativeToInvalid, scope, errors);
            foreach (var frame in frames)
                AddFrameEdge(frame, scope, errors);
            foreach (var nested in models)
                AddModelEdge(nested, scope, errors);
        }

        /// <summary>Add <c>name</c>, <c>name::__model__</c> and everything inside the model (recursively).</summary>
        private void AddModelVertices(Model model, string prefix, string scopeRoot, List<SdfError> errors)
        {
            var nestedPrefix = prefix + model.Name + "::";
            AddVertex(prefix + model.Name, null, Pose3d.Zero, scopeRoot);
            // The alias edge of weight 0: the model frame is the same frame as the model itself.
            AddVertex(nestedPrefix + ModelFrameName, prefix + model.Name, Pose3d.Zero, string.Empty);
            AddModelContents(model, nestedPrefix, errors);
        }

        private void AddFrameEdge(Frame frame, Scope scope, List<SdfError> errors)
        {
            if (frame.PoseRelativeTo.Length > 0)
            {
                AddEdge(frame.Name, "Frame", frame.RawPose, frame.PoseRelativeTo, string.Empty,
                    "relative_to", ErrorCode.PoseRelativeToInvalid, scope, errors);
            }
            else
            {
                // Without relative_to the frame is placed in the frame it is attached to.
                AddEdge(frame.Name, "Frame", frame.RawPose, frame.AttachedTo, string.Empty,
                    "attached_to", ErrorCode.FrameAttachedToInvalid, scope, errors);
            }
        }

        private void AddModelEdge(Model nested, Scope scope, List<SdfError> errors)
        {
            var pose = nested.RawPose;
            if (nested.PlacementFrameName.Length > 0)
                pose = ResolveModelPose(nested.RawPose, nested.PlacementFrameName, scope.Prefix + nested.Name + "::", errors);
            AddEdge(nested.Name, "Model", pose, nested.PoseRelativeTo, string.Empty,
                "relative_to", ErrorCode.PoseRelativeToInvalid, scope, errors);
        }

        /// <summary>
        /// Raw pose X_RPf of a model with a placement frame Pf to the pose X_RM of the model frame:
        /// X_RM = X_RPf * X_MPf^-1. On errors they are reported and the raw pose is returned.
        /// </summary>
        private Pose3d ResolveModelPose(Pose3d rawPose, string placementFrame, string modelPrefix,
            List<SdfError> errors)
        {
            var found = new List<SdfError>();
            if (!TryResolveToRoot(modelPrefix + placementFrame, modelPrefix + ModelFrameName, out var xMPf, found))
            {
                errors.AddRange(found);
                return rawPose;
            }
            return rawPose * xMPf.Inverse();
        }

        /// <summary>Connect the vertex of an entity to the frame its relative_to (or the default) names.</summary>
        private void AddEdge(string name, string elementType, Pose3d rawPose, string relativeTo,
            string defaultRelativeTo, string attributeName, ErrorCode invalidCode, Scope scope, List<SdfError> errors)
        {
            var vertex = _vertices[scope.Prefix + name];
            vertex.Pose = rawPose;

            var parent = scope.Root;
            var relative = relativeTo.Length > 0 ? relativeTo : defaultRelativeTo;
            if (relative.Length > 0)
            {
                if (!_vertices.ContainsKey(scope.Prefix + relative))
                {
                    var kind = scope.IsWorld ? " model or frame name " : " nested model, link, joint, or frame name ";
                    errors.Add(new SdfError(invalidCode,
                        attributeName + " name[" + relative + "] specified by " + elementType.ToLowerInvariant() +
                        " with name[" + name + "] does not match a" + kind + "in " +
                        scope.ParentType.ToLowerInvariant() + " with name[" + scope.ParentName + "]."));
                    return;
                }

                parent = scope.Prefix + relative;
                if (relative == name)
                {
                    errors.Add(new SdfError(ErrorCode.PoseRelativeToCycle,
                        "relative_to name[" + relative + "] is identical to " + elementType.ToLowerInvariant() +
                        " name[" + name + "], causing a graph cycle in " + scope.ParentType.ToLowerInvariant() +
                        " with name[" + scope.ParentName + "]."));
                }
            }

            vertex.Parent = parent;
        }

        // ---- Resolving ----

        /// <summary>
        /// Walk from <paramref name="name"/> up to <paramref name="root"/> and multiply the edge poses on the
        /// way: the pose of <paramref name="name"/> in the root frame.
        /// </summary>
        private bool TryResolveToRoot(string name, string root, out Pose3d pose, List<SdfError> errors)
        {
            pose = Pose3d.Zero;
            if (!_vertices.ContainsKey(name))
            {
                errors.Add(new SdfError(ErrorCode.PoseRelativeToInvalid,
                    "PoseRelativeToGraph unable to find unique frame with name [" + name + "] in graph."));
                return false;
            }
            if (name == root)
                return true;

            var visited = new HashSet<string> { name };
            var current = name;
            var result = Pose3d.Zero;
            while (true)
            {
                var vertex = _vertices[current];
                if (vertex.Parent == null)
                    break;

                // The edge closest to the vertex is the innermost factor: root_T_name = e_top * ... * e_name.
                result = vertex.Pose * result;
                current = vertex.Parent;
                if (!visited.Add(current))
                {
                    errors.Add(new SdfError(ErrorCode.PoseRelativeToCycle,
                        "PoseRelativeToGraph cycle detected, already visited vertex [" + current + "]."));
                    return false;
                }
                if (current == root)
                    break;
            }

            if (current != root)
            {
                errors.Add(new SdfError(ErrorCode.PoseRelativeToGraphError,
                    "PoseRelativeToGraph unable to find path to source vertex when starting from vertex with name [" +
                    name + "]."));
                return false;
            }

            pose = result;
            return true;
        }

        /// <summary>The pose of a frame in the root frame of the scope (<c>__model__</c> or <c>world</c>).</summary>
        public List<SdfError> ResolvePoseRelativeToRoot(string frame, out Pose3d pose)
        {
            var errors = new List<SdfError>();
            TryResolveToRoot(frame, ScopeContextName, out pose, errors);
            return errors;
        }

        /// <summary>
        /// The pose of <paramref name="frame"/> expressed in <paramref name="resolveTo"/> (empty = the scope root).
        /// </summary>
        public List<SdfError> ResolvePose(string frame, string resolveTo, out Pose3d pose)
        {
            pose = Pose3d.Zero;
            var errors = new List<SdfError>();

            if (!_vertices.ContainsKey(frame))
            {
                errors.Add(new SdfError(ErrorCode.PoseRelativeToInvalid,
                    "PoseRelativeToGraph unable to find unique frame with name [" + frame + "] in graph."));
                return errors;
            }
            if (resolveTo.Length > 0 && !_vertices.ContainsKey(resolveTo))
            {
                errors.Add(new SdfError(ErrorCode.PoseRelativeToInvalid,
                    "PoseRelativeToGraph unable to find unique frame with name [" + resolveTo + "] in graph."));
                return errors;
            }

            TryResolveToRoot(frame, ScopeContextName, out var poseInRoot, errors);
            var poseOfTarget = Pose3d.Zero;
            if (resolveTo.Length > 0)
                TryResolveToRoot(resolveTo, ScopeContextName, out poseOfTarget, errors);

            if (errors.Count == 0)
                pose = poseOfTarget.Inverse() * poseInRoot;
            return errors;
        }

        /// <summary>
        /// Check that every frame can be resolved to the scope root, i.e. that none is unconnected or part of a
        /// cycle (validatePoseRelativeToGraph). One error per frame that fails.
        /// </summary>
        public List<SdfError> Validate()
        {
            var errors = new List<SdfError>();
            foreach (var name in _names)
                TryResolveToRoot(name, ScopeContextName, out _, errors);
            return errors;
        }

        // ---- Semantic poses ----

        /// <summary>
        /// The semantic pose of the link, joint, frame or model <paramref name="frameName"/> of the graph. Its
        /// default resolve-to frame is the model frame for links, the child link for joints and the scope root
        /// otherwise, as in libsdformat. Resolving a name that is not in the graph reports an error.
        /// </summary>
        public SemanticPose SemanticPoseOf(string frameName)
        {
            if (!_vertices.TryGetValue(frameName, out var vertex))
                return new SemanticPose(frameName, Pose3d.Zero, string.Empty, ScopeContextName, this);

            var defaultResolveTo = vertex.DefaultResolveTo.Length > 0 ? vertex.DefaultResolveTo : ScopeContextName;
            return new SemanticPose(frameName, vertex.Pose, vertex.Parent ?? string.Empty, defaultResolveTo, this);
        }

        /// <summary>
        /// The semantic pose of an entity without a vertex of its own (visual, collision, sensor, light) that is
        /// placed in <paramref name="relativeTo"/> (empty: its parent <paramref name="parentName"/>, the link or
        /// joint that holds it, which is also the default resolve-to frame).
        /// </summary>
        public SemanticPose SemanticPoseOf(Pose3d rawPose, string relativeTo, string parentName) =>
            new SemanticPose(rawPose, relativeTo, parentName, this);
    }
}
