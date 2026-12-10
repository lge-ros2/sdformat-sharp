// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Root.hh

#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace SDFormat
{
    /// <summary>
    /// Root of an SDF document. This is the top-level entry point that contains
    /// worlds and optionally a standalone model, light, or actor.
    /// </summary>
    public class Root : SdfElement
    {
        /// <summary>SDF version string (e.g. "1.12").</summary>
        public string Version { get; set; } = SdfDocument.DefaultVersion;

        /// <summary>Worlds contained in this SDF document.</summary>
        public List<World> Worlds { get; } = new();

        /// <summary>Standalone model (mutually exclusive with worlds).</summary>
        public Model? StandaloneModel { get; set; }

        /// <summary>Standalone light.</summary>
        public Light? StandaloneLight { get; set; }

        /// <summary>Standalone actor.</summary>
        public Actor? StandaloneActor { get; set; }

        // ---- World accessors ----

        public int WorldCount => Worlds.Count;

        public World? WorldByIndex(int index) =>
            index >= 0 && index < Worlds.Count ? Worlds[index] : null;

        public World? WorldByName(string name) =>
            Worlds.FirstOrDefault(w => w.Name == name);

        public bool WorldNameExists(string name) =>
            Worlds.Any(w => w.Name == name);

        public List<SdfError> AddWorld(World world)
        {
            var errors = new List<SdfError>();
            if (WorldNameExists(world.Name))
            {
                errors.Add(new SdfError(ErrorCode.DuplicateName,
                    $"World with name '{world.Name}' already exists."));
                return errors;
            }
            Worlds.Add(world);
            return errors;
        }

        public void ClearWorlds() => Worlds.Clear();

        /// <summary>
        /// Clear standalone model, light, and actor.
        /// </summary>
        public void ClearActorLightModel()
        {
            StandaloneModel = null;
            StandaloneLight = null;
            StandaloneActor = null;
        }

        /// <summary>
        /// Load an SDF file by path.
        /// </summary>
        public List<SdfError> Load(string filename)
        {
            return Load(filename, new ParserConfig());
        }

        /// <summary>
        /// Findings of the last <see cref="Load(string, ParserConfig)"/> / <see cref="LoadSdfString(string, ParserConfig)"/>
        /// that the config's policies set to <see cref="EnforcementPolicy.Warn"/> (e.g. elements or attributes the SDF
        /// spec does not define). libsdformat prints these; they are not errors. Files loaded through
        /// <c>&lt;include&gt;</c> are not included.
        /// </summary>
        public IReadOnlyList<SdfError> Warnings => _warnings;

        private List<SdfError> _warnings = new List<SdfError>();

        /// <summary>
        /// Load an SDF file by path with parser configuration. Every error carries the path of the file and a
        /// line number: the line of the offending XML where it is known, otherwise the line of the enclosing
        /// top-level element. A file that cannot be read, is not well-formed XML, has no &lt;sdf&gt; root or no
        /// (or an unconvertible) version is not loaded and ends with a <see cref="ErrorCode.FileRead"/> /
        /// <see cref="ErrorCode.AttributeInvalid"/> error (as upstream's <c>Root::Load</c>).
        /// Loading adds to what the root already holds: worlds are appended and a standalone model replaces
        /// the previous one.
        /// </summary>
        public List<SdfError> Load(string filename, ParserConfig config)
        {
            var errors = new List<SdfError>();

            var parser = new SdfParser(config);
            var (element, parseErrors) = parser.ParseFile(filename);
            errors.AddRange(parseErrors);
            _warnings = new List<SdfError>(parser.Warnings);

            if (element == null)
            {
                errors.Add(Failure(ErrorCode.FileRead, $"Unable to read file: [{filename}]", filename, errors));
                return errors;
            }

            string source = string.IsNullOrEmpty(element.FilePath) ? filename : element.FilePath;
            LoadParsed(element, source, config, errors, ErrorCode.FileRead, $"Unable to read file: [{filename}]");
            return errors;
        }

        /// <summary>
        /// Load from an SDF string.
        /// </summary>
        public List<SdfError> LoadSdfString(string sdfString)
        {
            return LoadSdfString(sdfString, new ParserConfig());
        }

        /// <summary>
        /// Load from an SDF string with parser configuration. Gives the same DOM and the same errors as
        /// <see cref="Load(string, ParserConfig)"/> of a file with that content, except that the errors name
        /// <see cref="SdfParser.StringSource"/> as their source and that unreadable XML is a
        /// <see cref="ErrorCode.StringRead"/> error.
        /// </summary>
        public List<SdfError> LoadSdfString(string sdfString, ParserConfig config)
        {
            var errors = new List<SdfError>();

            var parser = new SdfParser(config);
            var (element, parseErrors) = parser.Parse(sdfString);
            errors.AddRange(parseErrors);
            _warnings = new List<SdfError>(parser.Warnings);

            string failure = "Unable to read SDF string: " + sdfString;
            if (element == null)
            {
                errors.Add(Failure(ErrorCode.StringRead, failure, SdfParser.StringSource, errors));
                return errors;
            }

            LoadParsed(element, SdfParser.StringSource, config, errors, ErrorCode.StringRead, failure);
            return errors;
        }

        /// <summary>
        /// Load from a pre-parsed Element tree.
        /// </summary>
        public List<SdfError> LoadFromElement(Element sdf) => LoadFromElement(sdf, null);

        /// <summary>
        /// Load from a pre-parsed Element tree with parser configuration. The <c>degrees</c> and
        /// <c>rotation_format</c> attributes of the &lt;pose&gt; elements are applied here (as the parser does for
        /// text): those poses are rewritten in place to radians <c>x y z roll pitch yaw</c> without the two
        /// attributes, and invalid ones are reported as errors.
        /// </summary>
        public List<SdfError> LoadFromElement(Element sdf, ParserConfig? config)
        {
            var errors = new List<SdfError>();
            string? source = string.IsNullOrEmpty(sdf.FilePath) ? null : sdf.FilePath;
            SdfParser.NormalizePoseElements(sdf, errors, source);
            errors.AddRange(LoadNormalizedElement(sdf, config, source));
            return errors;
        }

        // Checks what the parser returned (an <sdf> root of the latest version) and loads the DOM from it.
        private void LoadParsed(Element element, string source, ParserConfig? config, List<SdfError> errors,
            ErrorCode failureCode, string failureMessage)
        {
            if (element.Name != "sdf")
            {
                string what = source == SdfParser.StringSource ? "string" : "file";
                string message = element.Name == "robot"
                    ? $"URDF is not supported, convert the {what} to SDFormat first."
                    : $"XML does not seem to be an SDFormat or an URDF {what}.";
                errors.Add(new SdfError(ErrorCode.ParsingError, message, source, element.LineNumber ?? 1)
                {
                    XmlPath = element.XmlPath,
                });
                errors.Add(Failure(failureCode, failureMessage, source, errors));
                return;
            }

            var versionAttr = element.GetAttribute("version");
            if (versionAttr == null)
            {
                // The parser has reported the missing attribute.
                errors.Add(Failure(failureCode, failureMessage, source, errors));
                return;
            }

            // The DOM represents the latest spec, so an <sdf> the parser could not convert is not loaded.
            string version = versionAttr.GetAsString();
            if (version != SdfDocument.DefaultVersion)
            {
                errors.Add(new SdfError(ErrorCode.AttributeInvalid,
                    $"SDF version attribute[{version}] should match the latest version[{SdfDocument.DefaultVersion}] " +
                    "when loading DOM objects.", source, element.LineNumber ?? 1)
                {
                    XmlPath = element.XmlPath,
                });
                return;
            }

            errors.AddRange(LoadNormalizedElement(element, config, source));
        }

        // The summary error that closes a failed read. It points at where the last error was found.
        private static SdfError Failure(ErrorCode code, string message, string source, List<SdfError> errors)
        {
            int line = 1;
            for (int i = errors.Count - 1; i >= 0; i--)
            {
                if (errors[i].LineNumber.HasValue)
                {
                    line = errors[i].LineNumber!.Value;
                    break;
                }
            }
            return new SdfError(code, message, source, line);
        }

        private List<SdfError> LoadNormalizedElement(Element sdf, ParserConfig? config, string? source)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            // Get SDF version
            var versionAttr = sdf.GetAttribute("version");
            if (versionAttr != null) Version = versionAttr.GetAsString();

            // A DOM error does not know its element: it is placed on the top-level element it came from.
            void Place(List<SdfError> found, Element on) =>
                SdfParser.Locate(found, 0, source, on.LineNumber ?? sdf.LineNumber, on.XmlPath);

            // Load worlds
            var worldElem = sdf.FindElement("world");
            while (worldElem != null)
            {
                var world = new World();
                var worldErrors = world.Load(worldElem, config);
                Place(worldErrors, worldElem);

                errors.AddRange(worldErrors);

                // Like upstream, the duplicate is reported but the world is still added.
                if (WorldNameExists(world.Name))
                {
                    var duplicate = new SdfError(ErrorCode.DuplicateName,
                        $"World with name[{world.Name}] already exists. " +
                        "Each world must have a unique name. Skipping this world.");
                    Place(new List<SdfError> { duplicate }, worldElem);
                    errors.Add(duplicate);
                }

                Worlds.Add(world);
                worldElem = worldElem.GetNextElement("world");
            }

            // Load the standalone model: all of them are checked, the first one is kept.
            var modelElem = sdf.FindElement("model");
            if (modelElem != null)
            {
                Model? first = null;
                int count = 0;
                for (var e = modelElem; e != null; e = e.GetNextElement("model"))
                {
                    var model = new Model();
                    var modelErrors = model.Load(e, config);
                    Place(modelErrors, e);
                    errors.AddRange(modelErrors);
                    count++;
                    first ??= model;
                }

                if (count > 1)
                    errors.Add(Placed("Root object can only contain one model. Using the first one found", modelElem, sdf, source));

                StandaloneModel = first;
                StandaloneLight = null;
                StandaloneActor = null;
            }

            // Load standalone light
            var lightElem = sdf.FindElement("light");
            if (lightElem != null)
            {
                Light? first = null;
                int count = 0;
                for (var e = lightElem; e != null; e = e.GetNextElement("light"))
                {
                    var light = new Light();
                    var lightErrors = light.Load(e);
                    Place(lightErrors, e);
                    errors.AddRange(lightErrors);
                    count++;
                    first ??= light;
                }

                if (count > 1)
                    errors.Add(Placed("Root object can only contain one light. Using the first one found.", lightElem, sdf, source));

                if (StandaloneModel == null && StandaloneLight == null && StandaloneActor == null)
                    StandaloneLight = first;
                else
                    errors.Add(Placed("Root object can only contain one of model, light or actor, but " +
                        "found more than one type of element. Skipping this light.", lightElem, sdf, source));
            }

            // Load standalone actor
            var actorElem = sdf.FindElement("actor");
            if (actorElem != null)
            {
                Actor? first = null;
                int count = 0;
                for (var e = actorElem; e != null; e = e.GetNextElement("actor"))
                {
                    var actor = new Actor();
                    var actorErrors = actor.Load(e);
                    Place(actorErrors, e);
                    errors.AddRange(actorErrors);
                    count++;
                    first ??= actor;
                }

                if (count > 1)
                    errors.Add(Placed("Root object can only contain one actor. Using the first one found.", actorElem, sdf, source));

                if (StandaloneModel == null && StandaloneLight == null && StandaloneActor == null)
                    StandaloneActor = first;
                else
                    errors.Add(Placed("Root object can only contain one of model, light or actor, but " +
                        "found more than one type of element. Skipping this actor.", actorElem, sdf, source));
            }

            return errors;
        }

        private static SdfError Placed(string message, Element on, Element sdf, string? source)
        {
            var error = new SdfError(ErrorCode.ElementIncorrectType, message);
            SdfParser.Locate(new List<SdfError> { error }, 0, source, on.LineNumber ?? sdf.LineNumber, on.XmlPath);
            return error;
        }

        /// <summary>
        /// Get world names from a file without fully loading (as upstream, only the file is read: the DOM is
        /// not built, so no model or world error is reported). A file without any world is an
        /// <see cref="ErrorCode.ElementInvalid"/> error.
        /// </summary>
        public static List<SdfError> WorldNamesFromFile(string filename, out List<string> worldNames)
        {
            worldNames = new List<string>();
            var errors = new List<SdfError>();

            var (element, parseErrors) = new SdfParser().ParseFile(filename);
            if (element == null)
            {
                string reason = parseErrors.Count > 0 ? parseErrors[0].Message : string.Empty;
                var error = new SdfError(ErrorCode.FileRead, $"Unable to load file[{filename}]:{reason}", filename,
                    parseErrors.Count > 0 && parseErrors[0].LineNumber.HasValue ? parseErrors[0].LineNumber!.Value : 1);
                errors.Add(error);
                return errors;
            }

            for (var world = element.FindElement("world"); world != null; world = world.GetNextElement("world"))
                worldNames.Add(world.GetAttribute("name")?.GetAsString() ?? string.Empty);

            if (worldNames.Count == 0)
            {
                string source = string.IsNullOrEmpty(element.FilePath) ? filename : element.FilePath;
                errors.Add(new SdfError(ErrorCode.ElementInvalid, "Failed to read the world tag.", source,
                    element.LineNumber ?? 1) { XmlPath = element.XmlPath });
            }

            return errors;
        }

        /// <summary>
        /// Convert back to an SDF element tree.
        /// </summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "sdf" };
            // The DOM always represents the latest spec: the parser converts older files on load, and
            // Version may still hold the file's own version when an unconverted tree was loaded. Declaring
            // that old version over latest-spec content would make the next load convert it again.
            elem.AddAttribute("version", "string", SdfDocument.DefaultVersion, true);
            elem.GetAttribute("version")!.SetFromString(SdfDocument.DefaultVersion);

            foreach (var world in Worlds)
                elem.InsertElement(world.ToElement());

            if (StandaloneModel != null)
                elem.InsertElement(StandaloneModel.ToElement());
            if (StandaloneLight != null)
                elem.InsertElement(StandaloneLight.ToElement());
            if (StandaloneActor != null)
                elem.InsertElement(StandaloneActor.ToElement());

            return elem;
        }

        /// <summary>
        /// Clone this root and all its contents.
        /// </summary>
        public Root Clone()
        {
            var clone = new Root { Version = Version };
            // Deep copy through the serialized DOM, so a root built in code and edits made after loading are kept.
            if (Element != null || WorldCount > 0 || StandaloneModel != null || StandaloneLight != null ||
                StandaloneActor != null)
                clone.LoadFromElement(ToElement());
            return clone;
        }
    }
}
