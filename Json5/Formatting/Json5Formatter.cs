using System;
using System.IO;
using System.Text;

namespace Json5
{
    /// <summary>
    /// Formats JSON5 text while preserving comments and the original spelling of values (quotes, unquoted keys,
    /// hex numbers and so on). Only whitespace and line layout are changed.
    /// </summary>
    public static class Json5Formatter
    {
        /// <summary>
        /// Formats JSON5 text and returns the result.
        /// </summary>
        /// <param name="json5">The JSON5 text to format.</param>
        /// <param name="options">Formatting options. When null, the default options are used.</param>
        /// <returns>The formatted JSON5 text.</returns>
        public static string Format(string json5, Json5FormatOptions options = null)
        {
            if (json5 == null)
                throw new ArgumentNullException(nameof(json5));

            // Validate with the parser first so syntax errors surface as the usual parsing exceptions.
            Json5.Parse(json5);

            return Json5FormatWriter.Write(Json5FormatScanner.Scan(json5), options);
        }

        /// <summary>
        /// Reads the file at <paramref name="path"/> and returns its contents as formatted JSON5.
        /// The file is not modified.
        /// </summary>
        public static string FormatFile(string path, Json5FormatOptions options = null)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));

            return Format(File.ReadAllText(path), options);
        }

        /// <summary>
        /// Formats the file at <paramref name="path"/> in place. The file is written back as UTF-8
        /// without a byte order mark.
        /// </summary>
        public static void FormatFileInPlace(string path, Json5FormatOptions options = null)
        {
            string formatted = FormatFile(path, options);
            File.WriteAllText(path, formatted, new UTF8Encoding(false));
        }
    }
}
