using System;
using System.Collections.Generic;

namespace Json5
{
    public abstract class Json5Value
    {
        public static readonly Json5Null Null = new Json5Null();

        public abstract Json5Type Type { get; }

        public virtual Json5Value this[string key]
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public virtual Json5Value this[int index]
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public override string ToString()
        {
            return this.ToJson5String();
        }

        public string ToJson5String(string space = null)
        {
            if (space != null && space.Length > 10)
                space = space.Remove(10);

            EnsureNoCircularReferences(this);

            return this.ToJson5String(space, "");
        }

        /// <summary>
        /// Walks the value tree and throws if a container is reachable from itself (a circular reference).
        /// Shared (DAG) references that do not form a cycle are allowed.
        /// </summary>
        internal static void EnsureNoCircularReferences(Json5Value value)
        {
            CheckCircular(value, new HashSet<Json5Value>());
        }

        private static void CheckCircular(Json5Value value, HashSet<Json5Value> ancestors)
        {
            Json5Container container = value as Json5Container;
            if (container == null)
                return;

            if (!ancestors.Add(container))
            {
                throw new Json5SerializationException(
                    "A circular reference was detected while serializing a Json5Value.");
            }

            Json5Array array = container as Json5Array;
            if (array != null)
            {
                foreach (Json5Value item in array)
                    CheckCircular(item, ancestors);
            }
            else
            {
                foreach (KeyValuePair<string, Json5Value> pair in (Json5Object)container)
                    CheckCircular(pair.Value, ancestors);
            }

            ancestors.Remove(container);
        }

        internal abstract string ToJson5String(string space, string indent, bool useOneSpaceIndent = false);

        /// <summary>
        /// Add indent string to the start of original string, if needed
        /// </summary>
        /// <example>if original string is "worm" and indent is "  " then this returns "  worm"</example>
        /// <param name="originalString">Original string</param>
        /// <param name="indent">Indent string, can contain other chars than whitespace</param>
        /// <param name="useOneSpaceIndent">Use one space indent, this is for case where object value starts</param>
        /// <returns>Original or combined string</returns>
        internal static string AddIndent(string originalString, string indent, bool useOneSpaceIndent)
        {
            if (useOneSpaceIndent)
            {
                return " " + originalString;
            }
            else if (string.IsNullOrEmpty(indent))
            {
                return originalString;
            }

            return indent + originalString;
        }

        public static implicit operator Json5Value(string value)
        {
            if (value == null)
                return null;

            return new Json5String(value);
        }

        public static implicit operator Json5Value(double value)
        {
            return new Json5Number(value);
        }

        public static implicit operator Json5Value(double? value)
        {
            if (value.HasValue)
                return new Json5Number(value.Value);

            return null;
        }

        public static implicit operator Json5Value(bool value)
        {
            return new Json5Boolean(value);
        }

        public static implicit operator Json5Value(bool? value)
        {
            if (value.HasValue)
                return new Json5Boolean(value.Value);

            return null;
        }

        public static implicit operator Json5Value(DateTimeOffset value)
        {
            return new Json5Date(value);
        }

        public static implicit operator Json5Value(DateTimeOffset? value)
        {
            if (value.HasValue)
                return new Json5Date(value.Value);

            return null;
        }

        public static implicit operator Json5Value(DateTime value)
        {
            return new Json5Date(value);
        }

        public static implicit operator Json5Value(DateTime? value)
        {
            if (value.HasValue)
                return new Json5Date(value.Value);

            return null;
        }

        public static explicit operator string(Json5Value value)
        {
            return (Json5String)value;
        }

        public static explicit operator double(Json5Value value)
        {
            return (Json5Number)value;
        }

        public static explicit operator double? (Json5Value value)
        {
            return (Json5Number)value;
        }

        public static explicit operator bool(Json5Value value)
        {
            return (Json5Boolean)value;
        }

        public static explicit operator bool? (Json5Value value)
        {
            return (Json5Boolean)value;
        }

        public static explicit operator DateTimeOffset(Json5Value value)
        {
            return (Json5Date)value;
        }

        public static explicit operator DateTimeOffset? (Json5Value value)
        {
            return (Json5Date)value;
        }

        public static explicit operator DateTime(Json5Value value)
        {
            return (Json5Date)value;
        }

        public static explicit operator DateTime? (Json5Value value)
        {
            return (Json5Date)value;
        }
    }
}
