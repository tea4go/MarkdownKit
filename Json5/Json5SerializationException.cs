using System;

namespace Json5
{
    /// <summary>
    /// Thrown when a <see cref="Json5Value"/> cannot be serialized, for example because it contains a
    /// circular reference.
    /// </summary>
    public class Json5SerializationException : Exception
    {
        public Json5SerializationException(string message) : base(message) { }

        public Json5SerializationException(string message, Exception innerException) : base(message, innerException) { }
    }
}
