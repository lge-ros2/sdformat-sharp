// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// SDF XML parser — converts XML text to Element tree.
// Uses System.Xml (built into .NET) instead of tinyxml2.

#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// Parses SDF XML text or files into an Element tree.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The parser accepts any well-formed XML and builds one <see cref="Element"/> per XML element, so elements
    /// and attributes unknown to SDFormat are kept as they are. Element and attribute names keep their namespace
    /// prefix (<c>ns:tag</c>), the prefix does not have to be declared.
    /// </para>
    /// <para>
    /// Like upstream's <c>readXml</c>, an <c>&lt;sdf&gt;</c> document is checked against the SDF spec once it is
    /// converted: an element the spec does not define is reported through
    /// <see cref="ParserConfig.UnrecognizedElementsPolicy"/> (<see cref="ErrorCode.ElementIncorrectType"/>), an
    /// attribute it does not define through <see cref="ParserConfig.WarningsPolicy"/>
    /// (<see cref="ErrorCode.AttributeIncorrectType"/>) and a deprecated element through
    /// <see cref="ParserConfig.DeprecatedElementsPolicy"/> (<see cref="ErrorCode.ElementDeprecated"/>). Names with a
    /// namespace prefix and the content of <c>&lt;plugin&gt;</c> (and of an unknown element) are not checked. Under
    /// <see cref="EnforcementPolicy.Err"/> the finding is one of the returned errors, under
    /// <see cref="EnforcementPolicy.Warn"/> it goes to <see cref="Warnings"/>, under
    /// <see cref="EnforcementPolicy.Log"/> it is dropped.
    /// </para>
    /// <para>
    /// For an <c>&lt;sdf&gt;</c> root the declared version is remembered in <see cref="Element.OriginalVersion"/>
    /// and the tree is converted to the latest version (<see cref="Converter"/>). Every error carries the source
    /// it came from (the file path, or <see cref="StringSource"/> for text) and, where one is known, the line.
    /// </para>
    /// </remarks>
    public class SdfParser
    {
        /// <summary>
        /// The source name reported in the <see cref="SdfError.FilePath"/> of errors found in text that was
        /// not read from a file (upstream's <c>kSdfStringSource</c>).
        /// </summary>
        public const string StringSource = "<data-string>";

        private readonly ParserConfig? _config;
        private readonly List<SdfError> _warnings = new();

        /// <summary>A parser that follows the policies of <see cref="ParserConfig.GlobalConfig"/>.</summary>
        public SdfParser()
        {
        }

        /// <summary>A parser that follows the policies of <paramref name="config"/>.</summary>
        public SdfParser(ParserConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <summary>
        /// The configuration whose <see cref="ParserConfig.UnrecognizedElementsPolicy"/>,
        /// <see cref="ParserConfig.WarningsPolicy"/> and <see cref="ParserConfig.DeprecatedElementsPolicy"/>
        /// apply (<see cref="ParserConfig.GlobalConfig"/> unless one was given to the constructor).
        /// </summary>
        public ParserConfig Config => _config ?? ParserConfig.GlobalConfig;

        /// <summary>
        /// What the last <see cref="Parse"/> / <see cref="ParseFile"/> call reported under the
        /// <see cref="EnforcementPolicy.Warn"/> policy (upstream prints these with <c>sdfwarn</c>): they are
        /// not part of the returned errors. Cleared at the start of every call, so a parser instance must not
        /// be used by several threads at once.
        /// </summary>
        public IReadOnlyList<SdfError> Warnings => _warnings;

        /// <summary>
        /// Parse an SDF XML string into an Element tree.
        /// Returns a tuple of (root element, errors). The root element is null when the text is not
        /// well-formed XML (<see cref="ErrorCode.StringRead"/>).
        /// </summary>
        public (Element? Root, List<SdfError> Errors) Parse(string xmlString)
        {
            if (xmlString == null) throw new ArgumentNullException(nameof(xmlString));

            var errors = new List<SdfError>();
            _warnings.Clear();

            // tinyxml2 skips a byte order mark; a string may still carry the decoded one.
            string text = xmlString.Length > 0 && xmlString[0] == (char)0xFEFF ? xmlString.Substring(1) : xmlString;

            Element? root;
            try
            {
                using var reader = CreateReader(new StringReader(text));
                root = ReadDocument(reader, null);
            }
            catch (XmlException ex)
            {
                errors.Add(XmlFailure(ErrorCode.StringRead, "Error parsing XML from string: ", ex, StringSource));
                return (null, errors);
            }

            return (Finish(root, StringSource, errors), errors);
        }

        /// <summary>
        /// Parse an SDF file into an Element tree. Every element is annotated with the file path and its line.
        /// Returns a tuple of (root element, errors). The root element is null when the file cannot be found or
        /// read, or is not well-formed XML (<see cref="ErrorCode.FileRead"/>).
        /// A directory is resolved through its <c>model.config</c> (or the deprecated <c>manifest.xml</c>) to the
        /// model file it names.
        /// </summary>
        public (Element? Root, List<SdfError> Errors) ParseFile(string filePath)
        {
            if (filePath == null) throw new ArgumentNullException(nameof(filePath));

            var errors = new List<SdfError>();
            _warnings.Clear();
            string path = filePath;

            if (Directory.Exists(path))
            {
                var modelFile = ResolveModelFile(path, errors);
                if (modelFile == null)
                    return (null, errors);
                path = modelFile;
            }

            if (!File.Exists(path))
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Error finding file [{filePath}].", filePath, 1));
                return (null, errors);
            }

            Element? root;
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = CreateReader(stream);
                root = ReadDocument(reader, path);
            }
            catch (XmlException ex)
            {
                errors.Add(XmlFailure(ErrorCode.FileRead, $"Error parsing XML in file [{path}]: ", ex, path));
                return (null, errors);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Error reading file [{path}]: {ex.Message}", path, 1));
                return (null, errors);
            }

            return (Finish(root, path, errors), errors);
        }

        // ---- XML reading ----------------------------------------------------------------------------------

        // System.Xml.Linq cannot represent a prefix that has no namespace declaration, and SDF files do use
        // such names (tinyxml2 does not care), so the tree is built straight from the reader with namespace
        // processing turned off. Entities declared in a DTD are not expanded (as in tinyxml2).
        private static XmlTextReader CreateReader(TextReader input) => Configure(new XmlTextReader(input));

        private static XmlTextReader CreateReader(Stream input) => Configure(new XmlTextReader(input));

        private static XmlTextReader Configure(XmlTextReader reader)
        {
            reader.Namespaces = false;
            reader.DtdProcessing = DtdProcessing.Ignore;
            reader.XmlResolver = null;
            reader.WhitespaceHandling = WhitespaceHandling.None;
            return reader;
        }

        private static SdfError XmlFailure(ErrorCode code, string prefix, XmlException ex, string source)
        {
            return new SdfError(code, prefix + ex.Message, source, ex.LineNumber > 0 ? ex.LineNumber : 1);
        }

        private static Element? ReadDocument(XmlTextReader reader, string? filePath)
        {
            Element? root = null;
            while (reader.Read())
            {
                // A second root element, text or an entity outside of the root makes the reader throw.
                if (reader.NodeType == XmlNodeType.Element)
                    root = ReadElement(reader, filePath, string.Empty);
            }

            if (root == null)
                throw new XmlException("Root element is missing.", null, 1, 1);

            return root;
        }

        // Reads the element the reader is positioned on, up to and including its end tag.
        private static Element ReadElement(XmlTextReader reader, string? filePath, string parentXmlPath)
        {
            var element = new Element { Name = reader.Name };
            element.LineNumber = reader.LineNumber;
            if (filePath != null)
                element.FilePath = filePath;

            bool isEmpty = reader.IsEmptyElement;
            string? nameValue = null;

            if (reader.MoveToFirstAttribute())
            {
                do
                {
                    string attrName = reader.Name;

                    // The default namespace declaration is not an SDF attribute.
                    if (attrName == "xmlns")
                        continue;

                    element.AddAttribute(attrName, "string", "", false);
                    element.GetAttribute(attrName)?.SetFromString(reader.Value);

                    if (attrName == "name")
                        nameValue = reader.Value;
                }
                while (reader.MoveToNextAttribute());

                reader.MoveToElement();
            }

            // Same form as upstream: /sdf/world[@name="w"]/model[@name="m"]
            element.XmlPath = parentXmlPath + "/" + element.Name +
                (nameValue != null ? "[@name=\"" + nameValue + "\"]" : string.Empty);

            if (isEmpty)
                return element;

            // Text content (only direct text, not from children)
            var text = new StringBuilder();
            var children = new List<Element>();

            while (reader.Read())
            {
                var type = reader.NodeType;
                if (type == XmlNodeType.EndElement)
                    break;

                if (type == XmlNodeType.Element)
                    children.Add(ReadElement(reader, filePath, element.XmlPath));
                else if (type == XmlNodeType.Text || type == XmlNodeType.CDATA ||
                    type == XmlNodeType.SignificantWhitespace || type == XmlNodeType.Whitespace)
                    text.Append(reader.Value);
                else if (type == XmlNodeType.EntityReference)
                    // An entity that is not one of the predefined ones stays as written (as in tinyxml2).
                    text.Append('&').Append(reader.Name).Append(';');
            }

            string textContent = text.ToString().Trim();
            if (textContent.Length > 0)
            {
                // The type is not known without the spec; specific loaders parse the string as needed.
                element.AddValue("string", "", false);
                element.Value!.SetFromString(textContent);
            }

            foreach (var child in children)
                element.InsertElement(child);

            return element;
        }

        // ---- Post-processing ------------------------------------------------------------------------------

        // Validate the <sdf> root, convert it to the latest version and normalize the poses. Errors found on
        // the way get the source and the location of the element they were found on (the <sdf> root for those
        // of the converter).
        private Element? Finish(Element? root, string source, List<SdfError> errors)
        {
            if (root == null)
                return null;

            if (root.Name == "sdf")
            {
                var versionAttr = root.GetAttribute("version");
                if (versionAttr == null)
                {
                    errors.Add(new SdfError(ErrorCode.AttributeMissing,
                        "Required attribute[version] in element[sdf] is not specified in SDF.", source,
                        root.LineNumber ?? 1) { XmlPath = root.XmlPath });
                }
                else
                {
                    // Convert() reads the declared version from the attribute and stamps the latest one.
                    if (string.IsNullOrEmpty(root.OriginalVersion))
                        root.OriginalVersion = versionAttr.GetAsString();

                    int first = errors.Count;
                    errors.AddRange(Converter.ConvertToLatest(root));
                    Locate(errors, first, source, root.LineNumber, root.XmlPath);
                }
            }

            int normalizeStart = errors.Count;
            NormalizePoseElements(root, errors, source);
            Locate(errors, normalizeStart, source, root.LineNumber, null);

            // The tree is of the latest version now, unless it could not be converted.
            if (root.Name == "sdf" && root.GetAttribute("version")?.GetAsString() == SdfSpec.Version)
                new SpecCheck(Config, source, errors, _warnings).Run(root);

            return root;
        }

        // ---- Spec check ------------------------------------------------------------------------------------

        // Port of the checks upstream's readXml() / readAttributes() make while reading the XML against the
        // element descriptions of the spec (src/parser.cc): an element the spec does not define, an attribute
        // it does not define and a deprecated element are reported through the configured policies
        // (enforceConfigurablePolicyCondition). The tree is not changed: unknown content stays where it is,
        // as upstream copies it into the parent.
        private readonly struct SpecCheck
        {
            private readonly ParserConfig _config;
            private readonly string _source;
            private readonly List<SdfError> _errors;
            private readonly List<SdfError> _warnings;

            internal SpecCheck(ParserConfig config, string source, List<SdfError> errors, List<SdfError> warnings)
            {
                _config = config;
                _source = source;
                _errors = errors;
                _warnings = warnings;
            }

            internal void Run(Element sdf) => Check(sdf, SdfSpec.Descriptions[0]);

            private void Check(Element element, SdfSpec.Desc desc)
            {
                if (desc.Deprecated)
                {
                    Enforce(_config.DeprecatedElementsPolicy, ErrorCode.ElementDeprecated,
                        "SDF Element[" + element.Name + "] is deprecated\n", element, element.XmlPath);
                }

                var attributes = element.Attributes;
                for (int i = 0; i < attributes.Count; i++)
                {
                    string key = attributes[i].Key;
                    // A namespaced attribute is a custom one.
                    if (key.IndexOf(':') >= 0 || desc.Attributes.Contains(key))
                        continue;

                    Enforce(_config.WarningsPolicy, ErrorCode.AttributeIncorrectType,
                        "XML Attribute[" + key + "] in element[" + element.Name + "] not defined in SDF.\n",
                        element, element.XmlPath + "[@" + key + "=\"" + attributes[i].GetAsString() + "\"]");
                }

                // copy_data (<plugin>): the children are plugin-defined.
                if (desc.CopyData)
                    return;

                var children = element.Children;
                for (int i = 0; i < children.Count; i++)
                {
                    var child = children[i];
                    if (desc.Children.TryGetValue(child.Name, out int id))
                    {
                        // An <include> is checked against its description where the parent has one
                        // (validateIncludeElement) and is never reported as unknown itself.
                        Check(child, SdfSpec.Descriptions[id]);
                    }
                    else if (child.Name != "include" && child.Name.IndexOf(':') < 0)
                    {
                        // Like upstream, the content of an unknown element is copied without a look inside.
                        Enforce(_config.UnrecognizedElementsPolicy, ErrorCode.ElementIncorrectType,
                            "XML Element[" + child.Name + "], child of element[" + element.Name +
                            "], not defined in SDF. Copying[" + child.Name + "] as children of [" +
                            element.Name + "].\n", child, child.XmlPath);
                    }
                }
            }

            private void Enforce(EnforcementPolicy policy, ErrorCode code, string message, Element on, string xmlPath)
            {
                if (policy == EnforcementPolicy.Log)
                    return;

                string file = !string.IsNullOrEmpty(on.FilePath) ? on.FilePath : _source;
                var error = new SdfError(code, message) { FilePath = file, LineNumber = on.LineNumber };
                if (!string.IsNullOrEmpty(xmlPath))
                    error.XmlPath = xmlPath;

                (policy == EnforcementPolicy.Err ? _errors : _warnings).Add(error);
            }
        }

        // Fill in what a error from the given index on does not know about its location.
        internal static void Locate(List<SdfError> errors, int start, string? source, int? line, string? xmlPath)
        {
            for (int i = start; i < errors.Count; i++)
            {
                var error = errors[i];
                if (string.IsNullOrEmpty(error.FilePath) && !string.IsNullOrEmpty(source))
                    error.FilePath = source;
                if (!error.LineNumber.HasValue && line.HasValue)
                    error.LineNumber = line;
                if (string.IsNullOrEmpty(error.XmlPath) && !string.IsNullOrEmpty(xmlPath))
                    error.XmlPath = xmlPath;
            }
        }

        /// <summary>
        /// Validate every &lt;pose&gt; element of a tree and rewrite the ones that use the SDF 1.9 attributes
        /// <c>degrees="true"</c> and/or <c>rotation_format="quat_xyzw"</c> into the default form
        /// (<c>x y z roll pitch yaw</c> in radians) without those two attributes. Everything that reads a pose
        /// (<see cref="Param.Pose3dValue"/>) then sees the right value, and serializing writes radians rpy.
        /// A pose with an invalid attribute value, an invalid combination (<c>degrees</c> with a quaternion),
        /// a wrong number of values or a non-finite number adds an error (an invalid pose that carries one of
        /// the two attributes is reset to the zero pose, as upstream keeps the default value). Poses inside
        /// &lt;plugin&gt; elements are plugin-defined content and are skipped. Safe to call more than once.
        /// </summary>
        internal static void NormalizePoseElements(Element element, List<SdfError> errors, string? source = null)
        {
            if (element.Name == "plugin")
                return;

            if (element.Name == "pose")
                NormalizePoseElement(element, errors, source);

            foreach (var child in element.Children)
                NormalizePoseElements(child, errors, source);
        }

        private static void NormalizePoseElement(Element pose, List<SdfError> errors, string? source)
        {
            var degreesAttr = pose.GetAttribute("degrees");
            var formatAttr = pose.GetAttribute("rotation_format");

            void DropAttributes()
            {
                if (degreesAttr != null) pose.RemoveAttribute("degrees");
                if (formatAttr != null) pose.RemoveAttribute("rotation_format");
            }

            // A pose that cannot be read as written keeps its default value (as in libsdformat). When it
            // carries one of the rotation attributes its text would otherwise be misread as radians rpy,
            // so it is reset to the zero pose and the attributes are dropped (which also keeps a second
            // pass from reporting the same error again).
            void Fail(string message)
            {
                var error = new SdfError(ErrorCode.ParameterError, message);
                string? file = !string.IsNullOrEmpty(pose.FilePath) ? pose.FilePath : source;
                if (!string.IsNullOrEmpty(file))
                    error.FilePath = file;
                error.LineNumber = pose.LineNumber;
                if (!string.IsNullOrEmpty(pose.XmlPath))
                    error.XmlPath = pose.XmlPath;
                errors.Add(error);

                if (degreesAttr != null || formatAttr != null)
                {
                    pose.Value?.SetFromString(Pose3d.Zero.ToString());
                    DropAttributes();
                }
            }

            // Empty means the default, e.g. an attribute that is declared but was never set.
            string degreesText = degreesAttr?.GetAsString().Trim().ToLowerInvariant() ?? string.Empty;
            string formatText = formatAttr?.GetAsString().Trim() ?? string.Empty;

            bool inDegrees = false;
            if (degreesText.Length > 0)
            {
                if (degreesText == "true" || degreesText == "1")
                    inDegrees = true;
                else if (degreesText != "false" && degreesText != "0")
                {
                    Fail("Invalid boolean value found for attribute //pose[@degrees].");
                    return;
                }
            }

            bool quaternion = false;
            if (formatText.Length > 0 && formatText != "euler_rpy")
            {
                if (formatText == "quat_xyzw")
                {
                    quaternion = true;
                }
                else
                {
                    Fail($"Undefined attribute //pose[@rotation_format='{formatText}'], " +
                        "only 'euler_rpy' and 'quat_xyzw' is supported.");
                    return;
                }
            }

            string text = pose.Value?.GetAsString() ?? string.Empty;

            // An empty <pose/> is the zero pose, only the attributes need to go.
            if (text.Trim().Length > 0)
            {
                if (!Pose3d.TryParse(text, quaternion, inDegrees, out var parsed, out var error))
                {
                    Fail(error);
                    return;
                }

                // Only rewrite what is not already in the default form, so authored text stays as written.
                if (quaternion || inDegrees)
                    pose.Value!.SetFromString(parsed.ToString());
            }
            else if (quaternion && inDegrees)
            {
                Fail("The attribute //pose[@degrees='true'] does not apply when parsing quaternions, " +
                    "//pose[@rotation_format='quat_xyzw'].");
                return;
            }

            DropAttributes();
        }

        // ---- Model directories ----------------------------------------------------------------------------

        // Port of upstream getModelFilePath(): the model file a directory's model.config (or manifest.xml)
        // names for the best supported SDF version.
        private static string? ResolveModelFile(string directory, List<SdfError> errors)
        {
            string configPath = Path.Combine(directory, "model.config");
            if (!File.Exists(configPath))
            {
                configPath = Path.Combine(directory, "manifest.xml");
                if (!File.Exists(configPath))
                {
                    errors.Add(new SdfError(ErrorCode.FileRead,
                        $"Could not find model.config or manifest.xml in [{directory}]", directory, 1));
                    return null;
                }

                errors.Add(new SdfError(ErrorCode.Warning,
                    "The manifest.xml for a model is deprecated. Please rename manifest.xml to model.config.",
                    configPath, 1));
            }

            XElement? modelXml;
            try
            {
                using var stream = new FileStream(configPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                modelXml = XDocument.Load(stream, LoadOptions.SetLineInfo).Root;
            }
            catch (XmlException ex)
            {
                errors.Add(XmlFailure(ErrorCode.ParsingError, $"Error parsing XML in file [{configPath}]: ", ex, configPath));
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Error reading file [{configPath}]: {ex.Message}", configPath, 1));
                return null;
            }

            if (modelXml == null || modelXml.Name.LocalName != "model")
            {
                errors.Add(new SdfError(ErrorCode.ParsingError,
                    $"No <model> element in configFile[{configPath}]", configPath, LineOf(modelXml)));
                return null;
            }

            string modelName = modelXml.Element("name")?.Value ?? string.Empty;
            int latestMajor = 0, latestMinor = 0;
            TryParseVersion(SdfDocument.DefaultVersion, out latestMajor, out latestMinor);

            // The newest <sdf> the parser can read; without any version the first one is used.
            XElement? best = null;
            int bestMajor = 0, bestMinor = 0;
            XElement? first = null;
            foreach (var sdf in modelXml.Elements("sdf"))
            {
                first ??= sdf;
                var versionText = (string?)sdf.Attribute("version");
                if (versionText == null || !TryParseVersion(versionText, out int major, out int minor))
                    continue;

                if (major < bestMajor || (major == bestMajor && minor <= bestMinor))
                    continue;

                if (major < latestMajor || (major == latestMajor && minor <= latestMinor))
                {
                    best = sdf;
                    bestMajor = major;
                    bestMinor = minor;
                }
                else
                {
                    errors.Add(new SdfError(ErrorCode.Warning,
                        $"Ignoring version {versionText} for model {modelName} because is newer than this sdf parser " +
                        $"(version {SdfDocument.DefaultVersion})", configPath, LineOf(sdf)));
                }
            }

            var chosen = best ?? first;
            string modelFileName = chosen?.Value.Trim() ?? string.Empty;
            if (chosen == null || modelFileName.Length == 0)
            {
                errors.Add(new SdfError(ErrorCode.ParsingError,
                    $"Failure to detect an sdf tag in the model config file for model: {modelName}",
                    configPath, LineOf(modelXml)));
                return null;
            }

            if (best == null)
            {
                errors.Add(new SdfError(ErrorCode.Warning,
                    $"Can not find the XML attribute 'version' in sdf XML tag for model: {modelName}. " +
                    "Please specify the SDF protocol supported in the model configuration file. " +
                    "The first sdf tag in the config file will be used ", configPath, LineOf(chosen)));
            }

            return Path.Combine(directory, modelFileName);
        }

        private static bool TryParseVersion(string text, out int major, out int minor)
        {
            major = 0;
            minor = 0;
            var parts = text.Trim().Split('.');
            if (parts.Length < 2)
                return false;
            return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major) &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor);
        }

        private static int LineOf(XElement? element) =>
            element is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 1;
    }
}
