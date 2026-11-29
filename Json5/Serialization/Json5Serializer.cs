using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Json5
{
    /// <summary>
    /// Maps parsed JSON5 values onto strongly typed CLR objects using reflection and
    /// <see cref="Json5PropertyAttribute"/> annotations.
    /// </summary>
    public static class Json5Serializer
    {
        /// <summary>
        /// Parses the text and maps the resulting value onto <typeparamref name="T"/>.
        /// </summary>
        public static T Deserialize<T>(string text)
        {
            return (T)Deserialize(text, typeof(T));
        }

        /// <summary>
        /// Parses the text and maps the resulting value onto <paramref name="type"/>.
        /// </summary>
        public static object Deserialize(string text, Type type)
        {
            return FromValue(Json5.Parse(text), type, "$");
        }

        /// <summary>
        /// Maps an already parsed value onto <paramref name="type"/>.
        /// </summary>
        public static object Deserialize(Json5Value value, Type type)
        {
            return FromValue(value, type, "$");
        }

        /// <summary>
        /// Copies the properties of an object value onto an existing instance.
        /// </summary>
        public static void Populate(Json5Value value, object target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            Json5Object obj = value as Json5Object;
            if (obj == null)
            {
                throw new Json5SerializationException(string.Format(
                    "Cannot populate {0} from a {1}; an object is required.", target.GetType().FullName,
                    value == null ? "null" : value.Type.ToString()));
            }

            PopulateObject(obj, target, target.GetType(), "$");
        }

        private static object FromValue(Json5Value value, Type type, string path)
        {
            // Any Json5Value (or subclass) target receives the value as-is.
            if (typeof(Json5Value).IsAssignableFrom(type))
            {
                if (value == null)
                    return null;

                if (type.IsInstanceOfType(value))
                    return value;

                throw new Json5SerializationException(string.Format(
                    "Cannot map a {0} to {1} at {2}.", value.Type, type.FullName, path));
            }

            bool isNull = value == null || value is Json5Null;
            if (isNull)
            {
                if (Nullable.GetUnderlyingType(type) != null || !type.IsValueType)
                    return null;

                throw new Json5SerializationException(string.Format(
                    "Cannot assign null to non-nullable type {0} at {1}.", type.FullName, path));
            }

            Type nullableType = Nullable.GetUnderlyingType(type);
            if (nullableType != null)
                return FromValue(value, nullableType, path);

            if (type == typeof(string))
                return ToStringValue(value, path);

            if (type == typeof(bool))
                return ToBooleanValue(value, path);

            if (type == typeof(char))
                return ToCharValue(value, path);

            if (type.IsEnum)
                return ConvertEnum(value, type, path);

            if (IsNumeric(type))
                return ConvertNumber(AsNumber(value, path), type, path);

            if (type == typeof(DateTime))
                return ToDateTime(value, path);

            if (type == typeof(DateTimeOffset))
                return ToDateTimeOffset(value, path);

            if (type == typeof(Guid))
                return ToGuid(value, path);

            Json5Array array = value as Json5Array;
            if (type.IsArray)
            {
                if (array == null)
                    throw Expected(path, "an array", value);

                Type elementType = type.GetElementType();
                Array result = Array.CreateInstance(elementType, array.Count);
                for (int i = 0; i < array.Count; i++)
                    result.SetValue(FromValue(array[i], elementType, path + "[" + i + "]"), i);

                return result;
            }

            Type valueType;
            if (TryGetDictionaryValueType(type, out valueType))
            {
                Json5Object objectValue = value as Json5Object;
                if (objectValue == null)
                    throw Expected(path, "an object", value);

                Type dictionaryType = typeof(Dictionary<,>).MakeGenericType(typeof(string), valueType);
                IDictionary dictionary = (IDictionary)Activator.CreateInstance(dictionaryType);
                foreach (KeyValuePair<string, Json5Value> pair in objectValue)
                    dictionary[pair.Key] = FromValue(pair.Value, valueType, path + "." + pair.Key);

                return dictionary;
            }

            Type elementType2;
            if (TryGetEnumerableElementType(type, out elementType2))
            {
                if (array == null)
                    throw Expected(path, "an array", value);

                Type listType = typeof(List<>).MakeGenericType(elementType2);
                IList list = (IList)Activator.CreateInstance(listType);
                for (int i = 0; i < array.Count; i++)
                    list.Add(FromValue(array[i], elementType2, path + "[" + i + "]"));

                return list;
            }

            Json5Object jsonObject = value as Json5Object;
            if (jsonObject == null)
                throw Expected(path, "an object", value);

            object instance = CreateInstance(type, path);
            PopulateObject(jsonObject, instance, type, path);
            return instance;
        }

        private static void PopulateObject(Json5Object jsonObject, object instance, Type type, string path)
        {
            List<MemberDescriptor> members = GetMembers(type);

            foreach (KeyValuePair<string, Json5Value> pair in jsonObject)
            {
                MemberDescriptor member = FindMember(members, pair.Key);
                if (member == null)
                    continue;

                object value = FromValue(pair.Value, member.MemberType, path + "." + pair.Key);
                member.Setter(instance, value);
            }
        }

        private static List<MemberDescriptor> GetMembers(Type type)
        {
            List<MemberDescriptor> members = new List<MemberDescriptor>();

            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.IsStatic || field.IsLiteral || field.IsInitOnly)
                    continue;

                Json5PropertyAttribute attribute = GetAttribute(field);
                if (attribute != null && attribute.Ignore)
                    continue;

                if (!field.IsPublic && attribute == null)
                    continue;

                FieldInfo captured = field;
                members.Add(new MemberDescriptor
                {
                    Name = attribute != null && attribute.Name != null ? attribute.Name : field.Name,
                    MemberType = field.FieldType,
                    Setter = (target, value) => captured.SetValue(target, value),
                });
            }

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (property.GetIndexParameters().Length != 0 || !property.CanWrite)
                    continue;

                Json5PropertyAttribute attribute = GetAttribute(property);
                if (attribute != null && attribute.Ignore)
                    continue;

                bool isPublic =
                    (property.GetMethod != null && property.GetMethod.IsPublic) ||
                    (property.SetMethod != null && property.SetMethod.IsPublic);

                if (!isPublic && attribute == null)
                    continue;

                PropertyInfo captured = property;
                members.Add(new MemberDescriptor
                {
                    Name = attribute != null && attribute.Name != null ? attribute.Name : property.Name,
                    MemberType = property.PropertyType,
                    Setter = (target, value) => captured.SetValue(target, value, null),
                });
            }

            return members;
        }

        private static Json5PropertyAttribute GetAttribute(MemberInfo member)
        {
            return (Json5PropertyAttribute)Attribute.GetCustomAttribute(member, typeof(Json5PropertyAttribute));
        }

        private static MemberDescriptor FindMember(List<MemberDescriptor> members, string key)
        {
            foreach (MemberDescriptor member in members)
            {
                if (string.Equals(member.Name, key, StringComparison.Ordinal))
                    return member;
            }

            foreach (MemberDescriptor member in members)
            {
                if (string.Equals(member.Name, key, StringComparison.OrdinalIgnoreCase))
                    return member;
            }

            return null;
        }

        private static object CreateInstance(Type type, string path)
        {
            try
            {
                return Activator.CreateInstance(type);
            }
            catch (Exception ex)
            {
                throw new Json5SerializationException(string.Format(
                    "Cannot create an instance of {0} at {1}; a public parameterless constructor is required.",
                    type.FullName, path), ex);
            }
        }

        private static bool IsNumeric(Type type)
        {
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return true;
            }

            return false;
        }

        private static object ConvertNumber(Json5Number number, Type type, string path)
        {
            double value = number;
            string raw = number.Raw;

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Double:
                    return value;

                case TypeCode.Single:
                    return (float)value;

                case TypeCode.Decimal:
                    // Use the original text to keep as much precision as possible.
                    decimal parsed;
                    if (IsParsableDecimal(raw) && decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                        return parsed;

                    try
                    {
                        return (decimal)value;
                    }
                    catch (OverflowException ex)
                    {
                        throw NumericError(type, path, ex);
                    }
            }

            // Integral targets: prefer the exact original text.
            if (IsPlainIntegerRaw(raw))
            {
                try
                {
                    if (type == typeof(ulong))
                        return ulong.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);

                    long integer = long.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
                    return Convert.ChangeType(integer, type, CultureInfo.InvariantCulture);
                }
                catch (FormatException)
                {
                }
                catch (OverflowException)
                {
                }
            }

            try
            {
                return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
            }
            catch (OverflowException ex)
            {
                throw NumericError(type, path, ex);
            }
            catch (InvalidCastException ex)
            {
                throw NumericError(type, path, ex);
            }
        }

        private static bool IsPlainIntegerRaw(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return false;

            int start = raw[0] == '+' || raw[0] == '-' ? 1 : 0;
            if (start >= raw.Length)
                return false;

            for (int i = start; i < raw.Length; i++)
            {
                if (raw[i] < '0' || raw[i] > '9')
                    return false;
            }

            return true;
        }

        private static bool IsParsableDecimal(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return false;

            // Hexadecimal and non-finite representations are handled through the double value.
            if (raw.IndexOf('x') >= 0 || raw.IndexOf('X') >= 0)
                return false;

            return true;
        }

        private static Json5SerializationException NumericError(Type type, string path, Exception innerException)
        {
            return new Json5SerializationException(string.Format(
                "The number at {0} cannot be converted to {1}.", path, type.FullName), innerException);
        }

        private static object ConvertEnum(Json5Value value, Type type, string path)
        {
            Json5String stringValue = value as Json5String;
            if (stringValue != null)
            {
                try
                {
                    return Enum.Parse(type, (string)stringValue, true);
                }
                catch (ArgumentException ex)
                {
                    throw new Json5SerializationException(string.Format(
                        "'{0}' is not a valid value for {1} at {2}.", (string)stringValue, type.FullName, path), ex);
                }
            }

            Json5Number numberValue = value as Json5Number;
            if (numberValue != null)
            {
                Type underlying = Enum.GetUnderlyingType(type);
                object converted = ConvertNumber(numberValue, underlying, path);
                return Enum.ToObject(type, converted);
            }

            throw Expected(path, "a string or number", value);
        }

        private static string ToStringValue(Json5Value value, string path)
        {
            Json5String s = value as Json5String;
            if (s == null)
                throw Expected(path, "a string", value);

            return s;
        }

        private static bool ToBooleanValue(Json5Value value, string path)
        {
            Json5Boolean b = value as Json5Boolean;
            if (b == null)
                throw Expected(path, "a boolean", value);

            return b;
        }

        private static char ToCharValue(Json5Value value, string path)
        {
            string s = ToStringValue(value, path);
            if (s.Length != 1)
                throw new Json5SerializationException(string.Format(
                    "Expected a single-character string at {0} but found '{1}'.", path, s));

            return s[0];
        }

        private static DateTime ToDateTime(Json5Value value, string path)
        {
            Json5Date date = value as Json5Date;
            if (date != null)
                return date;

            Json5String s = value as Json5String;
            if (s != null)
                return DateTime.Parse((string)s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            throw Expected(path, "a date or string", value);
        }

        private static DateTimeOffset ToDateTimeOffset(Json5Value value, string path)
        {
            Json5Date date = value as Json5Date;
            if (date != null)
                return date;

            Json5String s = value as Json5String;
            if (s != null)
                return DateTimeOffset.Parse((string)s, CultureInfo.InvariantCulture, DateTimeStyles.None);

            throw Expected(path, "a date or string", value);
        }

        private static Guid ToGuid(Json5Value value, string path)
        {
            string s = ToStringValue(value, path);
            return Guid.Parse(s);
        }

        private static Json5Number AsNumber(Json5Value value, string path)
        {
            Json5Number number = value as Json5Number;
            if (number == null)
                throw Expected(path, "a number", value);

            return number;
        }

        private static bool TryGetEnumerableElementType(Type type, out Type elementType)
        {
            elementType = null;

            if (!type.IsGenericType)
                return false;

            Type definition = type.GetGenericTypeDefinition();
            if (definition == typeof(List<>) ||
                definition == typeof(IList<>) ||
                definition == typeof(ICollection<>) ||
                definition == typeof(IEnumerable<>) ||
                definition == typeof(IReadOnlyList<>) ||
                definition == typeof(IReadOnlyCollection<>))
            {
                elementType = type.GetGenericArguments()[0];
                return true;
            }

            return false;
        }

        private static bool TryGetDictionaryValueType(Type type, out Type valueType)
        {
            valueType = null;

            if (!type.IsGenericType)
                return false;

            Type definition = type.GetGenericTypeDefinition();
            if (definition == typeof(Dictionary<,>) ||
                definition == typeof(IDictionary<,>) ||
                definition == typeof(IReadOnlyDictionary<,>))
            {
                Type[] arguments = type.GetGenericArguments();
                if (arguments[0] != typeof(string))
                    return false;

                valueType = arguments[1];
                return true;
            }

            return false;
        }

        private static Json5SerializationException Expected(string path, string expected, Json5Value value)
        {
            return new Json5SerializationException(string.Format(
                "Expected {0} at {1} but found {2}.", expected, path,
                value == null ? "null" : value.Type.ToString()));
        }

        private sealed class MemberDescriptor
        {
            public string Name;
            public Type MemberType;
            public Action<object, object> Setter;
        }
    }
}
