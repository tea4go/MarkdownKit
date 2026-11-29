using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Json5
{
    /// <summary>
    /// Writes a <see cref="Json5Value"/> as strict JSON text.
    /// </summary>
    internal static class JsonStringWriter
    {
        public static string Write(Json5Value value, Json5FormatOptions options)
        {
            if (value == null)
                value = Json5Value.Null;

            Json5FormatOptions opts = options ?? new Json5FormatOptions();
            string indentUnit = opts.IndentWidth > 0
                ? new string(opts.IndentChar, opts.IndentWidth)
                : "";

            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value, indentUnit, "");
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, Json5Value value, string indentUnit, string indent)
        {
            if (value == null)
                value = Json5Value.Null;

            switch (value.Type)
            {
                case Json5Type.String:
                    AppendQuoted(sb, (Json5String)value);
                    return;
                case Json5Type.Number:
                    sb.Append(FormatNumber((Json5Number)value));
                    return;
                case Json5Type.Boolean:
                    sb.Append(((Json5Boolean)value) ? "true" : "false");
                    return;
                case Json5Type.Null:
                    sb.Append("null");
                    return;
                case Json5Type.Date:
                    DateTimeOffset date = (Json5Date)value;
                    AppendQuoted(sb, date.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'", CultureInfo.InvariantCulture));
                    return;
                case Json5Type.Object:
                    WriteObject(sb, (Json5Object)value, indentUnit, indent);
                    return;
                case Json5Type.Array:
                    WriteArray(sb, (Json5Array)value, indentUnit, indent);
                    return;
            }

            throw new Json5SerializationException("Unsupported value type '" + value.Type + "'.");
        }

        private static void WriteObject(StringBuilder sb, Json5Object obj, string indentUnit, string indent)
        {
            if (obj.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            bool pretty = indentUnit.Length > 0;
            string childIndent = indent + indentUnit;

            sb.Append('{');
            bool first = true;

            foreach (KeyValuePair<string, Json5Value> pair in obj)
            {
                if (!first)
                    sb.Append(',');

                first = false;

                if (pretty)
                {
                    sb.Append('\n');
                    sb.Append(childIndent);
                }

                AppendQuoted(sb, pair.Key);
                sb.Append(':');

                if (pretty)
                    sb.Append(' ');

                WriteValue(sb, pair.Value, indentUnit, childIndent);
            }

            if (pretty)
            {
                sb.Append('\n');
                sb.Append(indent);
            }

            sb.Append('}');
        }

        private static void WriteArray(StringBuilder sb, Json5Array array, string indentUnit, string indent)
        {
            if (array.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            bool pretty = indentUnit.Length > 0;
            string childIndent = indent + indentUnit;

            sb.Append('[');
            bool first = true;

            foreach (Json5Value item in array)
            {
                if (!first)
                    sb.Append(',');

                first = false;

                if (pretty)
                {
                    sb.Append('\n');
                    sb.Append(childIndent);
                }

                WriteValue(sb, item, indentUnit, childIndent);
            }

            if (pretty)
            {
                sb.Append('\n');
                sb.Append(indent);
            }

            sb.Append(']');
        }

        private static void AppendQuoted(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                AppendEscaped(sb, c);
            sb.Append('"');
        }

        private static void AppendEscaped(StringBuilder sb, char c)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); return;
                case '\\': sb.Append("\\\\"); return;
                case '\b': sb.Append("\\b"); return;
                case '\f': sb.Append("\\f"); return;
                case '\n': sb.Append("\\n"); return;
                case '\r': sb.Append("\\r"); return;
                case '\t': sb.Append("\\t"); return;
            }

            int code = c;
            if (code < 0x20 || code == 0x2028 || code == 0x2029)
            {
                sb.Append("\\u");
                sb.Append(code.ToString("x4", CultureInfo.InvariantCulture));
                return;
            }

            sb.Append(c);
        }

        private static string FormatNumber(Json5Number number)
        {
            double value = number;
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new Json5SerializationException("JSON does not support NaN or Infinity.");

            string raw = number.Raw;
            if (raw != null && IsJsonNumber(raw))
                return raw;

            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Determines whether <paramref name="s"/> is a valid JSON number literal.
        /// </summary>
        private static bool IsJsonNumber(string s)
        {
            int i = 0;
            int n = s.Length;
            if (n == 0)
                return false;

            if (s[i] == '-')
            {
                i++;
                if (i == n)
                    return false;
            }

            if (s[i] == '0')
            {
                i++;
            }
            else if (s[i] >= '1' && s[i] <= '9')
            {
                i++;
                while (i < n && IsDigit(s[i]))
                    i++;
            }
            else
            {
                return false;
            }

            if (i < n && s[i] == '.')
            {
                i++;
                int fractionStart = i;
                while (i < n && IsDigit(s[i]))
                    i++;

                if (i == fractionStart)
                    return false;
            }

            if (i < n && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < n && (s[i] == '+' || s[i] == '-'))
                    i++;

                int exponentStart = i;
                while (i < n && IsDigit(s[i]))
                    i++;

                if (i == exponentStart)
                    return false;
            }

            return i == n;
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }
}
