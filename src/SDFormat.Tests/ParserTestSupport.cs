// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Shared helpers of the parser entry point tests: a temp directory for the files they load.

using System;
using System.IO;
using System.Text;

namespace SDFormat.Tests
{
    /// <summary>A directory under the temp folder that is removed again when disposed.</summary>
    internal sealed class ParserTempDir : IDisposable
    {
        public string Path { get; }

        public ParserTempDir()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sdfsharp-parser-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        /// <summary>Writes UTF-8 text (no byte order mark) and returns the full path.</summary>
        public string Write(string name, string content) => Write(name, content, new UTF8Encoding(false));

        public string Write(string name, string content, Encoding encoding)
        {
            var path = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, encoding);
            return path;
        }

        public string WriteBytes(string name, byte[] bytes)
        {
            var path = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static class ParserSamples
    {
        public const string Model = "<model name='m'><link name='l'/></model>";

        public static string Sdf(string body, string version = "1.12") => $"<sdf version='{version}'>{body}</sdf>";

        public static string ModelSdf => Sdf(Model);

        public static string WorldSdf(string name = "w") => Sdf($"<world name='{name}'/>");
    }
}
