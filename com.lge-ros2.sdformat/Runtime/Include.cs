// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Include support for SDF 1.12

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// Represents an &lt;include&gt; element in an SDF document.
    /// An include references an external model/light/actor by URI
    /// and optionally merges its contents into the parent scope.
    /// </summary>
    public class Include : SdfElement
    {
        // Name of the frame a merged model's children are re-parented to when the include has no
        // explicit frame reference (libsdformat: "__model__").
        private const string ModelFrameName = "__model__";

        // Includes nest as deep as the files do; a file that (indirectly) includes itself would never end.
        private const int MaxIncludeDepth = 64;

        // Files being loaded through an include on this thread, outermost first.
        [ThreadStatic]
        private static List<string>? _loadingFiles;

        /// <summary>URI to the resource (required).</summary>
        public string Uri { get; set; } = string.Empty;

        /// <summary>Optional name override for the included entity.</summary>
        public string? Name { get; set; }

        /// <summary>Whether to merge the included model into the parent scope.</summary>
        public bool Merge { get; set; }

        /// <summary>Override the static value of the included entity.</summary>
        public bool? Static { get; set; }

        /// <summary>Placement frame name.</summary>
        public string? PlacementFrame { get; set; }

        /// <summary>
        /// True when the include carries a &lt;pose&gt; element, even an identity one: the pose then replaces
        /// the pose of the included entity (as libsdformat does).
        /// </summary>
        public bool HasPose { get; set; }

        /// <summary>Pose of the included entity.</summary>
        public Pose3d RawPose { get; set; } = Pose3d.Zero;

        /// <summary>Frame this pose is relative to.</summary>
        public string PoseRelativeTo { get; set; } = string.Empty;

        /// <summary>Plugins attached to the include.</summary>
        public List<Plugin> Plugins { get; } = new();

        /// <summary>
        /// True once ResolveAndApply has loaded the URI and added its contents to the parent.
        /// A resolved include is serialized through those contents; an unresolved one as &lt;include&gt;.
        /// </summary>
        public bool IsResolved { get; private set; }

        // The include replaces the pose of the entity when it names one in any way.
        private bool PoseOverridden =>
            HasPose || RawPose != Pose3d.Zero || !string.IsNullOrEmpty(PoseRelativeTo);

        /// <summary>Parse an Include from an &lt;include&gt; Element.</summary>
        public static (Include include, List<SdfError> errors) Load(Element sdf)
        {
            var inc = new Include();
            var errors = new List<SdfError>();
            inc.Element = sdf;

            var uriElem = sdf.FindElement("uri");
            if (uriElem?.Value != null)
                inc.Uri = uriElem.Value.GetAsString().Trim();
            else
                errors.Add(new SdfError(ErrorCode.ElementMissing,
                    "<include> is missing required <uri> element."));

            var nameElem = sdf.FindElement("name");
            if (nameElem?.Value != null)
                inc.Name = nameElem.Value.GetAsString().Trim();

            var mergeAttr = sdf.GetAttribute("merge");
            if (mergeAttr != null)
                inc.Merge = mergeAttr.BoolValue;

            var staticElem = sdf.FindElement("static");
            if (staticElem?.Value != null)
                inc.Static = staticElem.Value.BoolValue;

            var placementElem = sdf.FindElement("placement_frame");
            if (placementElem?.Value != null)
                inc.PlacementFrame = placementElem.Value.GetAsString().Trim();

            var poseElem = sdf.FindElement("pose");
            // A <pose relative_to='frame'/> without text is a zero pose in that frame.
            if (poseElem != null)
            {
                inc.HasPose = true;
                if (poseElem.Value != null)
                    inc.RawPose = poseElem.Value.Pose3dValue;
                var relTo = poseElem.GetAttribute("relative_to");
                if (relTo != null) inc.PoseRelativeTo = relTo.GetAsString();
            }

            var pluginElem = sdf.FindElement("plugin");
            while (pluginElem != null)
            {
                var plugin = new Plugin();
                errors.AddRange(plugin.Load(pluginElem));
                inc.Plugins.Add(plugin);
                pluginElem = pluginElem.GetNextElement("plugin");
            }

            return (inc, errors);
        }

        /// <summary>Convert back to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "include" };

            var uriChild = new Element { Name = "uri" };
            uriChild.AddValue("string", "", true);
            uriChild.Set(Uri);
            elem.InsertElement(uriChild);

            if (!string.IsNullOrEmpty(Name))
            {
                var nameChild = new Element { Name = "name" };
                nameChild.AddValue("string", "", false);
                nameChild.Set(Name);
                elem.InsertElement(nameChild);
            }

            if (Merge)
            {
                elem.AddAttribute("merge", "bool", "false", false);
                elem.GetAttribute("merge")!.SetFromString("true");
            }

            if (Static.HasValue)
            {
                var staticChild = new Element { Name = "static" };
                staticChild.AddValue("bool", "false", false);
                staticChild.Set(Static.Value ? "true" : "false");
                elem.InsertElement(staticChild);
            }

            if (!string.IsNullOrEmpty(PlacementFrame))
            {
                var pfChild = new Element { Name = "placement_frame" };
                pfChild.AddValue("string", "", false);
                pfChild.Set(PlacementFrame);
                elem.InsertElement(pfChild);
            }

            if (PoseOverridden)
            {
                var poseChild = new Element { Name = "pose" };
                poseChild.AddValue("pose", "0 0 0 0 0 0", false);
                poseChild.Set(RawPose.ToString());
                if (!string.IsNullOrEmpty(PoseRelativeTo))
                {
                    poseChild.AddAttribute("relative_to", "string", "", false);
                    poseChild.GetAttribute("relative_to")!.SetFromString(PoseRelativeTo);
                }
                elem.InsertElement(poseChild);
            }

            foreach (var plugin in Plugins)
                elem.InsertElement(plugin.ToElement());

            return elem;
        }

        // ---- URI resolution ------------------------------------------------------------------------------

        /// <summary>
        /// Resolve a URI to the SDF file it names, the way libsdformat does (sdf::findFile followed by the
        /// model.config lookup of a model directory). Errors are dropped; use the overload that takes an
        /// error list to see why a URI did not resolve.
        /// </summary>
        /// <returns>The path of the SDF file, or null when the URI does not resolve to a readable file.</returns>
        public static string? ResolveUri(string uri, ParserConfig config) =>
            ResolveUri(uri, config, new List<SdfError>());

        /// <summary>
        /// Resolve a URI to the SDF file it names. The location is searched like libsdformat's
        /// <c>sdf::findFile</c>: the paths registered with <see cref="ParserConfig.AddUriPath"/> (the key is the
        /// URI prefix, e.g. <c>model://</c>), the current directory, the URI as a plain path, the paths of the
        /// <c>SDF_PATH</c> environment variable and finally <see cref="ParserConfig.FindFileCallback"/>.
        /// A directory is a model: its <c>model.config</c> (or the deprecated <c>manifest.xml</c>) names the
        /// SDF file, choosing the highest <c>&lt;sdf version&gt;</c> the parser supports. Anything else is
        /// taken as the SDF file itself.
        /// </summary>
        public static string? ResolveUri(string uri, ParserConfig config, List<SdfError> errors)
        {
            uri = (uri ?? string.Empty).Trim();

            var found = FindFile(uri, config);
            if (string.IsNullOrEmpty(found))
            {
                errors.Add(new SdfError(ErrorCode.UriLookup, $"Unable to find uri[{uri}] for <include>"));
                return null;
            }

            string file = found!;
            if (Directory.Exists(found))
            {
                file = GetModelFilePath(found!, errors);
                if (file.Length == 0)
                {
                    errors.Add(new SdfError(ErrorCode.UriLookup,
                        $"Unable to resolve uri[{uri}] to model path [{found}] since it does not " +
                        "contain a model.config file."));
                    return null;
                }
            }

            if (!File.Exists(file))
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Unable to read file: [{file}]"));
                return null;
            }

            return file;
        }

        // sdf::findFile: returns an existing file or directory, or null.
        private static string? FindFile(string uri, ParserConfig config)
        {
            // 1. The URI path map. A key is the prefix of the URIs it serves ("model://"); the bare scheme
            //    ("model") and the empty key (every scheme) are accepted as well. Keys are visited in order, like
            //    the std::map upstream, and a key's paths in the order they were added.
            foreach (var key in config.UriPathMap.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var suffixes = UriSuffixes(key, uri);
                if (suffixes.Count == 0)
                    continue;

                foreach (var basePath in config.UriPathMap[key])
                {
                    foreach (var suffix in suffixes)
                    {
                        var candidate = ExistingPath(basePath, suffix);
                        if (candidate != null)
                            return candidate;
                    }
                }
            }

            // 2. Without the scheme: relative to the current directory, then as it is.
            var filename = uri;
            int schemeEnd = uri.IndexOf("://", StringComparison.Ordinal);
            if (schemeEnd >= 0)
                filename = uri.Substring(schemeEnd + 3);

            if (filename.Length > 0)
            {
                var local = ExistingPath(Directory.GetCurrentDirectory(), filename);
                if (local != null)
                    return local;

                var direct = ExistingPath(string.Empty, filename);
                if (direct != null)
                    return direct;

                // 3. SDF_PATH.
                var sdfPath = Environment.GetEnvironmentVariable("SDF_PATH");
                if (!string.IsNullOrEmpty(sdfPath))
                {
                    foreach (var dir in sdfPath!.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var candidate = ExistingPath(dir, filename);
                        if (candidate != null)
                            return candidate;
                    }
                }
            }

            // 4. The user callback, given the URI as written.
            var callback = config.FindFileCallback;
            if (callback != null)
            {
                var result = callback(uri);
                if (!string.IsNullOrEmpty(result))
                    return result;
            }

            return null;
        }

        // The parts of a URI that follow a URI path map key.
        private static List<string> UriSuffixes(string key, string uri)
        {
            var suffixes = new List<string>(2);
            if (uri.StartsWith(key, StringComparison.Ordinal))
                suffixes.Add(uri.Substring(key.Length));

            int schemeEnd = uri.IndexOf("://", StringComparison.Ordinal);
            if (schemeEnd >= 0 && (key.Length == 0 || (key.Length == schemeEnd && uri.StartsWith(key, StringComparison.Ordinal))))
            {
                var stripped = uri.Substring(schemeEnd + 3);
                if (!suffixes.Contains(stripped))
                    suffixes.Add(stripped);
            }

            return suffixes;
        }

        // basePath + suffix when that names an existing file or directory. A suffix is appended, not
        // combined: a leading separator does not make it an absolute path ("file:///a" under /root is /root/a).
        private static string? ExistingPath(string basePath, string suffix)
        {
            try
            {
                string candidate = basePath.Length == 0
                    ? suffix
                    : Path.Combine(basePath, suffix.TrimStart('/', '\\'));
                return File.Exists(candidate) || Directory.Exists(candidate) ? candidate : null;
            }
            // Runtimes differ in what a path with invalid characters throws; it simply names nothing.
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException)
            {
                return null;
            }
        }

        // getModelFilePath: the SDF file a model directory names in its model.config. Empty on failure.
        private static string GetModelFilePath(string modelDir, List<SdfError> errors)
        {
            var configPath = Path.Combine(modelDir, "model.config");
            if (!File.Exists(configPath))
            {
                configPath = Path.Combine(modelDir, "manifest.xml");
                if (!File.Exists(configPath))
                {
                    errors.Add(new SdfError(ErrorCode.FileRead,
                        $"Could not find model.config or manifest.xml in [{modelDir}]"));
                    return string.Empty;
                }

                errors.Add(new SdfError(ErrorCode.Warning,
                    "The manifest.xml for a model is deprecated. Please rename manifest.xml to model.config."));
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse(File.ReadAllText(configPath));
            }
            catch (Exception ex) when (ex is XmlException || ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add(new SdfError(ErrorCode.ParsingError,
                    $"Error parsing XML in file [{configPath}]: {ex.Message}"));
                return string.Empty;
            }

            var modelXml = doc.Root;
            if (modelXml == null || modelXml.Name.LocalName != "model")
            {
                errors.Add(new SdfError(ErrorCode.ParsingError,
                    $"No <model> element in configFile[{configPath}]"));
                return string.Empty;
            }

            var fileName = GetBestSupportedModelFile(modelXml, errors);
            return fileName.Length == 0 ? string.Empty : Path.Combine(modelDir, fileName);
        }

        // getBestSupportedModelVersion: of the <sdf version="..."> entries of a model.config, the file of the
        // highest version this parser can read. When there is none, the first entry is used.
        private static string GetBestSupportedModelFile(XElement modelXml, List<SdfError> errors)
        {
            var modelName = modelXml.Elements().FirstOrDefault(e => e.Name.LocalName == "name")?.Value.Trim() ?? string.Empty;
            var parserVersion = ParseVersion(SdfDocument.DefaultVersion);
            var bestVersion = ParseVersion("0.0");

            XElement? chosen = null;
            foreach (var sdfXml in modelXml.Elements().Where(e => e.Name.LocalName == "sdf"))
            {
                chosen ??= sdfXml;

                var versionAttr = sdfXml.Attribute("version");
                if (versionAttr == null)
                    continue;

                var version = ParseVersion(versionAttr.Value);
                if (CompareVersions(version, bestVersion) <= 0)
                    continue;

                if (CompareVersions(version, parserVersion) <= 0)
                {
                    chosen = sdfXml;
                    bestVersion = version;
                }
                else
                {
                    errors.Add(new SdfError(ErrorCode.Warning,
                        $"Ignoring version {versionAttr.Value.Trim()} for model {modelName} because is newer " +
                        $"than this sdf parser (version {SdfDocument.DefaultVersion})"));
                }
            }

            var fileName = chosen?.Value.Trim() ?? string.Empty;
            if (fileName.Length == 0)
            {
                errors.Add(new SdfError(ErrorCode.ParsingError,
                    $"Failure to detect an sdf tag in the model config file for model: {modelName}"));
                return string.Empty;
            }

            if (chosen!.Attribute("version") == null)
            {
                errors.Add(new SdfError(ErrorCode.Warning,
                    "Can not find the XML attribute 'version' in sdf XML tag for model: " + modelName + ". " +
                    "Please specify the SDF protocol supported in the model configuration file. " +
                    "The first sdf tag in the config file will be used "));
            }

            return fileName;
        }

        private static int[] ParseVersion(string text)
        {
            var parts = text.Trim().Split('.');
            var version = new int[3];
            for (int i = 0; i < version.Length && i < parts.Length; i++)
            {
                // "1.6-pre1" and the like: only the leading digits count.
                int digits = 0;
                while (digits < parts[i].Length && char.IsDigit(parts[i][digits]))
                    digits++;
                int.TryParse(parts[i].Substring(0, digits), NumberStyles.None, CultureInfo.InvariantCulture, out version[i]);
            }
            return version;
        }

        private static int CompareVersions(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return a[i] < b[i] ? -1 : 1;
            }
            return 0;
        }

        // ---- Loading -------------------------------------------------------------------------------------

        /// <summary>
        /// Resolve this include's URI and load the file it names. Returns a null root when the URI cannot
        /// be resolved or the file cannot be read; the errors say why.
        /// </summary>
        public (Root? root, List<SdfError> errors) Resolve(ParserConfig config)
        {
            var errors = new List<SdfError>();
            var root = LoadRoot(config, errors, out _);
            return (root, errors);
        }

        private Root? LoadRoot(ParserConfig config, List<SdfError> errors, out string path)
        {
            path = string.Empty;

            var resolvedPath = ResolveUri(Uri, config, errors);
            if (resolvedPath == null)
                return null;
            path = resolvedPath;

            // A file that includes itself, directly or through other files, can never be finished.
            var fullPath = Path.GetFullPath(resolvedPath);
            var loading = _loadingFiles ??= new List<string>();
            if (loading.Contains(fullPath))
            {
                errors.Add(new SdfError(ErrorCode.ElementInvalid,
                    $"Include of '{Uri}' is recursive: '{fullPath}' is already being loaded (" +
                    string.Join(" -> ", loading.Concat(new[] { fullPath })) + ").", fullPath));
                return null;
            }
            if (loading.Count >= MaxIncludeDepth)
            {
                errors.Add(new SdfError(ErrorCode.ElementInvalid,
                    $"Include of '{Uri}' is nested more than {MaxIncludeDepth} levels deep.", fullPath));
                return null;
            }

            var root = new Root();
            loading.Add(fullPath);
            try
            {
                errors.AddRange(root.Load(resolvedPath, config));
            }
            finally
            {
                loading.RemoveAt(loading.Count - 1);
            }

            if (root.Element == null)
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Unable to read file: [{resolvedPath}]"));
                return null;
            }

            return root;
        }

        private enum TopLevel
        {
            None,
            Model,
            Actor,
            Light,
        }

        // The entity an include stands for: the first of model, actor, light that the file has. Further
        // top level elements, of that type or another, are errors.
        private static TopLevel SelectTopLevel(Root root, string path, List<SdfError> errors)
        {
            var kind = TopLevel.None;
            string firstName = string.Empty;

            foreach (var (type, name) in new[]
            {
                (TopLevel.Model, "model"), (TopLevel.Actor, "actor"), (TopLevel.Light, "light"),
            })
            {
                if (root.Element == null || !root.Element.HasElement(name))
                    continue;

                if (kind == TopLevel.None)
                {
                    kind = type;
                    firstName = name;
                }
                else
                {
                    errors.Add(new SdfError(ErrorCode.ElementIncorrectType,
                        $"Found other top level element <{name}> in addition to <{firstName}> in include file.",
                        path)
                    { XmlPath = "/sdf/" + name });
                }
            }

            if (kind != TopLevel.None && root.Element!.FindElement(firstName)!.GetNextElement(firstName) != null)
            {
                errors.Add(new SdfError(ErrorCode.ElementIncorrectType,
                    $"Found more than one {firstName} for <include>.", path)
                { XmlPath = "/sdf/" + firstName });
            }

            return kind;
        }

        // Load the include's file and pick its entity. False (with errors) when there is none.
        private bool TryLoad(ParserConfig config, List<SdfError> errors, out Root root, out TopLevel kind)
        {
            root = null!;
            kind = TopLevel.None;

            // A missing <uri> was reported by Load already.
            if (string.IsNullOrWhiteSpace(Uri) && Element != null)
                return false;

            var loaded = LoadRoot(config, errors, out var path);
            if (loaded == null)
                return false;

            kind = SelectTopLevel(loaded, path, errors);
            if (kind == TopLevel.None)
            {
                errors.Add(new SdfError(ErrorCode.ElementMissing,
                    "Failed to find top level <model> / <actor> / <light> for <include>", path)
                { XmlPath = Element?.XmlPath });
                return false;
            }

            root = loaded;
            return true;
        }

        // ---- Applying ------------------------------------------------------------------------------------

        /// <summary>
        /// Resolve this include and apply it to a World: either merge contents
        /// into the world or add as a nested model/light/actor.
        /// </summary>
        public List<SdfError> ResolveAndApply(World world, ParserConfig config)
        {
            var errors = new List<SdfError>();
            if (!TryLoad(config, errors, out var root, out var kind))
                return errors;

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in world.Models.Select(m => m.Name)
                .Concat(world.Actors.Select(a => a.Name))
                .Concat(world.Lights.Select(l => l.Name))
                .Concat(world.Frames.Select(f => f.Name))
                .Concat(world.Joints.Select(j => j.Name)))
                used.Add(n);

            if (Merge)
            {
                if (kind != TopLevel.Model)
                {
                    errors.Add(MergeUnsupported("Merge-include is only supported for included models"));
                    return errors;
                }

                var model = root.StandaloneModel!;
                if (!ApplyModelOverrides(model, errors))
                    return errors;

                MergeIntoWorld(model, world, used, errors);
                IsResolved = true;
                return errors;
            }

            switch (kind)
            {
                case TopLevel.Model:
                    var m = root.StandaloneModel!;
                    if (!ApplyModelOverrides(m, errors))
                        return errors;
                    CheckUnique(m.Name, used, "world", world.Name, errors);
                    world.Models.Add(m);
                    break;
                case TopLevel.Actor:
                    var a = root.StandaloneActor!;
                    if (!string.IsNullOrEmpty(Name)) a.Name = Name;
                    ApplyPose(a);
                    a.Plugins.AddRange(Plugins);
                    CheckUnique(a.Name, used, "world", world.Name, errors);
                    world.Actors.Add(a);
                    break;
                default:
                    var l = root.StandaloneLight!;
                    if (!string.IsNullOrEmpty(Name)) l.Name = Name;
                    ApplyPose(l);
                    CheckUnique(l.Name, used, "world", world.Name, errors);
                    world.Lights.Add(l);
                    break;
            }

            IsResolved = true;
            return errors;
        }

        /// <summary>
        /// Resolve this include and apply it to a Model: either merge contents
        /// into the model or add as a nested model.
        /// </summary>
        public List<SdfError> ResolveAndApply(Model model, ParserConfig config)
        {
            var errors = new List<SdfError>();
            if (!TryLoad(config, errors, out var root, out var kind))
                return errors;

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in model.Links.Select(l => l.Name)
                .Concat(model.Joints.Select(j => j.Name))
                .Concat(model.Frames.Select(f => f.Name))
                .Concat(model.Models.Select(m => m.Name)))
                used.Add(n);

            if (Merge)
            {
                if (kind != TopLevel.Model)
                {
                    errors.Add(MergeUnsupported("Merge-include is only supported for included models"));
                    return errors;
                }

                var src = root.StandaloneModel!;
                if (!ApplyModelOverrides(src, errors))
                    return errors;

                MergeIntoModel(src, model, used, errors);
                IsResolved = true;
                return errors;
            }

            if (kind != TopLevel.Model)
            {
                errors.Add(new SdfError(ErrorCode.ElementInvalid,
                    $"Include URI '{Uri}' did not resolve to a model for nesting."));
                return errors;
            }

            var nested = root.StandaloneModel!;
            if (!ApplyModelOverrides(nested, errors))
                return errors;

            CheckUnique(nested.Name, used, "model", model.Name, errors);
            model.Models.Add(nested);
            IsResolved = true;
            return errors;
        }

        private SdfError MergeUnsupported(string message) =>
            new SdfError(ErrorCode.MergeIncludeUnsupported, message) { XmlPath = Element?.XmlPath };

        private void ApplyPose(SdfNamedPosedElement entity)
        {
            if (!PoseOverridden)
                return;
            entity.RawPose = RawPose;
            entity.PoseRelativeTo = PoseRelativeTo;
        }

        // The overrides an include puts on the model it loaded: <name>, <pose>, <static>, <placement_frame>
        // and <plugin>. False when the include is invalid (the model must then not be used).
        private bool ApplyModelOverrides(Model m, List<SdfError> errors)
        {
            if (!string.IsNullOrEmpty(PlacementFrame))
            {
                if (!PoseOverridden)
                {
                    errors.Add(new SdfError(ErrorCode.ModelPlacementFrameInvalid,
                        "<pose> is required when specifying the placement_frame element"));
                    return false;
                }

                if (PlacementFrame == "__root__")
                {
                    errors.Add(new SdfError(ErrorCode.ReservedName,
                        $"'{PlacementFrame}' is reserved; it cannot be used as a value of element [placement_frame]"));
                }
                m.PlacementFrameName = PlacementFrame!;
            }

            if (!string.IsNullOrEmpty(Name))
                m.Name = Name!;
            ApplyPose(m);
            if (Static.HasValue)
                m.Static = Static.Value;
            m.Uri = Uri;
            m.Plugins.AddRange(Plugins);
            return true;
        }

        private void CheckUnique(string name, HashSet<string> used, string parentType, string parentName, List<SdfError> errors)
        {
            if (string.IsNullOrEmpty(name) || used.Add(name))
                return;

            errors.Add(new SdfError(ErrorCode.DuplicateName,
                $"Non-unique name '{name}' detected: the include of '{Uri}' collides with another element " +
                $"in {parentType} '{parentName}'.")
            { XmlPath = Element?.XmlPath });
        }

        // ---- Merge ---------------------------------------------------------------------------------------

        private void MergeIntoModel(Model src, Model parent, HashSet<string> used, List<SdfError> errors)
        {
            var proxy = AddProxyFrame(src, ModelFrameName, parent.Frames, used, parent.Name, "model", errors);
            RetargetToProxy(src, proxy);

            foreach (var link in src.Links)
            {
                CheckUnique(link.Name, used, "model", parent.Name, errors);
                parent.Links.Add(link);
            }
            foreach (var joint in src.Joints)
            {
                CheckUnique(joint.Name, used, "model", parent.Name, errors);
                parent.Joints.Add(joint);
            }
            foreach (var frame in src.Frames)
            {
                CheckUnique(frame.Name, used, "model", parent.Name, errors);
                parent.Frames.Add(frame);
            }
            foreach (var nested in src.Models)
            {
                CheckUnique(nested.Name, used, "model", parent.Name, errors);
                parent.Models.Add(nested);
            }
            parent.Grippers.AddRange(src.Grippers);
            parent.Plugins.AddRange(src.Plugins);
        }

        private void MergeIntoWorld(Model src, World parent, HashSet<string> used, List<SdfError> errors)
        {
            var proxy = AddProxyFrame(src, "world", parent.Frames, used, parent.Name, "world", errors);
            RetargetToProxy(src, proxy);

            // A world has no links or grippers to put them in.
            foreach (var link in src.Links)
                errors.Add(MergeUnsupported("Merge-include for <world> does not support element of type link in included model"));
            foreach (var gripper in src.Grippers)
                errors.Add(MergeUnsupported("Merge-include for <world> does not support element of type gripper in included model"));

            foreach (var joint in src.Joints)
            {
                CheckUnique(joint.Name, used, "world", parent.Name, errors);
                parent.Joints.Add(joint);
            }
            foreach (var frame in src.Frames)
            {
                CheckUnique(frame.Name, used, "world", parent.Name, errors);
                parent.Frames.Add(frame);
            }
            foreach (var nested in src.Models)
            {
                CheckUnique(nested.Name, used, "world", parent.Name, errors);
                parent.Models.Add(nested);
            }
            parent.Plugins.AddRange(src.Plugins);
        }

        // The frame that stands for the merged model in its new parent: attached to the model's canonical link,
        // at the (placement frame corrected) model pose, relative to the frame the include named, else the
        // parent's own frame. Everything the model attached to its own frame is attached to this one.
        private string AddProxyFrame(Model src, string defaultRelativeTo, List<Frame> frames,
            HashSet<string> used, string parentName, string parentType, List<SdfError> errors)
        {
            var name = ComputeMergedModelProxyFrameName(src.Name);

            var pose = src.RawPose;
            if (!string.IsNullOrEmpty(src.PlacementFrameName))
            {
                if (TryResolvePoseInModel(src, src.PlacementFrameName, 0, out var placementInModel))
                {
                    // The pose of the include places the placement frame, not the model frame.
                    pose = src.RawPose * placementInModel.Inverse();
                }
                else
                {
                    errors.Add(new SdfError(ErrorCode.ModelPlacementFrameInvalid,
                        $"placement_frame [{src.PlacementFrameName}] does not exist in model [{src.Name}]."));
                }
            }

            var frame = new Frame
            {
                Name = name,
                AttachedTo = CanonicalLinkRelativeName(src),
                RawPose = pose,
                PoseRelativeTo = string.IsNullOrEmpty(src.PoseRelativeTo) ? defaultRelativeTo : src.PoseRelativeTo,
            };

            CheckUnique(name, used, parentType, parentName, errors);
            frames.Add(frame);
            return name;
        }

        /// <summary>Name of the frame a merge-included model is represented by (libsdformat's computeMergedModelProxyFrameName).</summary>
        private static string ComputeMergedModelProxyFrameName(string modelName) =>
            "_merged__" + modelName + "__model__";

        // Whatever referred to the model frame of the merged model refers to its proxy frame now.
        private static void RetargetToProxy(Model src, string proxy)
        {
            static bool IsModelFrame(string name) => name == ModelFrameName;
            static bool IsEmptyOrModelFrame(string name) => name.Length == 0 || name == ModelFrameName;

            foreach (var link in src.Links)
            {
                if (IsEmptyOrModelFrame(link.PoseRelativeTo))
                    link.PoseRelativeTo = proxy;
            }
            foreach (var nested in src.Models)
            {
                if (IsEmptyOrModelFrame(nested.PoseRelativeTo))
                    nested.PoseRelativeTo = proxy;
            }
            foreach (var frame in src.Frames)
            {
                if (IsEmptyOrModelFrame(frame.AttachedTo))
                    frame.AttachedTo = proxy;
                if (IsModelFrame(frame.PoseRelativeTo))
                    frame.PoseRelativeTo = proxy;
            }
            foreach (var joint in src.Joints)
            {
                if (IsModelFrame(joint.PoseRelativeTo))
                    joint.PoseRelativeTo = proxy;
                if (IsModelFrame(joint.ParentName))
                    joint.ParentName = proxy;
                if (IsModelFrame(joint.ChildName))
                    joint.ChildName = proxy;
                if (joint.Axis != null && IsModelFrame(joint.Axis.XyzExpressedIn))
                    joint.Axis.XyzExpressedIn = proxy;
                if (joint.Axis2 != null && IsModelFrame(joint.Axis2.XyzExpressedIn))
                    joint.Axis2.XyzExpressedIn = proxy;
            }
        }

        // Model::CanonicalLinkAndRelativeName: the canonical link, named relative to the model.
        private static string CanonicalLinkRelativeName(Model m)
        {
            if (!string.IsNullOrEmpty(m.CanonicalLinkName))
                return m.CanonicalLinkName;
            if (m.Links.Count > 0)
                return m.Links[0].Name;
            foreach (var nested in m.Models)
            {
                var inner = CanonicalLinkRelativeName(nested);
                if (inner.Length > 0)
                    return nested.Name + "::" + inner;
            }
            return string.Empty;
        }

        // The pose of a frame of the model (link, joint, frame, nested model, or "nested::name") in the model
        // frame, following relative_to / attached_to like the pose graph does.
        private static bool TryResolvePoseInModel(Model m, string name, int depth, out Pose3d pose)
        {
            pose = Pose3d.Zero;
            if (depth > MaxIncludeDepth)
                return false;
            if (name.Length == 0 || name == ModelFrameName)
                return true;

            int sep = name.IndexOf("::", StringComparison.Ordinal);
            if (sep >= 0)
            {
                var nested = m.Models.FirstOrDefault(x => x.Name == name.Substring(0, sep));
                if (nested == null
                    || !TryResolvePoseInModel(m, nested.Name, depth + 1, out var nestedInModel)
                    || !TryResolvePoseInModel(nested, name.Substring(sep + 2), depth + 1, out var inNested))
                {
                    return false;
                }
                pose = nestedInModel * inNested;
                return true;
            }

            Pose3d raw;
            string relativeTo;
            var link = m.Links.FirstOrDefault(x => x.Name == name);
            var frame = m.Frames.FirstOrDefault(x => x.Name == name);
            var joint = m.Joints.FirstOrDefault(x => x.Name == name);
            var model = m.Models.FirstOrDefault(x => x.Name == name);
            if (link != null)
            {
                raw = link.RawPose;
                relativeTo = link.PoseRelativeTo.Length > 0 ? link.PoseRelativeTo : ModelFrameName;
            }
            else if (frame != null)
            {
                raw = frame.RawPose;
                relativeTo = frame.PoseRelativeTo.Length > 0 ? frame.PoseRelativeTo : frame.AttachedTo;
            }
            else if (joint != null)
            {
                raw = joint.RawPose;
                relativeTo = joint.PoseRelativeTo.Length > 0 ? joint.PoseRelativeTo : joint.ChildName;
            }
            else if (model != null)
            {
                raw = model.RawPose;
                relativeTo = model.PoseRelativeTo.Length > 0 ? model.PoseRelativeTo : ModelFrameName;
            }
            else
            {
                return false;
            }

            if (!TryResolvePoseInModel(m, relativeTo, depth + 1, out var baseInModel))
                return false;
            pose = baseInModel * raw;
            return true;
        }
    }
}
