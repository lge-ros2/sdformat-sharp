// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Shared helpers for the Converter*Tests: parse an SDF string WITHOUT the automatic
// conversion SdfParser.Parse() applies, dump an Element tree canonically, and navigate it.

using System.Text;
using System.Text.RegularExpressions;
using SDFormat;

namespace SDFormat.Tests
{
    internal static class ConverterTestHelpers
    {
        /// <summary>
        /// Parses XML into an Element tree. <c>SdfParser.Parse</c> converts every `&lt;sdf&gt;` document to
        /// the latest version on the spot, so an `&lt;sdf&gt;` root is parsed under a temporary name and
        /// renamed back: the tree is exactly what the file says, in its original version.
        /// </summary>
        public static Element Raw(string xml)
        {
            xml = xml.TrimStart();
            bool isSdf = Regex.IsMatch(xml, @"^(<\?xml[^>]*\?>\s*)?(<!--.*?-->\s*)*<sdf[\s>/]", RegexOptions.Singleline);
            if (isSdf)
            {
                xml = Regex.Replace(xml, @"<sdf(?=[\s>/])", "<rawsdf");
                xml = xml.Replace("</sdf>", "</rawsdf>");
            }

            var (root, errors) = new SdfParser().Parse(xml);
            Assert.Empty(errors);
            Assert.NotNull(root);
            if (isSdf) root!.Name = "sdf";
            return root!;
        }

        /// <summary>One line per element: <c>name attr=value ... : text</c>, indented by depth.</summary>
        public static string Dump(Element e)
        {
            var sb = new StringBuilder();
            Dump(sb, e, 0);
            return sb.ToString();
        }

        private static void Dump(StringBuilder sb, Element e, int depth)
        {
            sb.Append(' ', depth * 2).Append(e.Name);
            foreach (var a in e.Attributes)
                sb.Append(' ').Append(a.Key).Append("='").Append(a.GetAsString()).Append('\'');
            string? text = e.Value?.GetAsString();
            if (!string.IsNullOrEmpty(text))
                sb.Append(" : ").Append(text);
            sb.Append('\n');
            foreach (var c in e.Children)
                Dump(sb, c, depth + 1);
        }

        /// <summary>Asserts that <paramref name="actual"/> has exactly the tree described by <paramref name="expectedXml"/>.</summary>
        public static void AssertTree(string expectedXml, Element actual)
        {
            Assert.Equal(Dump(Raw(expectedXml)), Dump(actual));
        }

        /// <summary>
        /// Finds a descendant by a "/"-separated path. A segment is <c>name</c> (first child with that
        /// name), <c>name[x]</c> (first child with that name whose name attribute is x) or <c>name#n</c>
        /// (the n-th child with that name, from 0). Fails the test when the element does not exist.
        /// </summary>
        public static Element At(this Element root, string path)
        {
            var e = root.TryAt(path);
            Assert.True(e != null, $"no element at '{path}' in:\n{Dump(root)}");
            return e!;
        }

        public static Element? TryAt(this Element root, string path)
        {
            Element? cur = root;
            foreach (var segment in path.Split('/'))
            {
                string name = segment;
                string? nameAttr = null;
                int index = 0;

                int b = segment.IndexOf('[');
                if (b >= 0)
                {
                    name = segment.Substring(0, b);
                    nameAttr = segment.Substring(b + 1, segment.Length - b - 2);
                }
                int h = segment.IndexOf('#');
                if (h >= 0)
                {
                    name = segment.Substring(0, h);
                    index = int.Parse(segment.Substring(h + 1));
                }

                Element? found = null;
                int seen = 0;
                foreach (var c in cur!.Children)
                {
                    if (c.Name != name) continue;
                    if (nameAttr != null && c.GetAttribute("name")?.GetAsString() != nameAttr) continue;
                    if (seen++ == index) { found = c; break; }
                }
                if (found == null) return null;
                cur = found;
            }
            return cur;
        }

        public static string? Attr(this Element e, string key) => e.GetAttribute(key)?.GetAsString();

        public static string? Txt(this Element e)
        {
            string? text = e.Value?.GetAsString();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        public static int CountChildren(this Element e, string name) => e.Children.Count(c => c.Name == name);

        public static string Version(this Element sdf) => sdf.GetAttribute("version")!.GetAsString();

        public static List<Element> Descendants(this Element e)
        {
            var all = new List<Element>();
            foreach (var c in e.Children)
            {
                all.Add(c);
                all.AddRange(c.Descendants());
            }
            return all;
        }

        public static string Messages(IEnumerable<SdfError> errors) =>
            string.Join("\n", errors.Select(e => e.Message));

        public static string DataFile(string relative) =>
            Path.Combine(AppContext.BaseDirectory, "data", relative.Replace('/', Path.DirectorySeparatorChar));
    }
}
