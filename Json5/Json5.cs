using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Json5
{
    using Parsing;

    /// <summary>
    /// Contains methods for parsing and generating JSON5 text.
    /// </summary>
    public static class Json5
    {
        /// <summary>
        /// Parses JSON5 text into a JSON5 value.
        /// </summary>
        /// <param name="text">The text to parse.</param>
        /// <param name="reviver">An optional function to tranform the parsed values.</param>
        /// <returns>A JSON5 value.</returns>
        public static Json5Value Parse(string text, Func<Json5Container, string, Json5Value, Json5Value> reviver = null)
        {
            Json5Parser parser = new Json5Parser(new StringReader(text));
            Json5Value value = parser.Parse();

            if (reviver != null)
                return Transform(value, reviver);

            return value;
        }

        /// <summary>
        /// Parses JSON5 text into a JSON5 value, transforming each value with <paramref name="reviver"/>.
        /// </summary>
        /// <param name="text">The text to parse.</param>
        /// <param name="reviver">A function that receives each key and value.</param>
        /// <returns>A JSON5 value.</returns>
        public static Json5Value Parse(string text, Func<string, Json5Value, Json5Value> reviver)
        {
            Func<Json5Container, string, Json5Value, Json5Value> r = null;
            if (reviver != null)
                r = (p, k, v) => reviver(k, v);

            return Parse(text, r);
        }

        public static string Stringify(Json5Value value, Func<Json5Container, string, Json5Value, Json5Value> replacer, string space = null)
        {
            if (replacer != null)
                value = Transform(value, replacer);

            if (value == null)
                return "null";

            return value.ToJson5String(space);
        }

        public static string Stringify(Json5Value value, Func<Json5Container, string, Json5Value, Json5Value> replacer, int space)
        {
            return Stringify(value, replacer, SpaceOf(space));
        }

        public static string Stringify(Json5Value value, Func<string, Json5Value, Json5Value> replacer, string space = null)
        {
            Func<Json5Container, string, Json5Value, Json5Value> r = null;
            if (replacer != null)
                r = (p, k, v) => replacer(k, v);

            return Stringify(value, r, space);
        }

        public static string Stringify(Json5Value value, Func<string, Json5Value, Json5Value> replacer, int space)
        {
            return Stringify(value, replacer, SpaceOf(space));
        }

        public static string Stringify(Json5Value value, IEnumerable<string> keys, string space = null)
        {
            if (keys == null)
                return Stringify(value, (Func<Json5Container, string, Json5Value, Json5Value>)null, space);

            HashSet<string> allowed = new HashSet<string>(keys);
            Func<Json5Container, string, Json5Value, Json5Value> replacer =
                (holder, key, v) => FilterKeys(holder, key, v, allowed);

            return Stringify(value, replacer, space);
        }

        public static string Stringify(Json5Value value, IEnumerable<string> keys, int space)
        {
            return Stringify(value, keys, SpaceOf(space));
        }

        public static string Stringify(Json5Value value, string space = null)
        {
            return Stringify(value, (Func<Json5Container, string, Json5Value, Json5Value>)null, space);
        }

        public static string Stringify(Json5Value value, int space)
        {
            return Stringify(value, (Func<Json5Container, string, Json5Value, Json5Value>)null, space);
        }

        /// <summary>
        /// Converts an indentation width into the indentation string, clamping to the range 0..10 as the JSON/JSON5
        /// specification requires.
        /// </summary>
        private static string SpaceOf(int space)
        {
            if (space <= 0)
                return "";

            if (space > 10)
                space = 10;

            return new string(' ', space);
        }

        /// <summary>
        /// Applies the array replacer (whitelist) semantics: only the properties of objects are filtered; array
        /// elements and the top-level value are always included.
        /// </summary>
        private static Json5Value FilterKeys(Json5Container holder, string key, Json5Value value, HashSet<string> keys)
        {
            if (holder is Json5Array)
                return value;

            if (key == "")
                return value;

            return keys.Contains(key) ? value : null;
        }

        private static Json5Value Transform(Json5Value value, Func<Json5Container, string, Json5Value, Json5Value> transformer)
        {
            // Detect cycles before cloning so that a caller's own cycle is reported rather than overflowing.
            Json5Value.EnsureNoCircularReferences(value);

            Json5Value clone = CloneValue(value);
            Json5Object holder = new Json5Object();
            holder[""] = clone;
            return Walk(holder, "", transformer);
        }

        private static Json5Value Walk(Json5Container holder, string key, Func<Json5Container, string, Json5Value, Json5Value> transformer)
        {
            Json5Value value = holder[key];

            Json5Array array = value as Json5Array;
            if (array != null)
            {
                int count = array.Count;
                for (int i = 0; i < count; i++)
                {
                    string index = i.ToString(CultureInfo.InvariantCulture);
                    Json5Value v = Walk(array, index, transformer);

                    // Array elements keep their position; a null result is stored as null.
                    array[i] = v;
                }
            }
            else
            {
                Json5Object obj = value as Json5Object;
                if (obj != null)
                {
                    string[] keys = obj.Keys.ToArray();
                    foreach (string k in keys)
                    {
                        Json5Value v = Walk(obj, k, transformer);
                        if (v != null)
                            obj[k] = v;
                        else
                            obj.Remove(k);
                    }
                }
            }

            return transformer(holder, key, value);
        }

        private static Json5Value CloneValue(Json5Value value)
        {
            Json5Array array = value as Json5Array;
            if (array != null)
            {
                Json5Array copy = new Json5Array();
                foreach (Json5Value item in array)
                    copy.Add(CloneValue(item));

                return copy;
            }

            Json5Object obj = value as Json5Object;
            if (obj != null)
            {
                Json5Object copy = new Json5Object();
                foreach (KeyValuePair<string, Json5Value> pair in obj)
                    copy.Add(pair.Key, CloneValue(pair.Value));

                return copy;
            }

            return value;
        }

        internal static string QuoteString(string s)
        {
            int doubleQuotes = 0;
            int singleQuotes = 0;
            foreach (char c in s)
            {
                if (c == '"')
                    doubleQuotes++;
                else if (c == '\'')
                    singleQuotes++;
            }

            char quote = doubleQuotes >= singleQuotes ? '\'' : '"';
            return quote + EscapeString(s, quote) + quote;
        }

        internal static string EscapeString(string s, char quote)
        {
            string r = "";
            foreach (char c in s)
                r += EscapeChar(c, quote);

            return r;
        }

        private static string EscapeChar(char c, char quote)
        {
            if (c == quote)
                return "\\" + quote;

            switch (c)
            {
                case '\b': return "\\b";
                case '\t': return "\\t";
                case '\n': return "\\n";
                case '\v': return "\\v";
                case '\f': return "\\f";
                case '\r': return "\\r";
                case '\0': return "\\0";
                case '\\': return "\\\\";
                case '\u2028': return "\\u2028";
                case '\u2029': return "\\u2029";
            }

            switch (char.GetUnicodeCategory(c))
            {
                case UnicodeCategory.Control:
                    return "\\x" + ((int)c).ToString("x2");

                case UnicodeCategory.Format:
                case UnicodeCategory.Surrogate:
                case UnicodeCategory.PrivateUse:
                case UnicodeCategory.OtherNotAssigned:
                    return "\\u" + ((int)c).ToString("x4");
            }

            return c.ToString();
        }
    }
}
