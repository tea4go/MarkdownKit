using System;
using System.IO;
using System.Text;

namespace Json5
{
    /// <summary>
    /// Formats JSON text. The output is always strict JSON: double-quoted keys and strings, no comments,
    /// no trailing commas and no <c>NaN</c>/<c>Infinity</c>. Input may use the JSON5 extensions, which are
    /// normalized to standard JSON.
    /// </summary>
    public static class JsonFormatter
    {
        /// <summary>
        /// Formats JSON text and returns the result.
        /// </summary>
        /// <param name="json">The JSON (or JSON5) text to format.</param>
        /// <param name="options">Formatting options. When null, the default options are used.</param>
        /// <returns>The formatted strict JSON text.</returns>
        public static string Format(string json, Json5FormatOptions options = null)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));

            return JsonStringWriter.Write(Json5.Parse(json), options);
        }

        /// <summary>
        /// Reads the file at <paramref name="path"/> and returns its contents as formatted strict JSON.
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
