// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - SDFImpl.hh

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SDFormat
{
    /// <summary>
    /// The SDF (Simulation Description Format) document class.
    /// This holds the root element tree and provides methods for
    /// reading, writing, and manipulating SDF documents.
    /// </summary>
    public class SdfDocument
    {
        /// <summary>Default SDF version used when creating new documents.</summary>
        public const string DefaultVersion = "1.12";

        private static readonly object _versionLock = new();
        private static string _version = DefaultVersion;

        /// <summary>The root element of the SDF document tree.</summary>
        public Element? RootElement { get; set; }

        /// <summary>The file path from which this document was loaded.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// The SDF version the document was written in, as declared by the loaded text or file (the tree itself
        /// has been converted to the latest version). <see cref="DefaultVersion"/> for a document that was not
        /// loaded.
        /// </summary>
        public string OriginalVersion { get; set; } = DefaultVersion;

        /// <summary>Get or set the global SDF version (thread-safe).</summary>
        public static string Version
        {
            get { lock (_versionLock) return _version; }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                lock (_versionLock) _version = value;
            }
        }

        /// <summary>Set the root element and update from an SDF string. Errors are discarded.</summary>
        public void SetFromString(string sdfData) => SetFromString(sdfData, new List<SdfError>());

        /// <summary>
        /// Set the root element and update from an SDF string, adding what went wrong to
        /// <paramref name="errors"/>. A string that is not well-formed XML leaves the document without a root
        /// element (and adds a <see cref="ErrorCode.ParsingError"/> after the parser's own error, as upstream).
        /// <see cref="OriginalVersion"/> is the version declared by the string.
        /// </summary>
        public void SetFromString(string sdfData, List<SdfError> errors)
        {
            if (errors == null) throw new ArgumentNullException(nameof(errors));

            var parser = new SdfParser();
            var (root, parseErrors) = parser.Parse(sdfData);
            errors.AddRange(parseErrors);
            Assign(root, string.Empty);

            if (root == null)
            {
                errors.Add(new SdfError(ErrorCode.ParsingError, $"Unable to parse sdf string[{sdfData}]",
                    SdfParser.StringSource, errors.Count > 0 && errors[errors.Count - 1].LineNumber.HasValue
                        ? errors[errors.Count - 1].LineNumber!.Value : 1));
            }
        }

        /// <summary>
        /// Set the root element and update from an SDF file, adding what went wrong to
        /// <paramref name="errors"/>. <see cref="FilePath"/> is the file read and <see cref="OriginalVersion"/>
        /// the version it declares. A file that cannot be read leaves the document without a root element.
        /// </summary>
        public void SetFromFile(string filename, List<SdfError> errors)
        {
            if (errors == null) throw new ArgumentNullException(nameof(errors));

            var (root, parseErrors) = new SdfParser().ParseFile(filename);
            errors.AddRange(parseErrors);
            Assign(root, root != null ? (string.IsNullOrEmpty(root.FilePath) ? filename : root.FilePath) : string.Empty);
        }

        private void Assign(Element? root, string filePath)
        {
            RootElement = root;
            FilePath = filePath;
            OriginalVersion = root != null && !string.IsNullOrEmpty(root.OriginalVersion)
                ? root.OriginalVersion
                : DefaultVersion;
        }

        /// <summary>Clear the document.</summary>
        public void Clear()
        {
            RootElement = null;
            FilePath = string.Empty;
            OriginalVersion = DefaultVersion;
        }

        /// <summary>
        /// Write the SDF document to a file. Nothing is written for a document without a root element.
        /// </summary>
        public void Write(string filename)
        {
            if (RootElement == null) return;
            string xml = ToXmlString();
            File.WriteAllText(filename, xml);
        }

        /// <summary>
        /// Write the SDF document to a file, reporting a file that cannot be opened for writing as a
        /// <see cref="ErrorCode.FileRead"/> error instead of throwing (as upstream's <c>SDF::Write</c>).
        /// </summary>
        public void Write(string filename, List<SdfError> errors)
        {
            if (errors == null) throw new ArgumentNullException(nameof(errors));

            try
            {
                Write(filename);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add(new SdfError(ErrorCode.FileRead, $"Unable to open file[{filename}] for writing.", filename, 1));
            }
        }

        /// <summary>
        /// Convert the document to an XML string. A root element that is not &lt;sdf&gt; is wrapped in an
        /// &lt;sdf&gt; element of the global <see cref="Version"/>, as upstream's <c>SDF::ToString</c> does.
        /// </summary>
        public string ToXmlString() => Render(null, null);

        /// <summary>
        /// <see cref="ToXmlString()"/> written as <paramref name="config"/> asks (SDF::ToString with a PrintConfig),
        /// see <see cref="Element.ToString(string, PrintConfig)"/>.
        /// </summary>
        public string ToXmlString(PrintConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            return Render(config, null);
        }

        /// <summary>
        /// <see cref="ToXmlString(PrintConfig)"/> that reports what it could not rewrite in
        /// <paramref name="errors"/>, see <see cref="Element.ToString(string, PrintConfig, List{SdfError})"/>.
        /// </summary>
        public string ToXmlString(PrintConfig config, List<SdfError> errors)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (errors == null) throw new ArgumentNullException(nameof(errors));
            return Render(config, errors);
        }

        private string Render(PrintConfig? config, List<SdfError>? errors)
        {
            if (RootElement == null)
                return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("<?xml version='1.0' ?>");

            bool wrap = RootElement.Name != "sdf";
            if (wrap)
                sb.Append("<sdf version='").Append(Version).AppendLine("'>");

            if (config == null)
                sb.Append(RootElement.ToString(""));
            else
                sb.Append(errors == null ? RootElement.ToString("", config) : RootElement.ToString("", config, errors));

            if (wrap)
                sb.Append("</sdf>");

            return sb.ToString();
        }

        /// <summary>
        /// Get the document content as a string.
        /// </summary>
        public override string ToString() => ToXmlString();

        /// <summary>
        /// Wrap an element inside a root SDF element with version.
        /// </summary>
        public static Element WrapInRoot(Element element)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));

            var root = new Element { Name = "sdf" };
            root.AddAttribute("version", "string", DefaultVersion, true);
            root.GetAttribute("version")!.SetFromString(Version);
            root.InsertElement(element.Clone());
            return root;
        }
    }
}
