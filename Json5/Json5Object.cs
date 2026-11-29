using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Json5
{
    public class Json5Object : Json5Container, IEnumerable<KeyValuePair<string, Json5Value>>
    {
        private readonly List<string> order = new List<string>();
        private readonly Dictionary<string, Json5Value> map = new Dictionary<string, Json5Value>();

        public override void Add(string key, Json5Value value)
        {
            if (this.map.ContainsKey(key))
                throw new ArgumentException("An item with the same key has already been added.", nameof(key));

            this.map.Add(key, value);
            this.order.Add(key);
        }

        public override bool ContainsKey(string key)
        {
            return this.map.ContainsKey(key);
        }

        public override ICollection<string> Keys
        {
            get { return new ReadOnlyCollection<string>(this.order); }
        }

        public override bool Remove(string key)
        {
            if (!this.map.Remove(key))
                return false;

            this.order.Remove(key);
            return true;
        }

        public override ICollection<Json5Value> Values
        {
            get
            {
                List<Json5Value> values = new List<Json5Value>(this.order.Count);
                foreach (string key in this.order)
                    values.Add(this.map[key]);

                return values;
            }
        }

        public override Json5Value this[string key]
        {
            get { return this.map[key]; }
            set
            {
                if (!this.map.ContainsKey(key))
                    this.order.Add(key);

                this.map[key] = value;
            }
        }

        public override Json5Value this[int index]
        {
            get { return this[index.ToString()]; }
            set { this[index.ToString()] = value; }
        }

        public override void Clear()
        {
            this.map.Clear();
            this.order.Clear();
        }

        public override int Count
        {
            get { return this.order.Count; }
        }

        public IEnumerator<KeyValuePair<string, Json5Value>> GetEnumerator()
        {
            foreach (string key in this.order)
                yield return new KeyValuePair<string, Json5Value>(key, this.map[key]);
        }

        public override Json5Type Type
        {
            get { return Json5Type.Object; }
        }

        internal override string ToJson5String(string space, string indent, bool useOneSpaceIndent = false)
        {
            // "If white space is used, trailing commas will be used in objects and arrays." from specification
            bool forcedCommaAndNewLineRequired = !string.IsNullOrEmpty(space);

            string newLine = string.IsNullOrEmpty(space) ? "" : "\n";

            string currentIndent = useOneSpaceIndent ? " " : indent;

            string s = currentIndent + "{" + newLine;

            bool isFirstValue = true;

            foreach (var property in this)
            {
                if (isFirstValue)
                {
                    isFirstValue = false;
                }
                else
                {
                    s += "," + newLine;
                }

                s += indent + space + KeyToString(property.Key) + ":";

                s += (property.Value ?? Null).ToJson5String(space, indent + space, forcedCommaAndNewLineRequired);
            }

            if (forcedCommaAndNewLineRequired)
            {
                s += "," + newLine;
            }

            s += indent + "}";

            return s;
        }

        private static string KeyToString(string key)
        {
            if (key.Length == 0)
                return "''";

            if (IsValidIdentifierName(key))
                return key;

            return Json5.QuoteString(key);
        }

        /// <summary>
        /// Determines whether <paramref name="key"/> is a valid ECMAScript 5 identifier name
        /// that can be emitted without quotes.
        /// </summary>
        internal static bool IsValidIdentifierName(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;

            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (i == 0)
                {
                    if (!IsIdentifierStart(c))
                        return false;
                }
                else if (!IsIdentifierPart(c))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsIdentifierStart(char c)
        {
            return c == '$' || c == '_' || char.IsLetter(c)
                || char.GetUnicodeCategory(c) == UnicodeCategory.LetterNumber;
        }

        private static bool IsIdentifierPart(char c)
        {
            switch (char.GetUnicodeCategory(c))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.ConnectorPunctuation:
                    return true;
            }

            // ECMAScript 5.1 also permits ZWNJ (U+200C) and ZWJ (U+200D) after the first character.
            return IsIdentifierStart(c) || (int)c == 0x200C || (int)c == 0x200D;
        }
    }
}
